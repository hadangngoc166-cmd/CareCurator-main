using System;
using System.Collections.Generic;

namespace CareCurator.Models;

public partial class Complaint
{
    public long ComplaintId { get; set; }

    public long BookingId { get; set; }

    public string Description { get; set; } = null!;

    public string Status { get; set; } = null!;

    public virtual Booking Booking { get; set; } = null!;
}
