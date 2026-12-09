using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class BookingPriceDetail
{
    public long PriceDetailId { get; set; }

    public long BookingId { get; set; }

    public int CourtId { get; set; }

    public int? PricingRuleId { get; set; }

    public string PriceType { get; set; } = null!;

    public DateTime StartDateTime { get; set; }

    public DateTime EndDateTime { get; set; }

    public int DurationMinutes { get; set; }

    public decimal PricePerHour { get; set; }

    public decimal Amount { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual CourtPricingRule? CourtPricingRule { get; set; }
}
