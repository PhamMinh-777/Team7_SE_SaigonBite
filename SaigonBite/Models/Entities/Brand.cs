using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class Brand
{
    public int BrandId { get; set; }

    public string Name { get; set; } = null!;

    public string Description { get; set; } = null!;

    public string? LogoUrl { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsAvailable { get; set; } = true;

    public DateTime UpdatedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<HubBrand> HubBrands { get; set; } = new List<HubBrand>();

    public virtual ICollection<MenuItem> MenuItems { get; set; } = new List<MenuItem>();
}
