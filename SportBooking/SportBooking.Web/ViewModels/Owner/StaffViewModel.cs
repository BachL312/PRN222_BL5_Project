using System.ComponentModel.DataAnnotations;

namespace SportBooking.ViewModels.Owner;

public class StaffAssignmentInput
{
    [Required(ErrorMessage = "Nhập mã nhân viên.")]
    [StringLength(20, ErrorMessage = "Mã nhân viên tối đa 20 ký tự.")]
    [Display(Name = "Mã nhân viên")]
    public string EmployeeCode { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Vị trí tối đa 100 ký tự.")]
    [Display(Name = "Vị trí")]
    public string? Position { get; set; }

    public void Normalize()
    {
        EmployeeCode = EmployeeCode?.Trim() ?? string.Empty;
        Position = string.IsNullOrWhiteSpace(Position) ? null : Position.Trim();
    }
}

public sealed class StaffProvisionInput : StaffAssignmentInput, IValidatableObject
{
    [Required(ErrorMessage = "Nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [StringLength(254, ErrorMessage = "Email tối đa 254 ký tự.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Loại tài khoản")]
    public bool CreateAccount { get; set; }

    [Display(Name = "Họ và tên")]
    public string? FullName { get; set; }

    [Display(Name = "Số điện thoại")]
    public string? PhoneNumber { get; set; }

    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu ban đầu")]
    public string? Password { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!CreateAccount)
        {
            yield break;
        }
        if (string.IsNullOrWhiteSpace(FullName) || FullName.Length > 100)
        {
            yield return new ValidationResult("Nhập họ và tên, tối đa 100 ký tự.", [nameof(FullName)]);
        }
        if (string.IsNullOrEmpty(PhoneNumber) || PhoneNumber.Length > 15 ||
            !PhoneNumber.All(char.IsAscii) || !new PhoneAttribute().IsValid(PhoneNumber))
        {
            yield return new ValidationResult("Nhập số điện thoại hợp lệ, tối đa 15 ký tự.", [nameof(PhoneNumber)]);
        }
        if (Password is null || Password.Length is < 8 or > 128 || string.IsNullOrWhiteSpace(Password))
        {
            yield return new ValidationResult("Nhập mật khẩu từ 8 đến 128 ký tự.", [nameof(Password)]);
        }
    }
}

public sealed class StaffEditInput : StaffAssignmentInput
{
    public string? Version { get; set; }
}

public sealed record StaffListItem(
    int FacilityStaffId, string FullName, string Email, string EmployeeCode, string? Position, string Status);

public sealed record StaffListViewModel(int FacilityId, string FacilityName, IReadOnlyList<StaffListItem> Assignments);

public sealed record StaffProvisionViewModel(int FacilityId, string FacilityName, StaffProvisionInput Input);

public sealed record StaffEditViewModel(
    int FacilityId, string FacilityName, int FacilityStaffId, string FullName, string Email, string Status,
    StaffEditInput Input);
