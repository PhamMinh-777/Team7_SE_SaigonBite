using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class PricingConfig
{
    public string ConfigKey { get; set; } = null!;

    public decimal ConfigValue { get; set; }

    public string? Note { get; set; }
}
