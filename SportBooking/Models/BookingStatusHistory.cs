using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class BookingStatusHistory
{
    public long HistoryId { get; set; }

    public long BookingId { get; set; }

    public string? OldStatus { get; set; }

    public string NewStatus { get; set; } = null!;

    public int? ChangedBy { get; set; }

    public string? Reason { get; set; }

    public DateTime ChangedAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual User? ChangedByNavigation { get; set; }
}
