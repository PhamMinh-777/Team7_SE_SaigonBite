using System;
using System.Collections.Generic;

namespace SaigonBite.Models.Entities;

public partial class LocalCustomerProfile
{
    public int UserId { get; set; }

    public string Phone { get; set; } = null!;

    public bool PhoneVerified { get; set; }

    public string? DefaultAddress { get; set; }

    public virtual User User { get; set; } = null!;
}
