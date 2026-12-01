using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class Hub
{
    public int HubId { get; set; }

    public string Name { get; set; } = null!;

    public string Address { get; set; } = null!;

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    public int KitchenCapacity { get; set; }

    public bool HeavyRainFlag { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<HubBrand> HubBrands { get; set; } = new List<HubBrand>();

    public virtual ICollection<KitchenStaffProfile> KitchenStaffProfiles { get; set; } = new List<KitchenStaffProfile>();

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
}
