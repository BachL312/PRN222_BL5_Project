using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class CourtImage
{
    public int ImageId { get; set; }

    public int CourtId { get; set; }

    public string ImageUrl { get; set; } = null!;

    public bool IsPrimary { get; set; }

    public int DisplayOrder { get; set; }

    public DateTime UploadedAt { get; set; }

    public virtual Court Court { get; set; } = null!;
}
