using System.ComponentModel.DataAnnotations;
using SportBooking.BLL;
using SportBooking.Constants;

namespace SportBooking.ViewModels.Owner;

public sealed class CourtEditInput : IValidatableObject
{
    private const string MaxLengthMessage = "{0} tối đa {1} ký tự.";

    [Required(ErrorMessage = "Nhập mã sân.")]
    [StringLength(20, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "Mã sân")]
    public string CourtCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nhập tên sân.")]
    [StringLength(100, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "Tên sân")]
    public string CourtName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Chọn môn thể thao.")]
    [Display(Name = "Môn thể thao")]
    public int? CategoryId { get; set; }

    [StringLength(500, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [StringLength(100, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "Mặt sân")]
    public string? SurfaceType { get; set; }

    [StringLength(50, ErrorMessage = MaxLengthMessage)]
    [Display(Name = "Kích thước")]
    public string? CourtSize { get; set; }

    [Display(Name = "Vị trí sân")]
    public bool IsIndoor { get; set; } = true;

    [Range(1, int.MaxValue, ErrorMessage = "Sức chứa phải lớn hơn 0.")]
    [Display(Name = "Sức chứa")]
    public int? Capacity { get; set; }

    [Required(ErrorMessage = "Nhập giá cơ bản.")]
    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ErrorMessage = "Giá cơ bản phải lớn hơn 0 và có tối đa 16 chữ số trước dấu thập phân.",
        ParseLimitsInInvariantCulture = true)]
    [Display(Name = "Giá cơ bản (₫/giờ)")]
    public decimal? BasePrice { get; set; }

    [Display(Name = "Giờ mở cửa riêng")]
    public TimeOnly? OpeningTime { get; set; }

    [Display(Name = "Giờ đóng cửa riêng")]
    public TimeOnly? ClosingTime { get; set; }

    [Display(Name = "Trạng thái")]
    public string Status { get; set; } = CourtStatus.Active;

    public string? Version { get; set; }

    public void Normalize()
    {
        CourtCode = CourtCode?.Trim() ?? string.Empty;
        CourtName = CourtName?.Trim() ?? string.Empty;
        Description = Description?.Trim();
        SurfaceType = SurfaceType?.Trim();
        CourtSize = CourtSize?.Trim();
        Status = Status?.Trim() ?? string.Empty;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!CourtStatus.Labels.ContainsKey(Status))
        {
            yield return new ValidationResult("Chọn trạng thái sân hợp lệ.", [nameof(Status)]);
        }

        if (BasePrice is decimal price && decimal.Round(price, 2) != price)
        {
            yield return new ValidationResult("Giá cơ bản có tối đa 2 chữ số thập phân.", [nameof(BasePrice)]);
        }

        if (OpeningTime.HasValue != ClosingTime.HasValue)
        {
            yield return new ValidationResult("Nhập cả giờ mở cửa lẫn giờ đóng cửa, hoặc để trống cả hai.",
                [OpeningTime.HasValue ? nameof(ClosingTime) : nameof(OpeningTime)]);
        }
        if (OpeningTime is TimeOnly opening && opening.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            yield return new ValidationResult("Giờ mở cửa chỉ nhập chính xác đến giây.", [nameof(OpeningTime)]);
        }
        if (ClosingTime is TimeOnly closing && closing.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            yield return new ValidationResult("Giờ đóng cửa chỉ nhập chính xác đến giây.", [nameof(ClosingTime)]);
        }
    }
}

public sealed record CourtEditViewModel(
    int FacilityId, string FacilityName, int? CourtId, CourtEditInput Input,
    IReadOnlyList<CourtCategoryOption> Categories, OperatingHours FacilityHours);

public sealed record CourtCategoryOption(int CategoryId, string CategoryName, bool IsActive);

public sealed record CourtListViewModel(
    int FacilityId, string FacilityName, int? CategoryId, string? Status,
    IReadOnlyList<CourtCategoryOption> Categories, IReadOnlyList<CourtListItem> Courts);

public sealed record CourtListItem(int CourtId, string CourtCode, string CourtName, string CategoryName,
    decimal BasePrice, string Status, OperatingHours Hours);
