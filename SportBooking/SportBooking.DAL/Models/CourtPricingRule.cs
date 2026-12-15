using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class CourtPricingRule
{
    public int PricingRuleId { get; set; }

    public int CourtId { get; set; }

    public string RuleName { get; set; } = null!;

    public string RuleType { get; set; } = null!;

    public byte? DayOfWeek { get; set; }

    public DateOnly? SpecialDate { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public decimal PricePerHour { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<BookingPriceDetail> BookingPriceDetails { get; set; } = new List<BookingPriceDetail>();

    public virtual Court Court { get; set; } = null!;
}
