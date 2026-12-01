using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class ShipperProfile
{
    public int UserId { get; set; }

    public string Phone { get; set; } = null!;

    public bool IsAvailable { get; set; }

    public virtual User User { get; set; } = null!;
}
