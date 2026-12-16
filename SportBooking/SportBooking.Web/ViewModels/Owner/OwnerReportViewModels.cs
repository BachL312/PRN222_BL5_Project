using System.ComponentModel.DataAnnotations;
using System.Globalization;
using SportBooking.BLL.Owner;

namespace SportBooking.ViewModels.Owner;

public sealed class ReportFilter
{
    [Display(Name = "Sân")]
    public int? CourtId { get; set; }

    [Display(Name = "Từ ngày")]
    public DateOnly? FromDate { get; set; }

    [Display(Name = "Đến ngày")]
    public DateOnly? ToDate { get; set; }
}

public sealed record ReportHeader(
    int FacilityId, string FacilityName, int? CourtId, DateOnly? FromDate, DateOnly? ToDate,
    IReadOnlyList<ReportCourt> Courts, string Action);

public sealed record FinancialReportPage(ReportHeader Header, FinancialReport? Report);

public sealed record UsageReportPage(ReportHeader Header, UsageReport? Report);

public sealed record OwnerDashboardSummary(FinancialReport Financial, UsageReport Usage);

public sealed record OwnerDashboardPage(ReportHeader Header, OwnerDashboardSummary? Summary);

public static class OwnerReportFormat
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    public static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", Vietnamese);

    public static string Amount(decimal value) => value.ToString("#,0.##", Vietnamese);

    public static string Percentage(decimal? value) =>
        value is decimal percent ? $"{Amount(percent)}%" : "Không có dữ liệu";
}
