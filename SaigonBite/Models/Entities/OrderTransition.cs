using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class OrderTransition
{
    public string FromStatus { get; set; } = null!;

    public string ToStatus { get; set; } = null!;

    public string ActorRole { get; set; } = null!;

    public virtual OrderStatus FromStatusNavigation { get; set; } = null!;

    public virtual OrderStatus ToStatusNavigation { get; set; } = null!;
}
