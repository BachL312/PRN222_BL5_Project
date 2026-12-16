using SportBooking.Constants;
using SportBooking.Models;

namespace SportBooking.BLL;

public static class CourtPricing
{
    public static bool Overlaps(CourtPricingRule first, CourtPricingRule second)
    {
        if (first.RuleType != second.RuleType)
        {
            return false;
        }

        var firstEnd = EndTicks(first);
        var secondEnd = EndTicks(second);
        for (var offset = -1; offset <= 1; offset++)
        {
            var shift = offset * TimeSpan.TicksPerDay;
            if (first.StartTime.Ticks >= secondEnd + shift || firstEnd <= second.StartTime.Ticks + shift)
            {
                continue;
            }

            if (first.RuleType == PricingRuleType.SpecialDate)
            {
                if (first.SpecialDate!.Value.DayNumber + offset == second.SpecialDate!.Value.DayNumber)
                {
                    return true;
                }
                continue;
            }

            var from = Math.Max(first.EffectiveFrom.DayNumber, second.EffectiveFrom.DayNumber - offset);
            var to = Math.Min((first.EffectiveTo ?? DateOnly.MaxValue).DayNumber,
                (second.EffectiveTo ?? DateOnly.MaxValue).DayNumber - offset);
            if (from > to)
            {
                continue;
            }

            var firstDay = first.DayOfWeek!.Value;
            var secondDay = second.DayOfWeek == PricingRuleType.AllDays
                ? PricingRuleType.AllDays
                : (second.DayOfWeek!.Value - offset + 7) % 7;
            if (firstDay != PricingRuleType.AllDays && secondDay != PricingRuleType.AllDays && firstDay != secondDay)
            {
                continue;
            }

            var weekday = firstDay == PricingRuleType.AllDays ? secondDay : firstDay;
            if (weekday == PricingRuleType.AllDays || (weekday - (int)DateOnly.FromDayNumber(from).DayOfWeek + 7) % 7 <= to - from)
            {
                return true;
            }
        }
        return false;
    }

    public static IReadOnlyList<CourtRatePeriod> GetDailyRates(
        DateOnly date, OperatingHours hours, decimal basePrice, IReadOnlyList<CourtPricingRule> rules)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue);
        var periods = new List<CourtRatePeriod>();
        foreach (var (from, to) in hours.DailyWindows())
        {
            var end = midnight.AddTicks(Math.Min(to, DateTime.MaxValue.Ticks - midnight.Ticks));
            foreach (var segment in ResolveRates(rules, midnight.AddTicks(from), end))
            {
                var id = segment.Rule?.PricingRuleId;
                if (periods.Count > 0 && periods[^1].PricingRuleId == id && periods[^1].End == segment.Start)
                {
                    periods[^1] = periods[^1] with { End = segment.End };
                }
                else
                {
                    periods.Add(new CourtRatePeriod(segment.Start, segment.End, segment.Rule?.PricePerHour ?? basePrice,
                        id, segment.Rule?.RuleName));
                }
            }
        }
        return periods;
    }

    internal static IEnumerable<RateSegment> ResolveRates(IEnumerable<CourtPricingRule> rules, DateTime start, DateTime end)
    {
        var occurrences = new List<RateSegment>();
        var cuts = new SortedSet<DateTime> { start, end };
        var firstDate = Math.Max(0, DateOnly.FromDateTime(start).DayNumber - 1);
        var lastDate = DateOnly.FromDateTime(end).DayNumber;
        foreach (var rule in rules.Where(rule => rule.IsActive))
        {
            var daysFrom = Math.Max(firstDate, rule.EffectiveFrom.DayNumber);
            var daysTo = Math.Min(lastDate, (rule.EffectiveTo ?? DateOnly.MaxValue).DayNumber);
            for (var dayNumber = daysFrom; dayNumber <= daysTo; dayNumber++)
            {
                var date = DateOnly.FromDayNumber(dayNumber);
                var applies = rule.RuleType switch
                {
                    PricingRuleType.Weekly => rule.DayOfWeek == PricingRuleType.AllDays || rule.DayOfWeek == (byte)date.DayOfWeek,
                    PricingRuleType.SpecialDate => rule.SpecialDate == date,
                    _ => false
                };
                if (!applies)
                {
                    continue;
                }

                var midnight = date.ToDateTime(TimeOnly.MinValue);
                var from = midnight.AddTicks(rule.StartTime.Ticks);
                var to = midnight.AddTicks(Math.Min(EndTicks(rule), DateTime.MaxValue.Ticks - midnight.Ticks));
                if (from >= end || to <= start || from >= to)
                {
                    continue;
                }

                from = from < start ? start : from;
                to = to > end ? end : to;
                occurrences.Add(new RateSegment(from, to, rule));
                cuts.Add(from);
                cuts.Add(to);
            }
        }

        var ordered = occurrences.OrderByDescending(occurrence => occurrence.Rule!.RuleType == PricingRuleType.SpecialDate).ToList();
        var points = cuts.ToArray();
        for (var index = 0; index < points.Length - 1; index++)
        {
            var from = points[index];
            var candidates = ordered.Where(occurrence => occurrence.Start <= from && from < occurrence.End);
            var rule = candidates.FirstOrDefault().Rule;
            if (rule is not null && candidates.Count(occurrence => occurrence.Rule!.RuleType == rule.RuleType) > 1)
            {
                throw new BusinessException("Quy tắc giá chồng lấn. Vui lòng liên hệ cơ sở.");
            }
            yield return new RateSegment(from, points[index + 1], rule);
        }
    }

    private static long EndTicks(CourtPricingRule rule) =>
        rule.EndTime.Ticks + (rule.EndTime < rule.StartTime ? TimeSpan.TicksPerDay : 0);

    internal readonly record struct RateSegment(DateTime Start, DateTime End, CourtPricingRule? Rule);
}

public sealed record CourtRatePeriod(DateTime Start, DateTime End, decimal PricePerHour, int? PricingRuleId, string? RuleName);
