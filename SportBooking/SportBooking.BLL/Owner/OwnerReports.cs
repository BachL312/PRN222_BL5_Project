using Microsoft.EntityFrameworkCore;
using SportBooking.Constants;
using SportBooking.DAL;
using SportBooking.Models;

namespace SportBooking.BLL.Owner;

public sealed class OwnerReports(Repository repository)
{
    public async Task<OwnerDashboardChanges?> ReadDashboardChangesAsync(byte[] publishedBefore, CancellationToken cancellationToken)
    {
        var committedBefore = await repository.ReadCommittedVersionBoundaryAsync(cancellationToken);
        if (publishedBefore.SequenceEqual(committedBefore))
        {
            return null;
        }

        var changedFacilityIds = repository.QueryFacilitiesWithBookingChanges(publishedBefore, committedBefore);
        var recipients = await repository.Query<Facility>().AsNoTracking()
            .Where(facility => changedFacilityIds.Contains(facility.FacilityId) &&
                facility.Owner.Status == "Active" &&
                facility.Owner.UserRoleUsers.Any(assignment => assignment.Role.RoleName == "Owner"))
            .Select(facility => new OwnerDashboardRecipient(facility.OwnerId, facility.FacilityId))
            .ToListAsync(cancellationToken);
        return new OwnerDashboardChanges(committedBefore, recipients);
    }

    public async Task<FinancialReport> GetFinancialAsync(ReportScope scope, CancellationToken cancellationToken)
    {
        var start = scope.Period.StartUtc;
        var end = scope.Period.EndUtc;
        var bookings = ScopedBookings(scope);
        var revenue = await bookings
            .Where(booking => booking.Status == "Completed" && booking.ActualCheckOut >= start && booking.ActualCheckOut < end)
            .GroupBy(booking => new
            {
                booking.CourtId,
                Day = booking.ActualCheckOut!.Value.AddHours(VietnamTime.UtcOffsetHours).Date
            })
            .Select(group => new FinancialPart(group.Key.CourtId, group.Key.Day,
                group.Sum(booking => booking.CourtAmount + booking.ExtensionAmount + booking.ServiceAmount), 0m, 0m))
            .ToListAsync(cancellationToken);

        var cash = await bookings.SelectMany(booking => booking.Payments)
            .Where(payment => payment.Status == "Confirmed" && payment.OccurredAt >= start && payment.OccurredAt < end &&
                (payment.PaymentType == "Deposit" || payment.PaymentType == "FinalPayment" || payment.PaymentType == "Refund"))
            .GroupBy(payment => new
            {
                payment.Booking.CourtId,
                Day = payment.OccurredAt!.Value.AddHours(VietnamTime.UtcOffsetHours).Date
            })
            .Select(group => new FinancialPart(group.Key.CourtId, group.Key.Day, 0m,
                group.Sum(payment => payment.PaymentType != "Refund" ? payment.Amount : 0m),
                group.Sum(payment => payment.PaymentType == "Refund" ? payment.Amount : 0m)))
            .ToListAsync(cancellationToken);

        var parts = revenue.Concat(cash).ToList();
        var byDay = parts.GroupBy(part => DateOnly.FromDateTime(part.Day)).OrderBy(group => group.Key)
            .Select(group => new FinancialReportRow<DateOnly>(group.Key, Sum(group))).ToList();
        var byCourt = parts.GroupBy(part => part.CourtId)
            .Select(group => new FinancialReportRow<int>(group.Key, Sum(group))).ToList();
        return new FinancialReport(Sum(parts), byDay, byCourt);
    }

