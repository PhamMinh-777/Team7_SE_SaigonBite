using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class HubBrand
{
    public int HubId { get; set; }

    public int BrandId { get; set; }

    public DateTime AssignedAt { get; set; }

    public bool IsActive { get; set; }

    public virtual Brand Brand { get; set; } = null!;

    public virtual Hub Hub { get; set; } = null!;
}
