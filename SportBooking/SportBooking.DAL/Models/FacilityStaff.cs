using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class FacilityStaff
{
    public int FacilityStaffId { get; set; }

    public int FacilityId { get; set; }

    public int UserId { get; set; }

    public string EmployeeCode { get; set; } = null!;

    public string? Position { get; set; }

    public string Status { get; set; } = null!;

    public DateTime JoinedAt { get; set; }

    public DateTime? EndedAt { get; set; }

    public int CreatedBy { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual Facility Facility { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}
