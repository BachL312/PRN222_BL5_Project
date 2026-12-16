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
        var lines = new List<BookingPriceDetail>();
        foreach (var segment in CourtPricing.ResolveRates(court.CourtPricingRules, start, end))
        {
            // Stored booking details are minute-aligned. Each minute uses the rate at its start.
            var from = RoundUpToMinute(segment.Start);
            var to = RoundUpToMinute(segment.End);
            if (from == to)
            {
                continue;
            }

            var rate = segment.Rule?.PricePerHour ?? court.BasePrice;
            if (rate <= 0)
            {
                throw new BusinessException("Sân chưa có giá hợp lệ.");
            }

            var minutes = (int)(to - from).TotalMinutes;
            lines.Add(new BookingPriceDetail
            {
                CourtId = court.CourtId,
                PricingRuleId = segment.Rule?.PricingRuleId,
                PriceType = type,
                StartDateTime = VietnamTime.Utc(from),
                EndDateTime = VietnamTime.Utc(to),
                DurationMinutes = minutes,
                PricePerHour = rate,
                Amount = Math.Round(rate * minutes / 60m, 2, MidpointRounding.AwayFromZero),
                CreatedAt = DateTime.UtcNow
            });
        }

        return lines;
    }

    private static DateTime RoundUpToMinute(DateTime time) =>
        time.AddTicks((TimeSpan.TicksPerMinute - time.Ticks % TimeSpan.TicksPerMinute) % TimeSpan.TicksPerMinute);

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
