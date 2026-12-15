using System;
using System.Collections.Generic;

namespace CareCurator.Models;

public partial class Review
{
    public long ReviewId { get; set; }

    public long BookingId { get; set; }

    public int Rating { get; set; }

    public string? Comment { get; set; }

    public virtual Booking Booking { get; set; } = null!;
}
