using System.ComponentModel.DataAnnotations;
using SportBooking.Models;

namespace SportBooking.BLL;

public sealed class RegisterInput
{
    [Required, StringLength(100)]
    public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";
    [Required, Phone, StringLength(15)]
    public string PhoneNumber { get; set; } = "";
    [Required, MinLength(8), StringLength(100), DataType(DataType.Password)]
    public string Password { get; set; } = "";
    [Compare(nameof(Password)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class ProfileInput
{
    [Required, StringLength(100)]
    public string FullName { get; set; } = "";
    [Required, Phone, StringLength(15)]
    public string PhoneNumber { get; set; } = "";
}

public sealed class PasswordInput
{
    [Required, DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";
    [Required, MinLength(8), StringLength(100), DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";
    [Compare(nameof(NewPassword)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class SearchInput
{
    public string? Keyword { get; set; }
    public string? Province { get; set; }
    public int? CategoryId { get; set; }
    public int? FacilityId { get; set; }
    [Range(0, 100000000)]
    public decimal? MaxPrice { get; set; }
    public DateTime? Start { get; set; }
    public DateTime? End { get; set; }
}

public sealed class BookingInput
{
    [Range(1, int.MaxValue)]
    public int CourtId { get; set; }
    [Required]
    public DateTime Start { get; set; } = VietnamTime.Now.Date.AddDays(1).AddHours(8);
    [Required]
    public DateTime End { get; set; } = VietnamTime.Now.Date.AddDays(1).AddHours(9);
    [StringLength(100)]
    public string? CustomerName { get; set; }
    [Phone, StringLength(15)]
    public string? CustomerPhone { get; set; }
    [StringLength(500)]
    public string? Note { get; set; }
}

public sealed class ApplicationInput
{
    [Required, StringLength(150)]
    public string FacilityName { get; set; } = "";
    [Required, StringLength(300)]
    public string Address { get; set; } = "";
    [Required, StringLength(100)]
    public string Province { get; set; } = "";
    [Required, StringLength(100)]
    public string Ward { get; set; } = "";
    [Required, Phone, StringLength(15)]
    public string ContactPhone { get; set; } = "";
    [Required, EmailAddress, StringLength(254)]
    public string ContactEmail { get; set; } = "";
    [StringLength(4000)]
    public string? Description { get; set; }
    [Url, StringLength(500)]
    public string? VerificationDocumentUrl { get; set; }
}

public sealed class ComplaintInput
{
    [Range(1, int.MaxValue)]
    public int FacilityId { get; set; }
    public long? BookingId { get; set; }
    [Required, StringLength(200)]
    public string Title { get; set; } = "";
    [Required, StringLength(4000)]
    public string Description { get; set; } = "";
    [Url, StringLength(500)]
    public string? EvidenceUrl { get; set; }
}

public sealed class PaymentInput
{
    public long BookingId { get; set; }
    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal Amount { get; set; }
    [Required]
    public string Method { get; set; } = "BankTransfer";
    [StringLength(100)]
    public string? Reference { get; set; }
    [Url, StringLength(500)]
    public string? ProofUrl { get; set; }
    public long? RelatedPaymentId { get; set; }
}

public record AccountInfo(int UserId, string FullName, string Email, string PhoneNumber, List<string> Roles);
public record BookingQuote(Court Court, FacilityPolicy Policy, List<BookingPriceDetail> Lines, decimal Total, decimal Deposit);
public record BookingDetails(Booking Booking, bool CanOperate, decimal Received, decimal Balance, decimal Refund, List<Service> Services);
public record SearchPage(SearchInput Filter, List<Court> Courts, List<SportCategory> Categories);
public record OperationsPage(List<Facility> Facilities, List<Booking> Bookings, int? FacilityId, DateOnly Date, string? Query, string? Status);
public record Dashboard(int Users, int Facilities, int Bookings, int PendingApplications, int PendingComplaints, decimal Received);
public sealed class CategoryInput
{
    public int CategoryId { get; set; }
    [Required, StringLength(100)]
    public string CategoryName { get; set; } = "";
    [StringLength(500)]
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}
