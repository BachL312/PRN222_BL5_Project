using System;
using System.Collections.Generic;

namespace SportBooking.Models;

public partial class SportCategory
{
    public int CategoryId { get; set; }

    public string CategoryName { get; set; } = null!;

    public string? Description { get; set; }

    public string? ImageUrl { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<Court> Courts { get; set; } = new List<Court>();
}
