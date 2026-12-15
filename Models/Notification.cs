using System;
using System.Collections.Generic;

namespace CareCurator.Models;

public partial class Notification
{
    public long NotificationId { get; set; }

    public long UserId { get; set; }

    public string Message { get; set; } = null!;

    public bool IsRead { get; set; }

    public virtual User User { get; set; } = null!;
}
