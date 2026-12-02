using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Models;

namespace SaigonBite.Services.Orders;

/// <summary>Placement / edit request sent to the stored procedures.</summary>
public sealed record OrderDraft(
    int CustomerId,
    int HubId,
    decimal DistanceKm,
    string DeliveryAddress,
    string PaymentMethod,
    string? VoucherCode,
    IReadOnlyList<CartLine> Lines);

public sealed record PlacedOrder(int OrderId, string OrderCode, PriceBreakdownVm Pricing);

/// <summary>
/// Data tier for UC1. Reads use EF Core; every write goes through the stored procedures
/// (usp_PlaceOrder / usp_PreviewOrderPrice / usp_EditPlacedOrder / usp_CancelOrder), which are the
/// single source of truth for BR1–BR14 and run in one transaction each (NFR5).
/// The UI never recalculates prices: it only shows the breakdown returned by the database.
/// </summary>
public class OrderRepository
{
    private static readonly string[] ActiveLoadStatuses = { "CONFIRMED", "PREPARING" };

    private readonly SaigonBiteDbContext _db;

    public OrderRepository(SaigonBiteDbContext db)
    {
        _db = db;
    }

    // ------------------------------------------------------------------ reads (menu)

    /// <summary>Active hubs with their current load (Confirmed + Preparing) / capacity.</summary>
    public async Task<List<HubVm>> GetHubsAsync()
    {
        var hubs = await _db.Hubs.AsNoTracking()
            .Where(h => h.IsActive)
            .OrderBy(h => h.HubId)
            .Select(h => new HubVm
            {
                Id = h.HubId,
                Name = h.Name,
                Address = h.Address,
                Capacity = h.KitchenCapacity,
                IsActive = h.IsActive,
                RainFlag = h.HeavyRainFlag,
                ActiveOrders = h.Orders.Count(o => ActiveLoadStatuses.Contains(o.Status))
            })
            .ToListAsync();
        return hubs;
    }

    public Task<HubVm?> GetKitchenHubAsync(int kitchenUserId) => _db.KitchenStaffProfiles.AsNoTracking()
        .Where(k => k.UserId == kitchenUserId)
        .Select(k => new HubVm
        {
            Id = k.HubId,
            Name = k.Hub.Name,
            Address = k.Hub.Address,
            Capacity = k.Hub.KitchenCapacity,
            IsActive = k.Hub.IsActive,
            RainFlag = k.Hub.HeavyRainFlag,
            ActiveOrders = k.Hub.Orders.Count(o => o.Status == "CONFIRMED" || o.Status == "PREPARING")
        })
        .SingleOrDefaultAsync();

