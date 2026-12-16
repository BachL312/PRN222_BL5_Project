using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class Court
{
    public int CourtId { get; set; }

    public int FacilityId { get; set; }

    public int CategoryId { get; set; }

    public string CourtCode { get; set; } = null!;

    public string CourtName { get; set; } = null!;

    public string? Description { get; set; }

    public string? CourtSize { get; set; }

    public string? SurfaceType { get; set; }

    public bool IsIndoor { get; set; }

    public int? Capacity { get; set; }

    public decimal BasePrice { get; set; }

    public TimeOnly? OpeningTime { get; set; }

    public TimeOnly? ClosingTime { get; set; }

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    public virtual SportCategory Category { get; set; } = null!;

    public virtual ICollection<CourtImage> CourtImages { get; set; } = new List<CourtImage>();

    public virtual ICollection<CourtMaintenanceSchedule> CourtMaintenanceSchedules { get; set; } = new List<CourtMaintenanceSchedule>();

    public virtual ICollection<CourtPricingRule> CourtPricingRules { get; set; } = new List<CourtPricingRule>();

    public virtual Facility Facility { get; set; } = null!;
}
