namespace SaigonBite.Services.Payments;

/// <summary>Shared behaviour of the simulated online gateways (no real money is moved).</summary>
public abstract class OnlinePaymentStrategy : IPaymentStrategy
{
    public abstract string Code { get; }
    public abstract string DisplayName { get; }
    public bool IsOnline => true;

    public abstract bool IsAllowedFor(CustomerType customerType);

    public virtual string? ValidateAmount(decimal roundedTotal) =>
        roundedTotal <= 0 ? "Amount must be positive." : null;

    public PaymentResult Charge(string orderCode, decimal amount) =>
        new(true, $"{DisplayName}: paid {amount:N0} VND (simulated).", $"{Code}-{orderCode}-{DateTime.UtcNow:yyyyMMddHHmmss}");

    public PaymentResult Refund(string orderCode, decimal amount) =>
        new(true, $"{DisplayName}: refunded {amount:N0} VND (simulated, 100%).", $"{Code}-RF-{orderCode}");
}

/// <summary>Cash on Delivery – available to both customer types, limited to 1,000,000 VND (BR14).</summary>
public sealed class CodPaymentStrategy : IPaymentStrategy
{
    public const decimal Limit = 1_000_000m;

    public string Code => "COD";
    public string DisplayName => "Cash on Delivery";
    public bool IsOnline => false;

    public bool IsAllowedFor(CustomerType customerType) => true;

    public string? ValidateAmount(decimal roundedTotal) =>
        roundedTotal > Limit ? $"COD is only allowed up to {Limit:N0} VND (BR14)." : null;

    public PaymentResult Charge(string orderCode, decimal amount) =>
        new(true, $"Pay {amount:N0} VND in cash to the shipper.");

    public PaymentResult Refund(string orderCode, decimal amount) =>
        new(true, "Nothing was charged, so no refund is needed.");
}

/// <summary>MoMo e-wallet – Local Customers only (BR13).</summary>
public sealed class MomoPaymentStrategy : OnlinePaymentStrategy
{
    public override string Code => "MOMO";
    public override string DisplayName => "MoMo";
    public override bool IsAllowedFor(CustomerType customerType) => customerType == CustomerType.Local;
}

/// <summary>VNPay – Local Customers only (BR13).</summary>
public sealed class VnPayPaymentStrategy(VnPayGateway gateway, IHttpContextAccessor http) : IPaymentStrategy
{
    public string Code => "VNPAY";
    public string DisplayName => "VNPAY";
    public bool IsOnline => true;
    public bool IsAllowedFor(CustomerType type) => type == CustomerType.Local;
    public string? ValidateAmount(decimal amount) => !gateway.IsConfigured ? "VNPAY is unavailable."
        : amount <= 0 ? "Amount must be positive." : null;

    public PaymentResult Charge(string reference, decimal amount)
    {
        var ctx = http.HttpContext!;
        var ip = ctx.Connection.RemoteIpAddress;
        var address = ip?.IsIPv4MappedToIPv6 == true ? ip.MapToIPv4().ToString() : ip?.ToString();
        var lang = ctx.Request.Query["lang"].ToString();
        var url = gateway.PaymentUrl(reference, amount, address ?? "127.0.0.1", lang);
        return new PaymentResult(true, "Awaiting VNPAY confirmation.", RedirectUrl: url);
    }

    public PaymentResult Refund(string orderCode, decimal amount) =>
        new(true, "VNPAY: any collected payment requires merchant refund review.");
}

/// <summary>Apple Pay – Foreign Tourists only (BR13).</summary>
public sealed class ApplePayPaymentStrategy : OnlinePaymentStrategy
{
    public override string Code => "APPLEPAY";
    public override string DisplayName => "Apple Pay";
    public override bool IsAllowedFor(CustomerType customerType) => customerType == CustomerType.Tourist;
}

/// <summary>PayPal – Foreign Tourists only (BR13).</summary>
public sealed class PayPalPaymentStrategy : OnlinePaymentStrategy
{
    public override string Code => "PAYPAL";
    public override string DisplayName => "PayPal";
    public override bool IsAllowedFor(CustomerType customerType) => customerType == CustomerType.Tourist;
}