    public async Task<List<OrderVm>> GetKitchenOrdersAsync(int kitchenUserId)
    {
        var hubId = await _db.KitchenStaffProfiles.AsNoTracking()
            .Where(k => k.UserId == kitchenUserId)
            .Select(k => (int?)k.HubId)
            .SingleOrDefaultAsync();
        if (hubId is null) return new List<OrderVm>();

        var ids = await _db.Orders.AsNoTracking()
            .Where(o => o.HubId == hubId &&
                (o.Status == "PLACED" || o.Status == "CONFIRMED" || o.Status == "PREPARING" || o.Status == "READY"))
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => o.OrderId)
            .ToListAsync();
        return await LoadOrdersAsync(ids);
    }

    public Task KitchenTransitionAsync(int orderId, int kitchenUserId, string status, string? reason) =>
        _db.Database.ExecuteSqlInterpolatedAsync(
            $"EXEC dbo.usp_ChangeOrderStatus @OrderId={orderId}, @NewStatus={status}, @ActorId={kitchenUserId}, @Reason={reason}, @CodCollected={false}");

    /// <summary>FR1: brands and dishes served by a hub (active brand, active item, brand assigned to hub).</summary>
    public async Task<(List<BrandVm> Brands, List<FoodVm> Foods)> GetMenuAsync(int hubId)
    {
        var brands = await _db.HubBrands.AsNoTracking()
            .Where(hb => hb.HubId == hubId && hb.IsActive && hb.Hub.IsActive && hb.Brand.IsActive && hb.Brand.IsAvailable)
            .OrderBy(hb => hb.Brand.Name)
            .Select(hb => new BrandVm
            {
                Id = hb.BrandId,
                Name = hb.Brand.Name,
                Description = hb.Brand.Description,
                IsActive = true
            })
            .ToListAsync();
        foreach (var b in brands) b.HubIds.Add(hubId);

        var brandIds = brands.Select(b => b.Id).ToList();
        var foods = await _db.MenuItems.AsNoTracking()
            .Where(m => m.IsActive && m.Category.IsActive && brandIds.Contains(m.BrandId))
            .OrderBy(m => m.Category.Name).ThenBy(m => m.Name)
            .Select(m => new FoodVm
            {
                Id = m.MenuItemId,
                Name = m.Name,
                Description = m.Description ?? "",
                Price = m.Price,
                Category = m.Category.Name,
                BrandId = m.BrandId,
                BrandName = m.Brand.Name,
                IsAvailable = m.IsAvailable,
                IsActive = m.IsActive,
                ImageUrl = m.ImageUrl ?? ""
            })
            .ToListAsync();

        foreach (var f in foods)
            f.ImageUrl = ImageFor(f.ImageUrl, f.Category, f.Name);

        return (brands, foods);
    }

    public async Task<List<string>> GetCategoryNamesAsync() =>
        await _db.Categories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).Select(c => c.Name).ToListAsync();

    /// <summary>Current menu data for the cart lines (current price is only an estimate – the DB prices the order).</summary>
    public async Task<List<OrderItemVm>> GetCartItemsAsync(IEnumerable<CartLine> lines)
    {
        var list = lines.ToList();
        var ids = list.Select(l => l.MenuItemId).ToList();
        var items = await _db.MenuItems.AsNoTracking()
            .Where(m => ids.Contains(m.MenuItemId))
            .Select(m => new { m.MenuItemId, m.Name, m.Price, m.ImageUrl, Category = m.Category.Name })
            .ToListAsync();

        return list
            .Join(items, l => l.MenuItemId, m => m.MenuItemId, (l, m) => new OrderItemVm
            {
                FoodId = m.MenuItemId,
                Name = m.Name,
                UnitPrice = m.Price,
                Quantity = l.Quantity,
                ImageUrl = ImageFor(m.ImageUrl, m.Category, m.Name)
            })
            .ToList();
    }

    /// <summary>Vouchers that are active today (shown as hints on the checkout page).</summary>
    public async Task<List<VoucherVm>> GetActiveVouchersAsync()
    {
        var now = VietnamNow();
        return await _db.Vouchers.AsNoTracking()
            .Where(v => v.IsActive && (v.ValidFrom == null || v.ValidFrom <= now) && (v.ValidTo == null || v.ValidTo >= now))
            .OrderBy(v => v.Code)
            .Select(v => new VoucherVm
            {
                Code = v.Code,
                Type = v.VoucherType,
                Value = v.Value,
                MaxDiscount = v.MaxDiscount,
                MinSubtotal = v.MinSubtotal,
                ValidFrom = v.ValidFrom ?? DateTime.MinValue,
                ValidTo = v.ValidTo ?? DateTime.MaxValue,
                IsActive = v.IsActive
            })
            .ToListAsync();
    }

    // ------------------------------------------------------------------ reads (orders)

    /// <summary>FR8: the customer's own orders, newest first.</summary>
    public async Task<List<OrderVm>> GetCustomerOrdersAsync(int customerId)
    {
        var ids = await _db.Orders.AsNoTracking()
            .Where(o => o.CustomerId == customerId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => o.OrderId)
            .ToListAsync();
        return await LoadOrdersAsync(ids);
    }

    /// <summary>FR8: details + status history of one order. Returns null if it is not the customer's order.</summary>
    public async Task<OrderVm?> GetCustomerOrderAsync(int orderId, int customerId)
    {
        var owns = await _db.Orders.AsNoTracking().AnyAsync(o => o.OrderId == orderId && o.CustomerId == customerId);
        if (!owns) return null;
        return (await LoadOrdersAsync(new List<int> { orderId })).FirstOrDefault();
    }

    public async Task<int?> GetLatestOrderIdAsync(int customerId) =>
        await _db.Orders.AsNoTracking()
            .Where(o => o.CustomerId == customerId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => (int?)o.OrderId)
            .FirstOrDefaultAsync();

    private async Task<List<OrderVm>> LoadOrdersAsync(List<int> ids)
    {
        if (ids.Count == 0) return new List<OrderVm>();

        var orders = await _db.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.OrderId))
            .Select(o => new
            {
                o.OrderId,
                o.OrderCode,
                o.Status,
                o.DeliveryAddress,
                o.DistanceKm,
                o.HubId,
                HubName = o.Hub.Name,
                CustomerName = o.Customer.DisplayName,
                CustomerRole = o.Customer.UserRole,
                o.PaymentMethod,
                PaymentName = o.PaymentMethodNavigation.DisplayName,
                PaymentStatus = o.Payment != null ? o.Payment.Status : null,
                ShipperName = o.Shipper != null ? o.Shipper.DisplayName : null,
                o.CreatedAt,
                o.SubtotalAmount,
                o.QuietDiscount,
                o.VoucherDiscount,
                o.DeliveryFee,
                o.RushSurcharge,
                o.RainSurcharge,
                o.RoundedTotal,
                o.FreeDeliveryThresholdSnapshot,
                VoucherCode = o.Voucher != null ? o.Voucher.Code : null,
                Lines = o.OrderLines.OrderBy(l => l.OrderLineId).Select(l => new
                {
                    l.MenuItemId, l.ItemName, l.UnitPrice, l.Quantity, l.CategoryName, l.BrandName
                }).ToList(),
                History = o.OrderStatusHistories.OrderBy(h => h.ChangedAt).ThenBy(h => h.HistoryId).Select(h => new
                {
                    h.ToStatus, h.ChangedAt, h.Reason, Role = h.ChangedByNavigation.UserRole
                }).ToList()
            })
            .ToListAsync();

        return orders
            .OrderBy(o => ids.IndexOf(o.OrderId))
            .Select(o =>
            {
                var placed = ToVietnamTime(o.CreatedAt);
                return new OrderVm
                {
                    OrderId = o.OrderId,
                    Id = o.OrderCode,
                    CustomerName = o.CustomerName,
                    CustomerType = o.CustomerRole == "TOURIST" ? "Tourist" : "Local",
                    Address = o.DeliveryAddress,
                    DistanceKm = (double)o.DistanceKm,
                    HubId = o.HubId,
                    HubName = o.HubName,
                    Status = ParseStatus(o.Status),
                    PaymentMethod = o.PaymentName,
                    PaymentMethodCode = o.PaymentMethod,
                    PaymentStatus = o.PaymentStatus ?? "",
                    VoucherCode = o.VoucherCode,
                    ShipperName = o.ShipperName,
                    PlacedDate = placed.ToString("yyyy-MM-dd"),
                    PlacedTime = placed.ToString("HH:mm"),
                    Items = o.Lines.Select(l => new OrderItemVm
                    {
                        FoodId = l.MenuItemId,
                        Name = l.ItemName,
                        UnitPrice = l.UnitPrice,
                        Quantity = l.Quantity,
                        ImageUrl = ImageFor(null, l.CategoryName, l.ItemName)
                    }).ToList(),
                    Pricing = new PriceBreakdownVm
                    {
                        SubtotalS = o.SubtotalAmount,
                        QuietDiscountQ = o.QuietDiscount,
                        VoucherDiscountV = o.VoucherDiscount,
                        DeliveryFeeD = o.DeliveryFee,
                        RushHourR = o.RushSurcharge,
                        RainSurchargeR2 = o.RainSurcharge,
                        RoundedTotal = o.RoundedTotal,
                        FreeDeliveryApplied = o.SubtotalAmount >= o.FreeDeliveryThresholdSnapshot
                    },
                    History = o.History.Select(h => new OrderStatusHistoryVm
                    {
                        Status = ParseStatus(h.ToStatus),
                        Time = ToVietnamTime(h.ChangedAt).ToString("dd/MM HH:mm"),
                        Actor = ActorLabel(h.Role),
                        Reason = h.Reason
                    }).ToList()
                };
            })
            .ToList();
    }

    // ------------------------------------------------------------------ writes (stored procedures)

    /// <summary>BR1–BR14 price preview without saving anything (usp_PreviewOrderPrice).</summary>
    public async Task<PriceBreakdownVm> PreviewAsync(OrderDraft draft)
    {
        await using var cmd = await CreateProcAsync("dbo.usp_PreviewOrderPrice");
        AddDraftParameters(cmd, draft);
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new InvalidOperationException("usp_PreviewOrderPrice returned no price.");
        return ReadBreakdown(reader);
    }

    /// <summary>FR2–FR7: create the order in one transaction (usp_PlaceOrder).</summary>
    public async Task<PlacedOrder> PlaceAsync(OrderDraft draft, string? vnPayReference = null)
    {
        await using var cmd = await CreateProcAsync(vnPayReference == null ? "dbo.usp_PlaceOrder" : "dbo.usp_PlaceVnPayOrder");
        if (vnPayReference != null)
            cmd.Parameters.Add(new SqlParameter("@TxnRef", SqlDbType.Char, 32) { Value = vnPayReference });
        AddDraftParameters(cmd, draft);
        var orderId = new SqlParameter("@OrderId", SqlDbType.Int) { Direction = ParameterDirection.Output };
        cmd.Parameters.Add(orderId);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new InvalidOperationException("usp_PlaceOrder returned no order.");
        var id = reader.GetInt32(reader.GetOrdinal("OrderId"));
        var code = reader.GetString(reader.GetOrdinal("OrderCode"));
        var pricing = ReadBreakdown(reader);
        // Consume the batch so the enclosing VNPAY transaction commits before redirect.
        await reader.NextResultAsync();
        return new PlacedOrder(id, code, pricing);
    }

    /// <summary>FR9: replace the items of a Placed order, keeping the original price snapshot.</summary>
    public async Task EditAsync(int orderId, int customerId, IReadOnlyList<CartLine> lines)
    {
        await using var cmd = await CreateProcAsync("dbo.usp_EditPlacedOrder");
        cmd.Parameters.Add(new SqlParameter("@OrderId", SqlDbType.Int) { Value = orderId });
        cmd.Parameters.Add(new SqlParameter("@CustomerId", SqlDbType.Int) { Value = customerId });
        cmd.Parameters.Add(ItemsParameter(lines));
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>FR10: customer cancels (allowed from Placed/Confirmed – checked by OrderTransitions, BR15).</summary>
    public async Task CancelAsync(int orderId, int customerId, string? reason)
    {
        await using var cmd = await CreateProcAsync("dbo.usp_CancelOrder");
        cmd.Parameters.Add(new SqlParameter("@OrderId", SqlDbType.Int) { Value = orderId });
        cmd.Parameters.Add(new SqlParameter("@ActorId", SqlDbType.Int) { Value = customerId });
        cmd.Parameters.Add(new SqlParameter("@Reason", SqlDbType.NVarChar, 300)
        {
            Value = string.IsNullOrWhiteSpace(reason) ? "Cancelled by customer" : reason.Trim()
        });
        await cmd.ExecuteNonQueryAsync();
    }

    // ------------------------------------------------------------------ R1 revenue report (FR32)

    public async Task<ReportsVm> GetRevenueReportAsync(DateTime from, DateTime to, int? hubId)
    {
        var vm = new ReportsVm { FromDate = from.Date, ToDate = to.Date };

        await using var cmd = await CreateProcAsync("dbo.usp_Report_Revenue");
        cmd.Parameters.Add(new SqlParameter("@From", SqlDbType.Date) { Value = from.Date });
        cmd.Parameters.Add(new SqlParameter("@To", SqlDbType.Date) { Value = to.Date });
        cmd.Parameters.Add(new SqlParameter("@HubId", SqlDbType.Int) { Value = (object?)hubId ?? DBNull.Value });

        await using var reader = await cmd.ExecuteReaderAsync();

        // 1) by payment method (order totals, Cancelled/Failed excluded)
        while (await reader.ReadAsync())
        {
            var method = reader.GetString(0);
            var count = reader.GetInt32(1);
            var revenue = reader.IsDBNull(2) ? 0 : reader.GetDecimal(2);
            vm.RevenueByPayment[method] = revenue;
            vm.ValidOrdersCount += count;
            vm.TotalRevenue += revenue;
        }

        // 2) by brand / category (line totals from the OrderLines snapshot)
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            var brand = reader.GetString(0);
            var category = reader.GetString(1);
            var revenue = reader.IsDBNull(2) ? 0 : reader.GetDecimal(2);
            vm.RevenueByCategory[category] = vm.RevenueByCategory.GetValueOrDefault(category) + revenue;
            vm.RevenueByBrand[brand] = vm.RevenueByBrand.GetValueOrDefault(brand) + revenue;
        }

        // 3) daily revenue
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            vm.DailyRevenue[reader.GetDateTime(0).ToString("dd/MM")] = reader.IsDBNull(1) ? 0 : reader.GetDecimal(1);
        }

        await reader.CloseAsync();

        // Show "Apple Pay" instead of the code "APPLEPAY".
        var names = await _db.PaymentMethods.AsNoTracking().ToDictionaryAsync(m => m.MethodCode, m => m.DisplayName);
        vm.RevenueByPayment = vm.RevenueByPayment.ToDictionary(kv => names.GetValueOrDefault(kv.Key, kv.Key), kv => kv.Value);

        vm.AverageOrderValue = vm.ValidOrdersCount == 0 ? 0 : Math.Round(vm.TotalRevenue / vm.ValidOrdersCount);
        return vm;
    }

    // ------------------------------------------------------------------ helpers

    private async Task<DbCommand> CreateProcAsync(string name)
    {
        var conn = _db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open) await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = name;
        cmd.CommandType = CommandType.StoredProcedure;
        return cmd;
    }

    private static void AddDraftParameters(DbCommand cmd, OrderDraft d)
    {
        cmd.Parameters.Add(new SqlParameter("@CustomerId", SqlDbType.Int) { Value = d.CustomerId });
        cmd.Parameters.Add(new SqlParameter("@HubId", SqlDbType.Int) { Value = d.HubId });
        cmd.Parameters.Add(new SqlParameter("@DistanceKm", SqlDbType.Decimal) { Precision = 5, Scale = 2, Value = d.DistanceKm });
        cmd.Parameters.Add(new SqlParameter("@DeliveryAddr", SqlDbType.NVarChar, 250) { Value = d.DeliveryAddress ?? "" });
        cmd.Parameters.Add(new SqlParameter("@PaymentMethod", SqlDbType.VarChar, 20) { Value = d.PaymentMethod });
        cmd.Parameters.Add(new SqlParameter("@VoucherCode", SqlDbType.VarChar, 30)
        {
            Value = string.IsNullOrWhiteSpace(d.VoucherCode) ? DBNull.Value : d.VoucherCode.Trim().ToUpperInvariant()
        });
        cmd.Parameters.Add(ItemsParameter(d.Lines));
    }

    /// <summary>Table-valued parameter of type dbo.OrderItemType (MenuItemId, Quantity).</summary>
    private static SqlParameter ItemsParameter(IEnumerable<CartLine> lines)
    {
        var table = new DataTable();
        table.Columns.Add("MenuItemId", typeof(int));
        table.Columns.Add("Quantity", typeof(int));
        foreach (var l in lines.GroupBy(l => l.MenuItemId))
            table.Rows.Add(l.Key, l.Sum(x => x.Quantity));

        return new SqlParameter("@Items", SqlDbType.Structured)
        {
            TypeName = "dbo.OrderItemType",
            Value = table
        };
    }

    private static PriceBreakdownVm ReadBreakdown(DbDataReader r)
    {
        decimal Get(string col) => r.IsDBNull(r.GetOrdinal(col)) ? 0m : Convert.ToDecimal(r[col]);
        var subtotal = Get("SubtotalAmount");
        return new PriceBreakdownVm
        {
            SubtotalS = subtotal,
            QuietDiscountQ = Get("QuietDiscount"),
            VoucherDiscountV = Get("VoucherDiscount"),
            DeliveryFeeD = Get("DeliveryFee"),
            RushHourR = Get("RushSurcharge"),
            RainSurchargeR2 = Get("RainSurcharge"),
            RoundedTotal = Get("RoundedTotal"),
            FreeDeliveryApplied = Get("DeliveryFee") == 0m
        };
    }

    public static OrderStatus ParseStatus(string dbStatus) =>
        Enum.TryParse<OrderStatus>(dbStatus.Replace("_", ""), ignoreCase: true, out var s) ? s : OrderStatus.Placed;

    private static string ActorLabel(string role) => role switch
    {
        "LOCAL" or "TOURIST" => "Customer",
        "KITCHEN" => "Kitchen Staff",
        "SHIPPER" => "Shipper",
        "ADMIN" => "System Admin",
        _ => role
    };

    /// <summary>Order times are stored in UTC; Vietnam is UTC+7 all year (no DST).</summary>
    private static DateTime ToVietnamTime(DateTime utc) => utc.AddHours(7);

    private static DateTime VietnamNow() => DateTime.UtcNow.AddHours(7);

    /// <summary>Seed data has no image URLs, so fall back to the bundled pictures by category / name.</summary>
    private static string ImageFor(string? imageUrl, string category, string name)
    {
        if (!string.IsNullOrWhiteSpace(imageUrl)) return imageUrl;
        var c = category.ToLowerInvariant();
        var n = name.ToLowerInvariant();
        if (n.Contains("cà phê") || n.Contains("coffee")) return "/images/coffee.jpg";
        if (c.Contains("drink")) return "/images/tea.jpg";
        if (c.Contains("rice")) return "/images/rice.jpg";
        if (c.Contains("bánh mì") || c.Contains("banh mi")) return "/images/banhmi.jpg";
        if (n.Contains("phở") || n.Contains("pho")) return "/images/pho.jpg";
        return "/images/noodles.jpg";
    }
}
