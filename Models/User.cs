using System;
using System.Collections.Generic;

namespace CareCurator.Models;

public partial class User
{
    public long UserId { get; set; }

    public string FullName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public string Role { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime? CreatedAt { get; set; }

    public virtual ICollection<Booking> BookingCustomers { get; set; } = new List<Booking>();

    public virtual ICollection<Booking> BookingEmployees { get; set; } = new List<Booking>();

    public virtual EmployeeProfile? EmployeeProfile { get; set; }

    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
