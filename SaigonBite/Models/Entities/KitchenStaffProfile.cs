using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class KitchenStaffProfile
{
    public int UserId { get; set; }

    public int HubId { get; set; }

    public string? Phone { get; set; }

    public virtual Hub Hub { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}
