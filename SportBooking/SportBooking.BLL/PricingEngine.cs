using SportBooking.Models;

namespace SportBooking.BLL;

public static class PricingEngine
{
    // Split on every rule boundary; each segment retains the rate actually used.
    public static List<BookingPriceDetail> Calculate(Court court, DateTime startUtc, DateTime endUtc, string type = "Original")
    {
        if (endUtc <= startUtc)
        {
            throw new BusinessException("Giờ kết thúc phải sau giờ bắt đầu.");
        }

        var start = VietnamTime.Local(startUtc);
        var end = VietnamTime.Local(endUtc);
        var date = DateOnly.FromDateTime(start);
        var rules = court.CourtPricingRules.Where(r => r.IsActive && r.EffectiveFrom <= date && (r.EffectiveTo == null || r.EffectiveTo >= date) &&
            (r.RuleType == "SpecialDate" && r.SpecialDate == date || r.RuleType == "Weekly" && r.DayOfWeek == (byte)start.DayOfWeek)).ToList();
        var cuts = new SortedSet<DateTime> { start, end };
        foreach (var r in rules)
        {
            var a = date.ToDateTime(r.StartTime);
            var b = date.ToDateTime(r.EndTime);
            if (a > start && a < end)
            {
                cuts.Add(a);
            }

            if (b > start && b < end)
            {
                cuts.Add(b);
            }
        }

        var points = cuts.ToList();
        var lines = new List<BookingPriceDetail>();
        for (var i = 0; i < points.Count - 1; i++)
        {
            var time = TimeOnly.FromDateTime(points[i]);
            var candidates = rules.Where(r => r.StartTime <= time && r.EndTime > time).OrderByDescending(r => r.RuleType == "SpecialDate").ToList();
            var rule = candidates.FirstOrDefault();
            if (rule != null && candidates.Count(r => r.RuleType == rule.RuleType) > 1)
            {
                throw new BusinessException("Quy tắc giá chồng lấn. Vui lòng liên hệ cơ sở.");
            }

            var rate = rule?.PricePerHour ?? court.BasePrice;
            if (rate <= 0)
            {
                throw new BusinessException("Sân chưa có giá hợp lệ.");
            }

            var minutes = (int)(points[i + 1] - points[i]).TotalMinutes;
            lines.Add(new BookingPriceDetail
            {
                CourtId = court.CourtId,
                PricingRuleId = rule?.PricingRuleId,
                PriceType = type,
                StartDateTime = VietnamTime.Utc(points[i]),
                EndDateTime = VietnamTime.Utc(points[i + 1]),
                DurationMinutes = minutes,
                PricePerHour = rate,
                Amount = Math.Round(rate * minutes / 60m, 2, MidpointRounding.AwayFromZero),
                CreatedAt = DateTime.UtcNow
            });
        }

        return lines;
    }

    public static decimal RefundPercent(FacilityPolicy policy, DateTime startUtc, DateTime nowUtc, bool operatorCancel)
    {
        var hours = (startUtc - nowUtc).TotalHours;
        if (operatorCancel || hours >= policy.FreeCancelHours)
        {
            return 100m;
        }

        return hours >= policy.PartialCancelHours ? policy.PartialRefundPercent : 0m;
    }
}
