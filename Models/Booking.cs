using System;
using System.Collections.Generic;

namespace CareCurator.Models;

public partial class Booking
{
    public long BookingId { get; set; }

    public long CustomerId { get; set; }

    public long? EmployeeId { get; set; }

    public long ServiceId { get; set; }

    public DateTime BookingDatetime { get; set; }

    public string Address { get; set; } = null!;

    public string Status { get; set; } = null!;

    public virtual ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();

    public virtual User Customer { get; set; } = null!;

    public virtual User? Employee { get; set; }

    public virtual ICollection<Review> Reviews { get; set; } = new List<Review>();

    public virtual Service Service { get; set; } = null!;
}
