using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class OwnerApplication
{
    public int ApplicationId { get; set; }

    public int ApplicantId { get; set; }

    public string FacilityName { get; set; } = null!;

    public string Address { get; set; } = null!;

    public string Province { get; set; } = null!;

    public string Ward { get; set; } = null!;

    public string ContactPhone { get; set; } = null!;

    public string ContactEmail { get; set; } = null!;

    public string? Description { get; set; }

    public string? VerificationDocumentUrl { get; set; }

    public string Status { get; set; } = null!;

    public DateTime SubmittedAt { get; set; }

    public int? ReviewedBy { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public string? RejectionReason { get; set; }

    public virtual User Applicant { get; set; } = null!;

    public virtual ICollection<Facility> Facilities { get; set; } = new List<Facility>();

    public virtual User? ReviewedByNavigation { get; set; }
}
