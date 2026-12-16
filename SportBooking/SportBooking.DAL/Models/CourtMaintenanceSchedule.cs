using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class CourtMaintenanceSchedule
{
    public int MaintenanceId { get; set; }

    public int CourtId { get; set; }

    public DateTime StartDateTime { get; set; }

    public DateTime EndDateTime { get; set; }

    public string Reason { get; set; } = null!;

    public string Status { get; set; } = null!;

    public int CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public virtual Court Court { get; set; } = null!;

    public virtual User CreatedByNavigation { get; set; } = null!;
}
