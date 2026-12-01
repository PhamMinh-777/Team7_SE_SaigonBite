using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class CashCollectionRecord
{
    public int CollectionId { get; set; }

    public int OrderId { get; set; }

    public int ShipperId { get; set; }

    public decimal Amount { get; set; }

    public bool IsConfirmed { get; set; }

    public DateTime CollectedAt { get; set; }

    public virtual Order Order { get; set; } = null!;

    public virtual User Shipper { get; set; } = null!;
}
