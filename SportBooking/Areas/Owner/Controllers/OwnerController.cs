using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportBooking.Models;

namespace SportBooking.Areas.Owner.Controllers;

[Area("Owner")]
[Authorize(Roles = "Owner")]
public abstract class OwnerController(AppDbContext db) : Controller
{
    protected AppDbContext Db { get; } = db;

    protected int OwnerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    protected IQueryable<Facility> OwnedFacilities
    {
        get
        {
            var ownerId = OwnerId;
            return Db.Facilities.Where(facility => facility.OwnerId == ownerId);
        }
    }
}
