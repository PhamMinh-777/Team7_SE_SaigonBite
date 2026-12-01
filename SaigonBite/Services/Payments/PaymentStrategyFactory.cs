namespace SaigonBite.Services.Payments;

/// <summary>
/// Picks the payment strategy for a customer (CRC: PaymentStrategyFactory → User, IPaymentStrategy).
/// All strategies are injected through DI, so registering a new IPaymentStrategy is enough to offer it.
/// </summary>
public class PaymentStrategyFactory
{
    private readonly IReadOnlyList<IPaymentStrategy> _strategies;

    public PaymentStrategyFactory(IEnumerable<IPaymentStrategy> strategies)
    {
        _strategies = strategies.ToList();
    }

    /// <summary>Payment methods the given customer type may choose (FR7, BR13).</summary>
    public IReadOnlyList<IPaymentStrategy> ForCustomer(CustomerType customerType) =>
        _strategies.Where(s => s.IsAllowedFor(customerType)).ToList();

    public IPaymentStrategy? Find(string? code) =>
        _strategies.FirstOrDefault(s => string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase));

    /// <summary>Returns the strategy, or throws when the method does not exist or is not allowed (BR13).</summary>
    public IPaymentStrategy GetFor(string? code, CustomerType customerType)
    {
        var strategy = Find(code)
            ?? throw new OrderRuleException("Unknown payment method.", "Phương thức thanh toán không hợp lệ.");
        if (!strategy.IsAllowedFor(customerType))
            throw new OrderRuleException(
                $"{strategy.DisplayName} is not available for this customer type (BR13).",
                $"{strategy.DisplayName} không áp dụng cho loại khách hàng này (BR13).");
        return strategy;
    }
}
