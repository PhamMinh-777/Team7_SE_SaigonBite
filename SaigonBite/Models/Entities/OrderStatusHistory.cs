using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class OrderStatusHistory
{
    public long HistoryId { get; set; }

    public int OrderId { get; set; }

    public string? FromStatus { get; set; }

    public string ToStatus { get; set; } = null!;

    public int ChangedBy { get; set; }

    public string? Reason { get; set; }

    public DateTime ChangedAt { get; set; }

    public virtual User ChangedByNavigation { get; set; } = null!;

    public virtual OrderStatus? FromStatusNavigation { get; set; }

    public virtual Order Order { get; set; } = null!;

    public virtual OrderStatus ToStatusNavigation { get; set; } = null!;
}
