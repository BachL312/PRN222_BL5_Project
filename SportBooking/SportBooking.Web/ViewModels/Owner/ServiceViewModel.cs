using System.ComponentModel.DataAnnotations;
using SportBooking.Constants;
using SportBooking.Helpers;

namespace SportBooking.ViewModels.Owner;

public sealed class ServiceInput : IValidatableObject
{
    private const string MaxLengthMessage = "{0} tối đa {1} ký tự.";

    [Required(ErrorMessage = "Nhập mã dịch vụ.")]
    [StringLength(20, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "Mã dịch vụ")]
    public string ServiceCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nhập tên dịch vụ.")]
    [StringLength(150, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "Tên dịch vụ")]
    public string ServiceName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Chọn loại dịch vụ.")]
    [Display(Name = "Loại dịch vụ")]
    public string ServiceType { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nhập đơn vị tính.")]
    [StringLength(30, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "Đơn vị tính")]
    public string Unit { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nhập đơn giá.")]
    [Range(typeof(decimal), "0", "9999999999999999.99",
        ErrorMessage = "Đơn giá phải từ 0 trở lên và có tối đa 16 chữ số trước dấu thập phân.",
        ParseLimitsInInvariantCulture = true)]
    [Display(Name = "Đơn giá (₫)")]
    public decimal? UnitPrice { get; set; }

    [StringLength(500, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [StringLength(500, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "URL ảnh")]
    public string? ImageUrl { get; set; }

    [Display(Name = "Đang cung cấp")]
    public bool IsActive { get; set; }

    public string? Version { get; set; }

    public void Normalize()
    {
        ServiceCode = ServiceCode?.Trim() ?? string.Empty;
        ServiceName = ServiceName?.Trim() ?? string.Empty;
        ServiceType = ServiceType?.Trim() ?? string.Empty;
        Unit = Unit?.Trim() ?? string.Empty;
        Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
        ImageUrl = string.IsNullOrWhiteSpace(ImageUrl) ? null : ImageUrl.Trim();
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!ServiceTypes.Labels.ContainsKey(ServiceType))
        {
            yield return new ValidationResult("Chọn loại dịch vụ Bán hoặc Cho thuê.", [nameof(ServiceType)]);
        }
        if (UnitPrice is decimal price && decimal.Round(price, 2) != price)
        {
            yield return new ValidationResult("Đơn giá có tối đa 2 chữ số thập phân.", [nameof(UnitPrice)]);
        }
        if (ImageUrl is not null && !WebImageUrl.IsValid(ImageUrl))
        {
            yield return new ValidationResult("Nhập URL ảnh bắt đầu bằng http:// hoặc https://.", [nameof(ImageUrl)]);
        }
    }
}

public sealed record ServiceListItem(
    int ServiceId, string ServiceCode, string ServiceName, string ServiceType, string Unit, decimal UnitPrice, bool IsActive);

public sealed record ServiceListViewModel(
    int FacilityId, string FacilityName, string? ServiceType, bool? IsActive, IReadOnlyList<ServiceListItem> Services);

public sealed record ServiceEditViewModel(int FacilityId, string FacilityName, int? ServiceId, ServiceInput Input);
