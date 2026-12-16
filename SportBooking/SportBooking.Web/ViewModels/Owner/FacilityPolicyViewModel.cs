using System.ComponentModel.DataAnnotations;

namespace SportBooking.ViewModels.Owner;

public sealed class FacilityPolicyInput : IValidatableObject
{
    private const string RequiredMessage = "Nhập {0}.";
    private const string NonNegativeMessage = "{0} phải từ 0 trở lên.";
    private const string PositiveMessage = "{0} phải lớn hơn 0.";
    private const string PercentageMessage = "{0} phải từ 0 đến 100%.";

    [Required(ErrorMessage = "Chọn bước đặt sân.")]
    [Display(Name = "Bước đặt sân")]
    public int? SlotMinutes { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(1, 1440, ErrorMessage = "{0} phải từ 1 đến 1.440 phút.")]
    [Display(Name = "Thời lượng tối thiểu (phút)")]
    public int? MinBookingMinutes { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(1, 1440, ErrorMessage = "{0} phải từ 1 đến 1.440 phút.")]
    [Display(Name = "Thời lượng tối đa (phút)")]
    public int? MaxBookingMinutes { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(0, int.MaxValue, ErrorMessage = NonNegativeMessage)]
    [Display(Name = "Số ngày đặt trước tối đa")]
    public int? MaxAdvanceDays { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(typeof(decimal), "0", "100", ErrorMessage = PercentageMessage)]
    [Display(Name = "Tỷ lệ đặt cọc (%)")]
    public decimal? DepositPercent { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(1, int.MaxValue, ErrorMessage = PositiveMessage)]
    [Display(Name = "Thời gian giữ chỗ (phút)")]
    public int? HoldMinutes { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(1, int.MaxValue, ErrorMessage = PositiveMessage)]
    [Display(Name = "Thời gian xác minh cọc (phút)")]
    public int? VerificationMinutes { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(0, int.MaxValue, ErrorMessage = NonNegativeMessage)]
    [Display(Name = "Hủy miễn phí trước (giờ)")]
    public int? FreeCancelHours { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(0, int.MaxValue, ErrorMessage = NonNegativeMessage)]
    [Display(Name = "Hoàn một phần khi hủy trước (giờ)")]
    public int? PartialCancelHours { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(typeof(decimal), "0", "100", ErrorMessage = PercentageMessage)]
    [Display(Name = "Tỷ lệ hoàn một phần (%)")]
    public decimal? PartialRefundPercent { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(0, int.MaxValue, ErrorMessage = NonNegativeMessage)]
    [Display(Name = "Cho phép check-in sớm (phút)")]
    public int? EarlyCheckInMinutes { get; set; }

    [Required(ErrorMessage = RequiredMessage)]
    [Range(0, int.MaxValue, ErrorMessage = NonNegativeMessage)]
    [Display(Name = "Đánh dấu vắng mặt sau giờ bắt đầu (phút)")]
    public int? NoShowMinutes { get; set; }

    public string? Version { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SlotMinutes is int slot && slot is 30 or 60)
        {
            if (MinBookingMinutes is int minimum && minimum % slot != 0)
            {
                yield return new ValidationResult("Thời lượng tối thiểu phải là bội số của bước đặt.",
                    [nameof(MinBookingMinutes)]);
            }
            if (MaxBookingMinutes is int maximum && maximum % slot != 0)
            {
                yield return new ValidationResult("Thời lượng tối đa phải là bội số của bước đặt.",
                    [nameof(MaxBookingMinutes)]);
            }
        }
        else
        {
            yield return new ValidationResult("Bước đặt sân phải là 30 hoặc 60 phút.", [nameof(SlotMinutes)]);
        }
        if (MinBookingMinutes > MaxBookingMinutes)
        {
            yield return new ValidationResult("Thời lượng tối đa phải bằng hoặc lớn hơn thời lượng tối thiểu.",
                [nameof(MaxBookingMinutes)]);
        }
        if (FreeCancelHours < PartialCancelHours)
        {
            yield return new ValidationResult("Mốc hủy miễn phí phải bằng hoặc lớn hơn mốc hoàn một phần.",
                [nameof(FreeCancelHours)]);
        }
        if (DepositPercent is decimal deposit && decimal.Round(deposit, 2) != deposit)
        {
            yield return new ValidationResult("Tỷ lệ đặt cọc có tối đa 2 chữ số thập phân.", [nameof(DepositPercent)]);
        }
        if (PartialRefundPercent is decimal refund && decimal.Round(refund, 2) != refund)
        {
            yield return new ValidationResult("Tỷ lệ hoàn một phần có tối đa 2 chữ số thập phân.", [nameof(PartialRefundPercent)]);
        }
    }
}

public sealed record FacilityPolicyViewModel(
    int FacilityId, string FacilityName, bool HasPolicy, FacilityPolicyInput Input);
