using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class FacilityPolicy
{
    public int PolicyId { get; set; }

    public int FacilityId { get; set; }

    public decimal DepositPercent { get; set; }

    public int MinBookingMinutes { get; set; }

    public int MaxBookingMinutes { get; set; }

    public int SlotMinutes { get; set; }

    public int MaxAdvanceDays { get; set; }

    public int HoldMinutes { get; set; }

    public int VerificationMinutes { get; set; }

    public int FreeCancelHours { get; set; }

    public int PartialCancelHours { get; set; }

    public decimal PartialRefundPercent { get; set; }

    public int NoShowMinutes { get; set; }

    public int EarlyCheckInMinutes { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual Facility Facility { get; set; } = null!;
}
