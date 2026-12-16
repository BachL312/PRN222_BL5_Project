using System.ComponentModel.DataAnnotations;
using System.Globalization;
using SportBooking.BLL;

namespace SportBooking.ViewModels.Owner;

public sealed class MaintenanceInput
{
    public const string LocalDateTimeFormat = "yyyy-MM-dd'T'HH:mm:ss";

    private static readonly string[] LocalDateTimeFormats = ["yyyy-MM-dd'T'HH:mm", LocalDateTimeFormat];

    [Required(ErrorMessage = "Chọn sân cần bảo trì.")]
    [Display(Name = "Sân")]
    public int? CourtId { get; set; }

    [Required(ErrorMessage = "Nhập thời gian bắt đầu.")]
    [Display(Name = "Bắt đầu")]
    public string? StartsAt { get; set; }

    [Required(ErrorMessage = "Nhập thời gian kết thúc.")]
    [Display(Name = "Kết thúc")]
    public string? EndsAt { get; set; }

    [Required(ErrorMessage = "Nhập lý do bảo trì.")]
    [StringLength(500, ErrorMessage = "Lý do bảo trì tối đa 500 ký tự.")]
    [Display(Name = "Lý do bảo trì")]
    public string Reason { get; set; } = string.Empty;

    public string? Version { get; set; }

    public static DateTime? ParseUtc(string? value)
    {
        if (DateTime.TryParseExact(value, LocalDateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            var utc = VietnamTime.Utc(local);
            if (VietnamTime.Local(utc) == local)
            {
                return utc;
            }
        }

        return null;
    }

    public static string FormatInput(DateTime utc) =>
        VietnamTime.Local(utc).ToString(LocalDateTimeFormat, CultureInfo.InvariantCulture);
}

public sealed record MaintenanceCourtOption(int CourtId, string Label);

public sealed record MaintenanceListItem(
    int MaintenanceId, string CourtName, DateTime StartsAtUtc, DateTime EndsAtUtc, string Reason, string Status);

public sealed record MaintenanceListViewModel(
    int FacilityId, string FacilityName, int? CourtId, DateOnly? FromDate, DateOnly? ToDate,
    IReadOnlyList<MaintenanceCourtOption> Courts, IReadOnlyList<MaintenanceListItem> Schedules);

public sealed record MaintenanceEditViewModel(
    int FacilityId, string FacilityName, int? MaintenanceId, MaintenanceInput Input,
    IReadOnlyList<MaintenanceCourtOption> Courts);
