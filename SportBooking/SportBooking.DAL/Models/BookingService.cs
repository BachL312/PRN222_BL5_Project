using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class BookingService
{
    public long BookingServiceId { get; set; }

    public long BookingId { get; set; }

    public int FacilityId { get; set; }

    public int ServiceId { get; set; }

    public string ServiceName { get; set; } = null!;

    public string ServiceType { get; set; } = null!;

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal? Amount { get; set; }

    public int ReturnedQuantity { get; set; }

    public string? Note { get; set; }

    public int AddedBy { get; set; }

    public DateTime AddedAt { get; set; }

    public virtual User AddedByNavigation { get; set; } = null!;

    public virtual Booking Booking { get; set; } = null!;

    public virtual Service Service { get; set; } = null!;
}
