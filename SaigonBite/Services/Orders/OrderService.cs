using Microsoft.Data.SqlClient;
using SaigonBite.Models;
using SaigonBite.Services.Payments;

namespace SaigonBite.Services.Orders;

/// <summary>
/// Application tier for UC1 – Place and Manage Orders (FR1–FR10).
/// CRC: OrderService coordinates order CRUD, validation and transitions;
/// pricing (BR1–BR11) is delegated to the database procedures, payment rules (BR13–BR14) to the strategies.
/// </summary>
public class OrderService
{
    private readonly OrderRepository _repo;
    private readonly CartService _cart;
    private readonly CurrentCustomerProvider _customers;
    private readonly PaymentStrategyFactory _payments;
    private readonly ILogger<OrderService> _log;

    public OrderService(OrderRepository repo, CartService cart, CurrentCustomerProvider customers,
        PaymentStrategyFactory payments, ILogger<OrderService> log)
    {
        _repo = repo;
        _cart = cart;
        _customers = customers;
        _payments = payments;
        _log = log;
    }

    // ------------------------------------------------------------------ FR1 browse menu

    public async Task<CustomerHomeVm> GetMenuAsync(int? hubId, string category, string q)
    {
        var hubs = await _repo.GetHubsAsync();
        var selected = hubs.FirstOrDefault(h => h.Id == hubId) ?? hubs.FirstOrDefault();
        var vm = new CustomerHomeVm
        {
            Hubs = hubs,
            SelectedHubId = selected?.Id ?? 0,
            SelectedCategory = string.IsNullOrWhiteSpace(category) ? "All" : category,
            SearchQuery = q ?? "",
            Categories = await _repo.GetCategoryNamesAsync()
        };
        if (selected == null) return vm;

        var (brands, foods) = await _repo.GetMenuAsync(selected.Id);
        if (vm.SelectedCategory != "All")
            foods = foods.Where(f => f.Category.Equals(vm.SelectedCategory, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(q))
            foods = foods.Where(f => f.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                                     || f.BrandName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        vm.Brands = brands;
        vm.Foods = foods;
        return vm;
    }

    // ------------------------------------------------------------------ cart

    public bool AddToCart(int hubId, int menuItemId, int quantity) => _cart.Add(hubId, menuItemId, quantity);
    public void UpdateCart(int menuItemId, int quantity) => _cart.SetQuantity(menuItemId, quantity);
    public int CartCount => _cart.Get().ItemCount;

    // ------------------------------------------------------------------ FR2–FR7 checkout

    public async Task<CheckoutVm> BuildCheckoutAsync(CheckoutForm form)
    {
        var customer = await _customers.GetAsync();
        var cart = _cart.Get();
        var hubs = await _repo.GetHubsAsync();
        var hub = hubs.FirstOrDefault(h => h.Id == cart.HubId) ?? hubs.FirstOrDefault() ?? new HubVm();

        var vm = new CheckoutVm
        {
            SelectedHub = hub,
            CartItems = await _repo.GetCartItemsAsync(cart.Lines),
            CustomerName = customer.DisplayName,
            CustomerType = customer.Type.ToString(),
            DeliveryAddress = string.IsNullOrWhiteSpace(form.DeliveryAddress) ? customer.DefaultAddress ?? "" : form.DeliveryAddress,
            DistanceKm = form.DistanceKm,
            VoucherCode = form.VoucherCode?.Trim().ToUpperInvariant() ?? "",
            AvailableVouchers = await _repo.GetActiveVouchersAsync()
        };

        var allowed = _payments.ForCustomer(customer.Type);
        var selected = allowed.FirstOrDefault(p => p.Code.Equals(form.PaymentMethod, StringComparison.OrdinalIgnoreCase))
                       ?? allowed.First();
        vm.SelectedPayment = selected.Code;

        if (!vm.IsEmpty)
        {
            try
            {
                vm.Pricing = await _repo.PreviewAsync(ToDraft(customer, cart, vm.DistanceKm,
                    string.IsNullOrWhiteSpace(vm.DeliveryAddress) ? "(preview)" : vm.DeliveryAddress,
                    selected.Code, vm.VoucherCode));
            }
            catch (SqlException ex) when (OrderRuleException.FromSql(ex) is { } rule)
            {
                // BR14 COD limit: still show the price by previewing with an online method.
                vm.PricingError = rule.Message;
                vm.PricingErrorVi = rule.MessageVi;
                if (ex.Number == 50013)
                {
                    var online = allowed.First(p => p.IsOnline);
                    vm.Pricing = await _repo.PreviewAsync(ToDraft(customer, cart, vm.DistanceKm, "(preview)", online.Code, vm.VoucherCode));
                }
            }
        }

        vm.PaymentOptions = allowed.Select(p => new PaymentOptionVm
        {
            Code = p.Code,
            DisplayName = p.DisplayName,
            IsOnline = p.IsOnline,
            DisabledReason = vm.Pricing == null ? null : p.ValidateAmount(vm.Pricing.RoundedTotal)
        }).ToList();

        // If the chosen method became invalid (e.g. COD above the limit), switch to the first valid one.
        if (vm.PaymentOptions.FirstOrDefault(p => p.Code == vm.SelectedPayment)?.DisabledReason != null)
            vm.SelectedPayment = vm.PaymentOptions.FirstOrDefault(p => p.DisabledReason == null)?.Code ?? vm.SelectedPayment;

        return vm;
    }

    /// <summary>FR2–FR7: validates the payment choice, saves the order through usp_PlaceOrder, then charges.</summary>
    public async Task<(PlacedOrder Order, PaymentResult Payment)> PlaceOrderAsync(CheckoutForm form)
    {
        var customer = await _customers.GetAsync();
        var cart = _cart.Get();
        if (cart.Lines.Count == 0 || cart.HubId == null)
            throw new OrderRuleException("Your cart is empty.", "Giỏ hàng đang trống.");
        if (string.IsNullOrWhiteSpace(form.DeliveryAddress))
            throw new OrderRuleException("Delivery address is required.", "Vui lòng nhập địa chỉ giao hàng.");

        var strategy = _payments.GetFor(form.PaymentMethod, customer.Type);           // BR13
        var draft = ToDraft(customer, cart, form.DistanceKm, form.DeliveryAddress.Trim(), strategy.Code, form.VoucherCode);

        try
        {
            var preview = await _repo.PreviewAsync(draft);
            var limitError = strategy.ValidateAmount(preview.RoundedTotal);               // BR14
            if (limitError != null)
                throw new OrderRuleException(limitError, strategy.Code == "VNPAY" ? "VNPAY hiện không khả dụng cho đơn hàng này." : "COD chỉ áp dụng cho đơn tối đa 1.000.000 ₫ (BR14).");

            var reference = strategy.Code == "VNPAY" ? Guid.NewGuid().ToString("N") : null;
            var placed = await _repo.PlaceAsync(draft, reference);
            var payment = strategy.Charge(reference ?? placed.OrderCode, placed.Pricing.RoundedTotal);
            _cart.Clear();
            _log.LogInformation("Order {Code} placed by customer {Customer}: {Total} VND via {Method}",
                placed.OrderCode, customer.UserId, placed.Pricing.RoundedTotal, strategy.Code);
            return (placed, payment);
        }
        catch (SqlException ex) when (OrderRuleException.FromSql(ex) is { } rule)
        {
            throw rule;
        }
    }

    // ------------------------------------------------------------------ FR8 view orders

    public async Task<List<OrderVm>> GetMyOrdersAsync()
    {
        var customer = await _customers.GetAsync();
        return await _repo.GetCustomerOrdersAsync(customer.UserId);
    }

    public async Task<OrderVm?> GetMyOrderAsync(int? orderId)
    {
        var customer = await _customers.GetAsync();
        var id = orderId ?? await _repo.GetLatestOrderIdAsync(customer.UserId);
        return id == null ? null : await _repo.GetCustomerOrderAsync(id.Value, customer.UserId);
    }

    // ------------------------------------------------------------------ FR9 edit

    public async Task<EditOrderVm?> GetEditAsync(int orderId)
    {
        var order = await GetMyOrderAsync(orderId);
        if (order == null) return null;
        var (_, foods) = await _repo.GetMenuAsync(order.HubId);
        var inOrder = order.Items.Select(i => i.FoodId).ToHashSet();
        return new EditOrderVm
        {
            Order = order,
            AddableFoods = foods.Where(f => f.IsAvailable && !inOrder.Contains(f.Id)).ToList()
        };
    }

    public async Task EditOrderAsync(int orderId, IReadOnlyList<CartLine> lines)
    {
        var customer = await _customers.GetAsync();
        var kept = lines.Where(l => l.Quantity > 0).ToList();
        if (kept.Count == 0)
            throw new OrderRuleException(
                "An order needs at least one item. To remove everything, cancel the order instead.",
                "Đơn phải còn ít nhất một món. Nếu muốn bỏ hết, hãy hủy đơn.");
        try
        {
            await _repo.EditAsync(orderId, customer.UserId, kept);
        }
        catch (SqlException ex) when (OrderRuleException.FromSql(ex) is { } rule)
        {
            throw rule;
        }
    }

    // ------------------------------------------------------------------ FR10 cancel

    public async Task<PaymentResult> CancelOrderAsync(int orderId, string? reason)
    {
        var customer = await _customers.GetAsync();
        var order = await _repo.GetCustomerOrderAsync(orderId, customer.UserId)
                    ?? throw new OrderRuleException("Order not found.", "Không tìm thấy đơn hàng.");
        try
        {
            await _repo.CancelAsync(orderId, customer.UserId, reason);   // DB marks online payments REFUNDED
        }
        catch (SqlException ex) when (OrderRuleException.FromSql(ex) is { } rule)
        {
            throw rule;
        }

        var strategy = _payments.Find(order.PaymentMethodCode);
        return strategy?.Refund(order.Id, order.Pricing.RoundedTotal)
               ?? new PaymentResult(true, "Order cancelled.");
    }

    // ------------------------------------------------------------------ demo helper

    public void UseDemoAccount(CustomerType type)
    {
        _customers.UseDemoAccount(type);
    }

    private static OrderDraft ToDraft(CurrentCustomer c, Cart cart, decimal distanceKm, string address,
        string paymentCode, string? voucher) =>
        new(c.UserId, cart.HubId ?? 0, distanceKm, address, paymentCode,
            string.IsNullOrWhiteSpace(voucher) ? null : voucher, cart.Lines);
}
