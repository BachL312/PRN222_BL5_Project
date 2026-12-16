using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportBooking.BLL;

namespace SportBooking.Controllers;

[Authorize]
public sealed class BookingsController(SportBooking.BLL.BookingService bookings, CatalogService catalog) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? status)
    {
        ViewBag.Status = status;
        return View(await bookings.HistoryAsync(Actor, status));
    }

    [HttpGet]
    public async Task<IActionResult> Details(long id)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(nameof(Cancel), await bookings.DetailsAsync(Actor, id));
    }

    [HttpPost]
    public async Task<IActionResult> Preview(BookingInput input, bool walkIn = false)
    {
        ViewBag.WalkIn = walkIn;
        if (!ModelState.IsValid)
        {
            return View("Create", input);
        }

        ViewBag.Quote = await bookings.QuoteAsync(input);
        return View(input);
    }

    [Authorize(Roles = "Customer"), HttpGet]
    public IActionResult Create(int courtId)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        ViewBag.WalkIn = false;
        return View(new BookingInput { CourtId = courtId });
    }

    [HttpPost]
    public async Task<IActionResult> Create(BookingInput input, bool walkIn = false)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.WalkIn = walkIn;
            return View(input);
        }

        var id = await bookings.CreateAsync(Actor, input, walkIn);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Deposit(PaymentInput input)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        await bookings.SubmitDepositAsync(Actor, input);
        return Done(nameof(Details), route: new { id = input.BookingId });
    }

    [HttpGet]
    public async Task<IActionResult> Cancel(long id)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(await bookings.DetailsAsync(Actor, id));
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(long id, string reason, bool asOperator)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await bookings.CancelAsync(Actor, id, reason, asOperator);
        return Done(nameof(Details), route: new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Reschedule(long id)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        var d = await bookings.DetailsAsync(Actor, id);
        ViewBag.Id = id;
        ViewBag.Operator = d.CanOperate;
        ViewBag.Courts = (await catalog.FacilityAsync(d.Booking.FacilityId))?.Courts;
        return View(new BookingInput { CourtId = d.Booking.CourtId, Start = VietnamTime.Local(d.Booking.StartDateTime), End = VietnamTime.Local(d.Booking.EndDateTime) });
    }

    [HttpPost]
    public async Task<IActionResult> Reschedule(long id, BookingInput input, bool asOperator)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        await bookings.RescheduleAsync(Actor, id, input, asOperator);
        return Done(nameof(Details), route: new { id });
    }
}
