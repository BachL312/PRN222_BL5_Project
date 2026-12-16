using System.ComponentModel.DataAnnotations;
using SportBooking.Helpers;

namespace SportBooking.ViewModels.Owner;

public sealed class CourtImageInput : IValidatableObject
{
    [Required(ErrorMessage = "Nhập đường dẫn ảnh.")]
    [StringLength(500, ErrorMessage = "Đường dẫn ảnh tối đa 500 ký tự.")]
    [Display(Name = "Đường dẫn ảnh")]
    public string ImageUrl { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nhập thứ tự hiển thị.")]
    [Range(0, int.MaxValue, ErrorMessage = "Thứ tự hiển thị phải từ 0 trở lên.")]
    [Display(Name = "Thứ tự hiển thị")]
    public int? DisplayOrder { get; set; } = 0;

    [Display(Name = "Đặt làm ảnh chính")]
    public bool IsPrimary { get; set; }

    public string? Version { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!WebImageUrl.IsSupported(ImageUrl))
        {
            yield return new ValidationResult("Đường dẫn ảnh phải bắt đầu bằng http:// hoặc https://.", [nameof(ImageUrl)]);
        }
    }
}

public sealed record CourtImageContext(int FacilityId, string FacilityName, int CourtId, string CourtName);

public sealed record CourtImageListViewModel(CourtImageContext Court, IReadOnlyList<CourtImageListItem> Images);

public sealed record CourtImageListItem(int ImageId, string ImageUrl, int DisplayOrder, bool IsPrimary);

public sealed record CourtImageEditViewModel(CourtImageContext Court, int? ImageId, CourtImageInput Input);
