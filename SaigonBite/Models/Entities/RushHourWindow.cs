using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class RushHourWindow
{
    public int WindowId { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public decimal Surcharge { get; set; }

    public bool IsActive { get; set; }
}
