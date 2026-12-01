using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class DeliveryNote
{
    public int NoteId { get; set; }

    public int OrderId { get; set; }

    public int ShipperId { get; set; }

    public string Content { get; set; } = null!;

    public string NoteStatus { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual Order Order { get; set; } = null!;

    public virtual User Shipper { get; set; } = null!;
}
