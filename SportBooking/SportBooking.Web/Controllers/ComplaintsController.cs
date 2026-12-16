using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportBooking.BLL;

namespace SportBooking.Controllers;

[Authorize(Roles = "Customer")]
public sealed class ComplaintsController(PlatformService platform) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await platform.ComplaintsAsync(Actor));
    }

    [HttpGet]
    public IActionResult Create(int facilityId, long? bookingId)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(new ComplaintInput { FacilityId = facilityId, BookingId = bookingId });
    }

    [HttpPost]
    public async Task<IActionResult> Create(ComplaintInput input)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        await platform.CreateComplaintAsync(Actor, input);
        return Done(nameof(Index), "Đã gửi khiếu nại.");
    }
}
