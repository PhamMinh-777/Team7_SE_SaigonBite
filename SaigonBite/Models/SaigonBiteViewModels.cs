namespace SaigonBite.Models;

public enum UserRole
{
    Customer,
    Admin,
    Kitchen,
    Shipper
}

public enum OrderStatus
{
    Placed,
    Confirmed,
    Preparing,
    Ready,
    OutForDelivery,
    Delivered,
    Cancelled,
    Failed
}

public class BrandVm
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public List<int> HubIds { get; set; } = new();
    public bool IsActive { get; set; } = true;
    public string Color { get; set; } = "#f97316";
}

public class FoodVm
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public string Category { get; set; } = "";
    public int BrandId { get; set; }
    public string BrandName { get; set; } = "";
    public bool IsAvailable { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public string ImageUrl { get; set; } = "/images/pho.jpg";
}

public class HubVm
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public int Capacity { get; set; }
    public int ActiveOrders { get; set; }
    public bool IsActive { get; set; } = true;
    public bool RainFlag { get; set; }
    public int LoadPercent => Capacity <= 0 ? 0 : (int)Math.Round((double)ActiveOrders * 100 / Capacity);
    public bool IsQuietKitchen => ActiveOrders * 100m < Capacity * 30m;
    public bool IsOverloaded => ActiveOrders * 100m >= Capacity * 90m;
}

