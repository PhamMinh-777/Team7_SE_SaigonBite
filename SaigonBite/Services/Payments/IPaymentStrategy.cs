namespace SaigonBite.Services.Payments;

/// <summary>Customer types that may place orders (BR13).</summary>
public enum CustomerType
{
    Local,
    Tourist
}

/// <summary>Result of a simulated payment-gateway call.</summary>
public sealed record PaymentResult(bool Success, string Message, string? GatewayRef = null, string? RedirectUrl = null);

/// <summary>
/// Strategy pattern for payment methods (NFR2, CRC "PaymentStrategyFactory").
/// Each payment method is its own class, so a new method (e.g. a Week-5 change request)
/// is added as a new class + one DI registration, without editing checkout code or the existing strategies.
/// The database (usp_PlaceOrder) still re-checks BR13/BR14 as the final authority.
/// </summary>
public interface IPaymentStrategy
{
    /// <summary>Code stored in dbo.PaymentMethods.MethodCode (COD, MOMO, VNPAY, APPLEPAY, PAYPAL).</summary>
    string Code { get; }

    string DisplayName { get; }

    /// <summary>Online methods are charged at checkout and refunded 100% on cancellation (FR10).</summary>
    bool IsOnline { get; }

    /// <summary>BR13: which customer type may use this method.</summary>
    bool IsAllowedFor(CustomerType customerType);

    /// <summary>BR14 and other method-specific limits. Returns null when the amount is acceptable.</summary>
    string? ValidateAmount(decimal roundedTotal);

    /// <summary>Simulated charge after the order is saved.</summary>
    PaymentResult Charge(string orderCode, decimal amount);

    /// <summary>Simulated refund when an online-paid order is cancelled (FR10).</summary>
    PaymentResult Refund(string orderCode, decimal amount);
}
