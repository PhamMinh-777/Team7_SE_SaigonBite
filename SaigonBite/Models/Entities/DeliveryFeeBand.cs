using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class DeliveryFeeBand
{
    public int BandId { get; set; }

    public decimal MinKm { get; set; }

    public decimal MaxKm { get; set; }

    public decimal Fee { get; set; }
}
