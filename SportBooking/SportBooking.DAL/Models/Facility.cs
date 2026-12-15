using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class Facility
{
    public int FacilityId { get; set; }

    public int OwnerId { get; set; }

    public int ApplicationId { get; set; }

    public string FacilityCode { get; set; } = null!;

    public string FacilityName { get; set; } = null!;

    public string? Description { get; set; }

    public string Address { get; set; } = null!;

    public string Province { get; set; } = null!;

    public string Ward { get; set; } = null!;

    public string PhoneNumber { get; set; } = null!;

    public string Email { get; set; } = null!;

    public TimeOnly OpeningTime { get; set; }

    public TimeOnly ClosingTime { get; set; }

    public string? CoverImageUrl { get; set; }

    public string? BankName { get; set; }

    public string? BankAccountNumber { get; set; }

    public string? BankAccountName { get; set; }

    public string Status { get; set; } = null!;

    public string? SuspensionReason { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    public virtual ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();

    public virtual ICollection<Court> Courts { get; set; } = new List<Court>();

    public virtual FacilityPolicy? FacilityPolicy { get; set; }

    public virtual ICollection<FacilityStaff> FacilityStaffs { get; set; } = new List<FacilityStaff>();

    public virtual User Owner { get; set; } = null!;

    public virtual OwnerApplication OwnerApplication { get; set; } = null!;

    public virtual ICollection<Service> Services { get; set; } = new List<Service>();
}
