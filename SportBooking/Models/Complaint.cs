using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class Complaint
{
    public long ComplaintId { get; set; }

    public int CustomerId { get; set; }

    public int FacilityId { get; set; }

    public long? BookingId { get; set; }

    public string Title { get; set; } = null!;

    public string Description { get; set; } = null!;

    public string? EvidenceUrl { get; set; }

    public string Status { get; set; } = null!;

    public string? AdminResponse { get; set; }

    public int? ResolvedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public virtual Booking? Booking { get; set; }

    public virtual User Customer { get; set; } = null!;

    public virtual Facility Facility { get; set; } = null!;

    public virtual User? ResolvedByNavigation { get; set; }
}
