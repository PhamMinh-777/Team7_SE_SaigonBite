using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class Order
{
    public int OrderId { get; set; }

    public string OrderCode { get; set; } = null!;

    public int CustomerId { get; set; }

    public int HubId { get; set; }

    public int? ShipperId { get; set; }

    public string Status { get; set; } = null!;

    public string DeliveryAddress { get; set; } = null!;

    public decimal DistanceKm { get; set; }

    public decimal SubtotalAmount { get; set; }

    public decimal DeliveryFee { get; set; }

    public decimal RushSurcharge { get; set; }

    public decimal RainSurcharge { get; set; }

    public decimal QuietDiscount { get; set; }

    public decimal QuietRate { get; set; }

    public int? VoucherId { get; set; }

    public decimal VoucherDiscount { get; set; }

    public decimal RawTotal { get; set; }

    public decimal RoundedTotal { get; set; }

    public decimal BaseDeliveryFeeSnapshot { get; set; }

    public decimal FreeDeliveryThresholdSnapshot { get; set; }

    public decimal MinSubtotalSnapshot { get; set; }

    public int MaxLinesSnapshot { get; set; }

    public decimal CodLimitSnapshot { get; set; }

    public string? VoucherTypeSnapshot { get; set; }

    public decimal? VoucherValueSnapshot { get; set; }

    public decimal? VoucherMaxDiscountSnapshot { get; set; }

    public decimal? VoucherMinSubtotalSnapshot { get; set; }

    public decimal? HubLoadAtOrder { get; set; }

    public string PaymentMethod { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public byte[] RowVer { get; set; } = null!;

    public virtual CashCollectionRecord? CashCollectionRecord { get; set; }

    public virtual User Customer { get; set; } = null!;

    public virtual ICollection<DeliveryNote> DeliveryNotes { get; set; } = new List<DeliveryNote>();

    public virtual Hub Hub { get; set; } = null!;

    public virtual ICollection<OrderLine> OrderLines { get; set; } = new List<OrderLine>();

    public virtual ICollection<OrderStatusHistory> OrderStatusHistories { get; set; } = new List<OrderStatusHistory>();

    public virtual Payment? Payment { get; set; }

    public virtual PaymentMethod PaymentMethodNavigation { get; set; } = null!;

    public virtual User? Shipper { get; set; }

    public virtual OrderStatus StatusNavigation { get; set; } = null!;

    public virtual Voucher? Voucher { get; set; }
}
