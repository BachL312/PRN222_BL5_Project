using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class Booking
{
    public long BookingId { get; set; }

    public string BookingCode { get; set; } = null!;

    public int FacilityId { get; set; }

    public int CourtId { get; set; }

    public int? CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public string CustomerPhone { get; set; } = null!;

    public string BookingSource { get; set; } = null!;

    public DateTime StartDateTime { get; set; }

    public DateTime EndDateTime { get; set; }

    public DateTime? ActualCheckIn { get; set; }

    public DateTime? ActualCheckOut { get; set; }

    public decimal CourtAmount { get; set; }

    public decimal ExtensionAmount { get; set; }

    public decimal ServiceAmount { get; set; }

    public decimal DepositPercent { get; set; }

    public decimal DepositRequired { get; set; }

    public decimal CancellationFee { get; set; }

    public string PolicySnapshot { get; set; } = null!;

    public string Status { get; set; } = null!;

    public string? Note { get; set; }

    public DateTime? HoldExpiresAt { get; set; }

    public string? CancelReason { get; set; }

    public DateTime? CancelledAt { get; set; }

    public int? CancelledBy { get; set; }

    public int CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<BookingPriceDetail> BookingPriceDetails { get; set; } = new List<BookingPriceDetail>();

    public virtual ICollection<BookingService> BookingServices { get; set; } = new List<BookingService>();

    public virtual ICollection<BookingStatusHistory> BookingStatusHistories { get; set; } = new List<BookingStatusHistory>();

    public virtual User? CancelledByNavigation { get; set; }

    public virtual ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();

    public virtual Court Court { get; set; } = null!;

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? Customer { get; set; }

    public virtual Facility Facility { get; set; } = null!;

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