public class VoucherVm
{
    public string Code { get; set; } = "";
    public string Type { get; set; } = "PERCENT"; // PERCENT or FIXED
    public decimal Value { get; set; }
    public decimal? MaxDiscount { get; set; }
    public decimal MinSubtotal { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public class OrderItemVm
{
    public int FoodId { get; set; }
    public string Name { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public string ImageUrl { get; set; } = "/images/pho.jpg";
    public decimal LineTotal => UnitPrice * Quantity;
}

public class OrderStatusHistoryVm
{
    public OrderStatus Status { get; set; }
    public string Time { get; set; } = "";
    public string Actor { get; set; } = "";
    public string? Reason { get; set; }
}

public class PriceBreakdownVm
{
    public decimal SubtotalS { get; set; }
    public decimal QuietDiscountQ { get; set; }
    public decimal VoucherDiscountV { get; set; }
    public decimal FoodTotalF => SubtotalS - QuietDiscountQ - VoucherDiscountV;
    public decimal DeliveryFeeD { get; set; }
    public decimal RushHourR { get; set; }
    public decimal RainSurchargeR2 { get; set; }
    public decimal RawTotal => FoodTotalF + DeliveryFeeD + RushHourR + RainSurchargeR2;
    public decimal RoundedTotal { get; set; }
    public bool FreeDeliveryApplied { get; set; }
    public bool CodAllowed => RoundedTotal <= 1_000_000m;
}

public class OrderVm
{
    /// <summary>Database key (dbo.Orders.OrderId). 0 for UI sample data.</summary>
    public int OrderId { get; set; }
    public string Id { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerType { get; set; } = "Local"; // Local or Tourist
    public string EmailOrPhone { get; set; } = "";
    public string Address { get; set; } = "";
    public double DistanceKm { get; set; }
    public int HubId { get; set; }
    public string HubName { get; set; } = "";
    public OrderStatus Status { get; set; }
    public string PaymentMethod { get; set; } = "MoMo";
    public string PaymentMethodCode { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public string? VoucherCode { get; set; }
    public bool CashConfirmed { get; set; }
    public string? ShipperName { get; set; }
    public string PlacedTime { get; set; } = "";
    public string PlacedDate { get; set; } = "";
    public string Notes { get; set; } = "";
    public List<OrderItemVm> Items { get; set; } = new();
    public PriceBreakdownVm Pricing { get; set; } = new();
    public List<OrderStatusHistoryVm> History { get; set; } = new();

    /// <summary>FR9 / BR17: items can be edited only while the order is Placed.</summary>
    public bool CanEdit => Status == OrderStatus.Placed;

    /// <summary>FR10 / BR16: customers may cancel while Placed or Confirmed.</summary>
    public bool CanCancel => Status == OrderStatus.Placed || Status == OrderStatus.Confirmed;
}

public class DeliveryNoteVm
{
    public int Id { get; set; }
    public string OrderId { get; set; } = "";
    public string Text { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
    public bool IsFinalized { get; set; }
}

public class CustomerHomeVm
{
    public List<HubVm> Hubs { get; set; } = new();
    public List<BrandVm> Brands { get; set; } = new();
    public List<FoodVm> Foods { get; set; } = new();
    public int SelectedHubId { get; set; }
    public string SelectedCategory { get; set; } = "All";
    public string SearchQuery { get; set; } = "";
    public List<string> Categories { get; set; } = new();
}

public class CheckoutVm
{
    public HubVm SelectedHub { get; set; } = new();
    public List<OrderItemVm> CartItems { get; set; } = new();

    /// <summary>Price returned by usp_PreviewOrderPrice. Null when the preview failed (see PricingError).</summary>
    public PriceBreakdownVm? Pricing { get; set; }
    public string? PricingError { get; set; }
    public string? PricingErrorVi { get; set; }

    public string CustomerName { get; set; } = "";
    public string CustomerType { get; set; } = "Local";
    public string DeliveryAddress { get; set; } = "";
    public decimal DistanceKm { get; set; } = 3.2m;
    public string VoucherCode { get; set; } = "";
    public string SelectedPayment { get; set; } = "";
    public List<PaymentOptionVm> PaymentOptions { get; set; } = new();
    public List<VoucherVm> AvailableVouchers { get; set; } = new();

    /// <summary>Estimate from current menu prices, shown only while the cart is incomplete.</summary>
    public decimal EstimatedSubtotal => CartItems.Sum(i => i.LineTotal);
    public bool IsEmpty => CartItems.Count == 0;
}

public class PaymentOptionVm
{
    public string Code { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsOnline { get; set; }

    /// <summary>Reason the option cannot be used for the current total (e.g. BR14 COD limit), or null.</summary>
    public string? DisabledReason { get; set; }
}

/// <summary>Form posted from the checkout page (FR2–FR7).</summary>
public class CheckoutForm
{
    public string DeliveryAddress { get; set; } = "";
    public decimal DistanceKm { get; set; } = 3.2m;
    public string? VoucherCode { get; set; }
    public string? PaymentMethod { get; set; }
}

/// <summary>Edit page for a Placed order (FR9).</summary>
public class EditOrderVm
{
    public OrderVm Order { get; set; } = new();

    /// <summary>Other dishes the same hub currently serves (can be added to the order).</summary>
    public List<FoodVm> AddableFoods { get; set; } = new();
}

public class AdminDashboardVm
{
    public decimal TotalRevenue { get; set; }
    public int TotalOrders { get; set; }
    public int ActiveDeliveries { get; set; }
    public int ActiveHubs { get; set; }
    public int TotalHubs { get; set; }
    public List<HubVm> Hubs { get; set; } = new();
    public List<OrderVm> RecentOrders { get; set; } = new();
    public List<string> RevenueLabels { get; set; } = new();
    public List<decimal> RevenueValues { get; set; } = new();
}

public class ReportsVm
{
    public DateTime FromDate { get; set; } = DateTime.Today.AddDays(-7);
    public DateTime ToDate { get; set; } = DateTime.Today;
    public decimal TotalRevenue { get; set; }
    public int ValidOrdersCount { get; set; }
    public decimal AverageOrderValue { get; set; }
    public Dictionary<string, decimal> RevenueByCategory { get; set; } = new();
    public Dictionary<string, decimal> RevenueByPayment { get; set; } = new();
    public Dictionary<string, decimal> RevenueByBrand { get; set; } = new();
    public Dictionary<string, decimal> DailyRevenue { get; set; } = new();
    public int? HubId { get; set; }
    public List<HubVm> Hubs { get; set; } = new();
    public string? Error { get; set; }
    public List<HubUtilizationRowVm> HubRows { get; set; } = new();
}

public class HubUtilizationRowVm
{
    public string HubName { get; set; } = "";
    public int OrdersHandled { get; set; }
    public int AvgPrepMinutes { get; set; }
    public int CurrentLoadPercent { get; set; }
    public int QuietDiscountsGranted { get; set; }
}
