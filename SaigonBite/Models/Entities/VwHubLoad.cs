using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class VwHubLoad
{
    public int HubId { get; set; }

    public string Name { get; set; } = null!;

    public int KitchenCapacity { get; set; }

    public bool HeavyRainFlag { get; set; }

    public bool IsActive { get; set; }

    public decimal? LoadPercent { get; set; }

    public string LoadBand { get; set; } = null!;
}
