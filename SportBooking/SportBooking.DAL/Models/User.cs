using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class User
{
    public int UserId { get; set; }

    public string FullName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public string PhoneNumber { get; set; } = null!;

    public string? AvatarUrl { get; set; }

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();

    public virtual ICollection<Booking> BookingCancelledByNavigations { get; set; } = new List<Booking>();

    public virtual ICollection<Booking> BookingCreatedByNavigations { get; set; } = new List<Booking>();

    public virtual ICollection<Booking> BookingCustomers { get; set; } = new List<Booking>();

    public virtual ICollection<BookingService> BookingServices { get; set; } = new List<BookingService>();

    public virtual ICollection<BookingStatusHistory> BookingStatusHistories { get; set; } = new List<BookingStatusHistory>();

    public virtual ICollection<Complaint> ComplaintCustomers { get; set; } = new List<Complaint>();

    public virtual ICollection<Complaint> ComplaintResolvedByNavigations { get; set; } = new List<Complaint>();

    public virtual ICollection<CourtMaintenanceSchedule> CourtMaintenanceSchedules { get; set; } = new List<CourtMaintenanceSchedule>();

    public virtual ICollection<Facility> Facilities { get; set; } = new List<Facility>();

    public virtual ICollection<FacilityStaff> FacilityStaffCreatedByNavigations { get; set; } = new List<FacilityStaff>();

    public virtual ICollection<FacilityStaff> FacilityStaffUsers { get; set; } = new List<FacilityStaff>();

    public virtual ICollection<OwnerApplication> OwnerApplicationApplicants { get; set; } = new List<OwnerApplication>();

    public virtual ICollection<OwnerApplication> OwnerApplicationReviewedByNavigations { get; set; } = new List<OwnerApplication>();

    public virtual ICollection<Payment> PaymentConfirmedByNavigations { get; set; } = new List<Payment>();

    public virtual ICollection<Payment> PaymentCreatedByNavigations { get; set; } = new List<Payment>();

    public virtual ICollection<UserRole> UserRoleAssignedByNavigations { get; set; } = new List<UserRole>();

    public virtual ICollection<UserRole> UserRoleUsers { get; set; } = new List<UserRole>();
}
