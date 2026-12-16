namespace SportBooking.BLL.Owner;

public sealed record ReportCourt(int CourtId, string CourtName, string CourtCode, DateTime CreatedAt)
{
    public string Label => CourtCode + " · " + CourtName;
}

public readonly record struct ReportPeriod(DateOnly FromDate, DateOnly ToDate)
{
    public DateTime StartUtc => VietnamTime.Utc(FromDate.ToDateTime(TimeOnly.MinValue));

    public DateTime EndUtc => ToDate == DateOnly.MaxValue
        ? VietnamTime.Utc(DateTime.MaxValue).AddTicks(1)
        : VietnamTime.Utc(ToDate.AddDays(1).ToDateTime(TimeOnly.MinValue));
}

public sealed record ReportScope(int OwnerId, int FacilityId, int? CourtId, ReportPeriod Period);

public sealed record OwnerDashboardRecipient(int OwnerId, int FacilityId);

public sealed record OwnerDashboardChanges(byte[] CommittedBefore, IReadOnlyList<OwnerDashboardRecipient> Recipients);

public readonly record struct FinancialTotals(decimal Revenue, decimal Inflow, decimal Refunds)
{
    public decimal NetCash => Inflow - Refunds;
}

public sealed record FinancialReportRow<T>(T Key, FinancialTotals Totals);

public sealed record FinancialReport(
    FinancialTotals Totals,
    IReadOnlyList<FinancialReportRow<DateOnly>> ByDay,
    IReadOnlyList<FinancialReportRow<int>> ByCourt);

public sealed record BookingStatusCount(string Status, long Count)
{
    public string Label => Status switch
    {
        "PendingDeposit" => "Chờ đặt cọc",
        "PendingVerification" => "Chờ xác minh cọc",
        "Confirmed" => "Đã xác nhận",
        "CheckedIn" => "Đã check-in",
        "AwaitingPayment" => "Chờ thanh toán",
        "Completed" => "Đã hoàn thành",
        "Cancelled" => "Đã hủy",
        "Expired" => "Hết hạn",
        "NoShow" => "Không đến",
        _ => Status
    };
}

public sealed record CourtUsageRow(int CourtId, long Bookings, decimal AvailableMinutes, decimal UsedMinutes)
{
    public decimal? Utilization => AvailableMinutes > 0 ? UsedMinutes / AvailableMinutes * 100 : null;
}

public sealed record PeakHour(int Hour, decimal UsedMinutes)
{
    public string Label => $"{Hour:00}:00–{Hour + 1:00}:00";
}

public sealed record UsageReport(
    IReadOnlyList<CourtUsageRow> ByCourt, IReadOnlyList<BookingStatusCount> StatusCounts, IReadOnlyList<PeakHour> PeakHours)
{
    public long TotalBookings => StatusCounts.Sum(item => item.Count);
    public decimal AvailableMinutes => ByCourt.Sum(item => item.AvailableMinutes);
    public decimal UsedMinutes => ByCourt.Sum(item => item.UsedMinutes);
    public decimal? Utilization => AvailableMinutes > 0 ? UsedMinutes / AvailableMinutes * 100 : null;
}
