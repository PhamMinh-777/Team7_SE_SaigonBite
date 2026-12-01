using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class Payment
{
    public int PaymentId { get; set; }

    public int OrderId { get; set; }

    public string Method { get; set; } = null!;

    public decimal Amount { get; set; }

    public string Status { get; set; } = null!;

    public string? GatewayRef { get; set; }

    public DateTime? PaidAt { get; set; }

    public DateTime? RefundedAt { get; set; }

    public virtual PaymentMethod MethodNavigation { get; set; } = null!;

    public virtual Order Order { get; set; } = null!;
}
