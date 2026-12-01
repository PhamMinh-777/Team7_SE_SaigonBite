using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class PaymentMethod
{
    public string MethodCode { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public bool IsOnline { get; set; }

    public bool AllowLocal { get; set; }

    public bool AllowTourist { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