    public async Task<UsageReport> GetUsageAsync(
        ReportScope scope, DateTime asOfUtc, CancellationToken cancellationToken)
    {
        var start = scope.Period.StartUtc;
        var end = scope.Period.EndUtc;
        var courts = await ScopedCourts(scope).OrderBy(court => court.CourtCode).ThenBy(court => court.CourtId)
            .Select(court => new
            {
                court.CourtId,
                court.CreatedAt,
                Hours = new OperatingHours(court.OpeningTime ?? court.Facility.OpeningTime,
                    court.ClosingTime ?? court.Facility.ClosingTime)
            })
            .ToListAsync(cancellationToken);

        var bookings = ScopedBookings(scope);
        var bookingCounts = await bookings.Where(booking => booking.StartDateTime >= start && booking.StartDateTime < end)
            .GroupBy(booking => new { booking.CourtId, booking.Status })
            .Select(group => new CourtBookingCount(group.Key.CourtId, group.Key.Status, group.LongCount()))
            .ToListAsync(cancellationToken);

        var usage = await bookings
            .Where(booking => booking.ActualCheckIn < end &&
                ((booking.Status == "CheckedIn" && booking.ActualCheckOut == null && asOfUtc > start) ||
                    ((booking.Status == "CheckedIn" || booking.Status == "AwaitingPayment" || booking.Status == "Completed") &&
                        booking.ActualCheckOut > start)))
            .Select(booking => new CourtInterval(booking.CourtId,
                booking.ActualCheckIn!.Value, booking.ActualCheckOut ?? asOfUtc))
            .ToListAsync(cancellationToken);

        var maintenance = await ScopedCourts(scope).SelectMany(court => court.CourtMaintenanceSchedules)
            .Where(schedule => schedule.Status != MaintenanceStatus.Cancelled &&
                schedule.StartDateTime < end && schedule.EndDateTime > start)
            .Select(schedule => new CourtInterval(schedule.CourtId, schedule.StartDateTime, schedule.EndDateTime))
            .ToListAsync(cancellationToken);

        var statusCounts = bookingCounts.GroupBy(count => count.Status)
            .Select(group => new BookingStatusCount(group.Key, group.Sum(item => item.Count)))
            .OrderBy(item => item.Label, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("vi-VN"), false))
            .ToList();
        var countsByCourt = bookingCounts.ToLookup(item => item.CourtId);
        var usageByCourt = usage.ToLookup(item => item.CourtId);
        var maintenanceByCourt = maintenance.ToLookup(item => item.CourtId);
        var hourlyTicks = new decimal[24];
        var courtRows = new List<CourtUsageRow>(courts.Count);

        foreach (var court in courts)
        {
            var courtStart = court.CreatedAt > start ? court.CreatedAt : start;
            var unavailable = MergeClipped(maintenanceByCourt[court.CourtId], courtStart, end);
            var used = MergeClipped(usageByCourt[court.CourtId], courtStart, end);
            long availableTicks = 0;
            long usedTicks = 0;
            var usable = ExcludeMaintenance(used, unavailable).ToList();
            foreach (var (opening, closing) in court.Hours.DailyWindows())
            {
                availableTicks += WindowTicks(courtStart, end, opening, closing) - unavailable.Sum(interval =>
                    WindowTicks(interval.Start, interval.End, opening, closing));
                foreach (var interval in usable)
                {
                    usedTicks += WindowTicks(interval.Start, interval.End, opening, closing);
                    for (var hour = (int)(opening / TimeSpan.TicksPerHour); hour * TimeSpan.TicksPerHour < closing; hour++)
                    {
                        var from = Math.Max(opening, hour * TimeSpan.TicksPerHour);
                        var to = Math.Min(closing, (hour + 1) * TimeSpan.TicksPerHour);
                        hourlyTicks[hour] += WindowTicks(interval.Start, interval.End, from, to);
                    }
                }
            }
            courtRows.Add(new CourtUsageRow(court.CourtId, countsByCourt[court.CourtId].Sum(item => item.Count),
                availableTicks / (decimal)TimeSpan.TicksPerMinute, usedTicks / (decimal)TimeSpan.TicksPerMinute));
        }

