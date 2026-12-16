using System.ComponentModel.DataAnnotations;
using SportBooking.Constants;
using SportBooking.BLL;

namespace SportBooking.ViewModels.Owner;

public sealed class PricingRuleInput : IValidatableObject
{
    [Required(ErrorMessage = "Chọn sân.")]
    [Display(Name = "Sân")]
    public int? CourtId { get; set; }

    [Required(ErrorMessage = "Nhập tên quy tắc.")]
    [StringLength(100, ErrorMessage = "Tên quy tắc tối đa 100 ký tự.")]
    [Display(Name = "Tên quy tắc")]
    public string RuleName { get; set; } = string.Empty;

    [Display(Name = "Loại quy tắc")]
    public string RuleType { get; set; } = PricingRuleType.Weekly;

    [Display(Name = "Ngày trong tuần")]
    public byte? DayOfWeek { get; set; }

    [Display(Name = "Ngày đặc biệt")]
    public DateOnly? SpecialDate { get; set; }

    [Required(ErrorMessage = "Nhập giờ bắt đầu.")]
    [Display(Name = "Giờ bắt đầu")]
    public TimeOnly? StartTime { get; set; }

    [Required(ErrorMessage = "Nhập giờ kết thúc.")]
    [Display(Name = "Giờ kết thúc")]
    public TimeOnly? EndTime { get; set; }

    [Required(ErrorMessage = "Nhập giá theo giờ.")]
    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ErrorMessage = "Giá theo giờ phải lớn hơn 0 và có tối đa 16 chữ số trước dấu thập phân.",
        ParseLimitsInInvariantCulture = true)]
    [Display(Name = "Giá theo giờ (₫)")]
    public decimal? PricePerHour { get; set; }

    [Required(ErrorMessage = "Nhập ngày bắt đầu hiệu lực.")]
    [Display(Name = "Hiệu lực từ ngày")]
    public DateOnly? EffectiveFrom { get; set; }

    [Display(Name = "Hiệu lực đến hết ngày")]
    public DateOnly? EffectiveTo { get; set; }

    [Display(Name = "Đang áp dụng")]
    public bool IsActive { get; set; }

    public string? Version { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!PricingRuleType.Labels.ContainsKey(RuleType))
        {
            yield return new ValidationResult("Chọn loại quy tắc hợp lệ.", [nameof(RuleType)]);
        }
        if (StartTime.HasValue && StartTime == EndTime)
        {
            yield return new ValidationResult("Giờ kết thúc phải khác giờ bắt đầu.", [nameof(EndTime)]);
        }
        if (StartTime is TimeOnly start && start.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            yield return new ValidationResult("Giờ bắt đầu chỉ nhập chính xác đến giây.", [nameof(StartTime)]);
        }
        if (EndTime is TimeOnly end && end.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            yield return new ValidationResult("Giờ kết thúc chỉ nhập chính xác đến giây.", [nameof(EndTime)]);
        }
        if (EffectiveTo < EffectiveFrom)
        {
            yield return new ValidationResult(
                "Ngày kết thúc hiệu lực phải bằng hoặc sau ngày bắt đầu.", [nameof(EffectiveTo)]);
        }
        if (RuleType == PricingRuleType.Weekly && DayOfWeek is null or > PricingRuleType.AllDays)
        {
            yield return new ValidationResult("Chọn một thứ hoặc cả tuần.", [nameof(DayOfWeek)]);
        }
        if (RuleType == PricingRuleType.SpecialDate &&
            (SpecialDate is null || SpecialDate < EffectiveFrom || SpecialDate > EffectiveTo))
        {
            yield return new ValidationResult("Chọn ngày đặc biệt nằm trong khoảng hiệu lực.", [nameof(SpecialDate)]);
        }
        if (PricePerHour is decimal price && decimal.Round(price, 2) != price)
        {
            yield return new ValidationResult("Giá theo giờ có tối đa 2 chữ số thập phân.", [nameof(PricePerHour)]);
        }
    }
}

public sealed record PricingCourtOption(int CourtId, string Label, decimal BasePrice, OperatingHours Hours);

public sealed record PricingRuleListItem(
    int PricingRuleId, string CourtName, string RuleName, string RuleType, byte? DayOfWeek, DateOnly? SpecialDate,
    TimeOnly StartTime, TimeOnly EndTime, decimal PricePerHour, DateOnly EffectiveFrom, DateOnly? EffectiveTo, bool IsActive);

public sealed record PricingListViewModel(
    int FacilityId, string FacilityName, int? CourtId, DateOnly? Date, IReadOnlyList<PricingCourtOption> Courts,
    IReadOnlyList<PricingRuleListItem> Rules, IReadOnlyList<CourtRatePeriod> DailyRates);

public sealed record PricingEditViewModel(
    int FacilityId, string FacilityName, int? PricingRuleId, PricingRuleInput Input,
    IReadOnlyList<PricingCourtOption> Courts);
