using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class Voucher
{
    public int VoucherId { get; set; }

    public string Code { get; set; } = null!;

    public string VoucherType { get; set; } = null!;

    public decimal Value { get; set; }

    public decimal? MaxDiscount { get; set; }

    public decimal MinSubtotal { get; set; }

    public DateTime? ValidFrom { get; set; }

    public DateTime? ValidTo { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
}