        var hours = hourlyTicks.Select((ticks, hour) => new PeakHour(hour, ticks / TimeSpan.TicksPerMinute))
            .Where(hour => hour.UsedMinutes > 0).OrderByDescending(hour => hour.UsedMinutes).ThenBy(hour => hour.Hour)
            .ToList();
        return new UsageReport(courtRows, statusCounts, hours);
    }

    private IQueryable<Court> ScopedCourts(ReportScope scope) =>
        repository.Query<Court>().AsNoTracking().Where(court => court.FacilityId == scope.FacilityId &&
            court.Facility.OwnerId == scope.OwnerId && (scope.CourtId == null || court.CourtId == scope.CourtId));

    private IQueryable<Booking> ScopedBookings(ReportScope scope) =>
        repository.Query<Booking>().AsNoTracking().Where(booking => booking.FacilityId == scope.FacilityId &&
            booking.Facility.OwnerId == scope.OwnerId && (scope.CourtId == null || booking.CourtId == scope.CourtId));

    private static FinancialTotals Sum(IEnumerable<FinancialPart> parts)
    {
        decimal revenue = 0, inflow = 0, refunds = 0;
        foreach (var part in parts)
        {
            revenue += part.Revenue;
            inflow += part.Inflow;
            refunds += part.Refunds;
        }
        return new FinancialTotals(revenue, inflow, refunds);
    }

    private static List<Interval> MergeClipped(IEnumerable<CourtInterval> intervals, DateTime from, DateTime to)
    {
        var result = new List<Interval>();
        if (from >= to)
        {
            return result;
        }

        foreach (var interval in intervals.OrderBy(interval => interval.Start))
        {
            var start = interval.Start > from ? interval.Start : from;
            var end = interval.End < to ? interval.End : to;
            if (start >= end)
            {
                continue;
            }

            if (result.Count == 0 || start > result[^1].End)
            {
                result.Add(new Interval(start, end));
            }
            else if (end > result[^1].End)
            {
                result[^1] = result[^1] with { End = end };
            }
        }
        return result;
    }

    private static IEnumerable<Interval> ExcludeMaintenance(
        IReadOnlyList<Interval> usage, IReadOnlyList<Interval> maintenance)
    {
        var index = 0;
        foreach (var interval in usage)
        {
            var cursor = interval.Start;
            while (index < maintenance.Count && maintenance[index].Start < interval.End)
            {
                var block = maintenance[index];
                if (block.Start > cursor)
                {
                    yield return new Interval(cursor, block.Start);
                }
                if (block.End > cursor)
                {
                    cursor = block.End;
                }
                if (cursor >= interval.End)
                {
                    break;
                }
                index++;
            }
            if (cursor < interval.End)
            {
                yield return new Interval(cursor, interval.End);
            }
        }
    }

    // Count full local days in constant time, then clip the two boundary days.
    private static long WindowTicks(DateTime start, DateTime end, long windowFrom, long windowTo)
    {
        if (start >= end || windowFrom >= windowTo)
        {
            return 0;
        }
        var localStart = VietnamTime.Local(start);
        var localEnd = VietnamTime.Local(end);
        var daysBetween = (localEnd.Date - localStart.Date).Days;
        var first = localStart.TimeOfDay.Ticks;
        var last = localEnd.TimeOfDay.Ticks;
        return daysBetween == 0
            ? Math.Max(0, Math.Min(last, windowTo) - Math.Max(first, windowFrom))
            : Math.Max(0, windowTo - Math.Max(first, windowFrom)) +
                (daysBetween - 1L) * (windowTo - windowFrom) +
                Math.Max(0, Math.Min(last, windowTo) - windowFrom);
    }

    private sealed record FinancialPart(int CourtId, DateTime Day, decimal Revenue, decimal Inflow, decimal Refunds);
    private sealed record CourtBookingCount(int CourtId, string Status, long Count);
    private sealed record CourtInterval(int CourtId, DateTime Start, DateTime End);
    private readonly record struct Interval(DateTime Start, DateTime End);
}
