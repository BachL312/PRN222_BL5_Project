using System.ComponentModel.DataAnnotations;
using SportBooking.Helpers;

namespace SportBooking.BLL.Owner;

public sealed class FacilityProfileInput : IValidatableObject
{
    private const string MaxLengthMessage = "{0} tối đa {1} ký tự.";

    [Display(Name = "Tên cơ sở")]
    [Required(ErrorMessage = "Nhập tên cơ sở.")]
    [StringLength(150, ErrorMessage = MaxLengthMessage)]
    public string FacilityName { get; set; } = string.Empty;

    [Display(Name = "Mô tả")]
    [StringLength(500, ErrorMessage = MaxLengthMessage)]
    public string? Description { get; set; }

    [Display(Name = "Địa chỉ")]
    [Required(ErrorMessage = "Nhập địa chỉ.")]
    [StringLength(300, ErrorMessage = MaxLengthMessage)]
    public string Address { get; set; } = string.Empty;

    [Display(Name = "Tỉnh hoặc thành phố")]
    [Required(ErrorMessage = "Nhập tỉnh hoặc thành phố.")]
    [StringLength(100, ErrorMessage = MaxLengthMessage)]
    public string Province { get; set; } = string.Empty;

    [Display(Name = "Phường hoặc xã")]
    [Required(ErrorMessage = "Nhập phường hoặc xã.")]
    [StringLength(100, ErrorMessage = MaxLengthMessage)]
    public string Ward { get; set; } = string.Empty;

    [Display(Name = "Số điện thoại")]
    [Required(ErrorMessage = "Nhập số điện thoại.")]
    [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
    [StringLength(15, ErrorMessage = MaxLengthMessage)]
    public string PhoneNumber { get; set; } = string.Empty;

    [Display(Name = "Email liên hệ")]
    [Required(ErrorMessage = "Nhập email liên hệ.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [StringLength(254, ErrorMessage = MaxLengthMessage)]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Giờ mở cửa")]
    [Required(ErrorMessage = "Nhập giờ mở cửa.")]
    public TimeOnly? OpeningTime { get; set; }

    [Display(Name = "Giờ đóng cửa")]
    [Required(ErrorMessage = "Nhập giờ đóng cửa.")]
    public TimeOnly? ClosingTime { get; set; }

    [Display(Name = "Đường dẫn ảnh bìa")]
    [StringLength(500, ErrorMessage = MaxLengthMessage)]
    public string? CoverImageUrl { get; set; }

    [Display(Name = "Tên ngân hàng")]
    [StringLength(100, ErrorMessage = MaxLengthMessage)]
    public string? BankName { get; set; }

    [Display(Name = "Số tài khoản")]
    [StringLength(30, ErrorMessage = MaxLengthMessage)]
    public string? BankAccountNumber { get; set; }

    [Display(Name = "Tên chủ tài khoản")]
    [StringLength(150, ErrorMessage = MaxLengthMessage)]
    public string? BankAccountName { get; set; }

    public void Normalize()
    {
        FacilityName = FacilityName?.Trim() ?? string.Empty;
        Description = NormalizeOptional(Description);
        Address = Address?.Trim() ?? string.Empty;
        Province = Province?.Trim() ?? string.Empty;
        Ward = Ward?.Trim() ?? string.Empty;
        PhoneNumber = PhoneNumber?.Trim() ?? string.Empty;
        Email = Email?.Trim() ?? string.Empty;
        CoverImageUrl = NormalizeOptional(CoverImageUrl);
        BankName = NormalizeOptional(BankName);
        BankAccountNumber = NormalizeOptional(BankAccountNumber);
        BankAccountName = NormalizeOptional(BankAccountName);
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OpeningTime is TimeOnly opening && opening.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            yield return new ValidationResult("Giờ mở cửa chỉ nhập chính xác đến giây.", [nameof(OpeningTime)]);
        }
        if (ClosingTime is TimeOnly closing && closing.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            yield return new ValidationResult("Giờ đóng cửa chỉ nhập chính xác đến giây.", [nameof(ClosingTime)]);
        }

        var bankFields = new[] { BankName, BankAccountNumber, BankAccountName };
        if (bankFields.Any(value => value is null) && bankFields.Any(value => value is not null))
        {
            yield return new ValidationResult(
                "Điền đủ tên ngân hàng, số tài khoản và tên chủ tài khoản hoặc để trống cả ba.",
                [nameof(BankName)]);
        }

        if (CoverImageUrl is not null && !WebImageUrl.IsSupported(CoverImageUrl))
        {
            yield return new ValidationResult("Đường dẫn ảnh bìa phải bắt đầu bằng http:// hoặc https://.", [nameof(CoverImageUrl)]);
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
