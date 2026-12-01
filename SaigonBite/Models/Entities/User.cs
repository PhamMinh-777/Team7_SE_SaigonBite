using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class User
{
    public int UserId { get; set; }

    public string LoginName { get; set; } = null!;

    public byte[] PasswordHash { get; set; } = null!;

    public byte[] PasswordSalt { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public string UserRole { get; set; } = null!;

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<CashCollectionRecord> CashCollectionRecords { get; set; } = new List<CashCollectionRecord>();

    public virtual ICollection<DeliveryNote> DeliveryNotes { get; set; } = new List<DeliveryNote>();

    public virtual KitchenStaffProfile? KitchenStaffProfile { get; set; }

    public virtual LocalCustomerProfile? LocalCustomerProfile { get; set; }

    public virtual ICollection<Order> OrderCustomers { get; set; } = new List<Order>();

    public virtual ICollection<Order> OrderShippers { get; set; } = new List<Order>();

    public virtual ICollection<OrderStatusHistory> OrderStatusHistories { get; set; } = new List<OrderStatusHistory>();

    public virtual ShipperProfile? ShipperProfile { get; set; }

    public virtual TouristProfile? TouristProfile { get; set; }
}
