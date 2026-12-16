using Microsoft.AspNetCore.Mvc;
using SportBooking.Areas.Owner.ViewModels;
using SportBooking.BLL;

namespace SportBooking.Areas.Owner.Controllers;

public sealed class FacilitiesController(OwnerFacilityService facilities) : OwnerController
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await facilities.ListAsync(Actor));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int facilityId)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(await facilities.DetailsAsync(Actor, facilityId));
    }

    [HttpPost]
    public async Task<IActionResult> UpdateProfile(int facilityId, [Bind(Prefix = "Profile")] FacilityProfileViewModel profile)
    {
        if (!ModelState.IsValid)
        {
            return View("Details", (await facilities.DetailsAsync(Actor, facilityId)) with { Profile = profile });
        }

        await facilities.UpdateAsync(Actor, facilityId, profile);
        return Done("Details", route: new { facilityId });
    }

    [HttpPost]
    public async Task<IActionResult> OpenSales(int facilityId)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await facilities.SalesAsync(Actor, facilityId, true);
        return Done("Details", route: new { facilityId });
    }

    [HttpPost]
    public async Task<IActionResult> CloseSales(int facilityId)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await facilities.SalesAsync(Actor, facilityId, false);
        return Done("Details", route: new { facilityId });
    }
}
