using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class OrderStatus
{
    public string StatusCode { get; set; } = null!;

    public string Description { get; set; } = null!;

    public bool IsTerminal { get; set; }

    public virtual ICollection<OrderStatusHistory> OrderStatusHistoryFromStatusNavigations { get; set; } = new List<OrderStatusHistory>();

    public virtual ICollection<OrderStatusHistory> OrderStatusHistoryToStatusNavigations { get; set; } = new List<OrderStatusHistory>();

    public virtual ICollection<OrderTransition> OrderTransitionFromStatusNavigations { get; set; } = new List<OrderTransition>();

    public virtual ICollection<OrderTransition> OrderTransitionToStatusNavigations { get; set; } = new List<OrderTransition>();

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
}
