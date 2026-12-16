using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportBooking.BLL;

namespace SportBooking.Controllers;

[Authorize(Roles = "Owner,Staff")]
public sealed class OperationsController(SportBooking.BLL.BookingService bookings) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? facilityId, DateOnly? date, string? query, string? status, bool calendar = false)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        ViewBag.Calendar = calendar;
        return View(await bookings.OperationsAsync(Actor, facilityId, date, query, status, calendar));
    }

    [HttpGet]
    public IActionResult Create(int courtId)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        ViewBag.WalkIn = true;
        return View("~/Views/Bookings/Create.cshtml", new BookingInput { CourtId = courtId });
    }

    private IActionResult Back(long id)
    {
        return RedirectToAction("Details", "Bookings", new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Verify(long id, long paymentId, bool accept)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await bookings.VerifyDepositAsync(Actor, id, paymentId, accept);
        return Back(id);
    }

    [HttpPost]
    public async Task<IActionResult> Operate(long id, string operation)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await bookings.OperateAsync(Actor, id, operation);
        return Back(id);
    }

    [HttpPost]
    public async Task<IActionResult> Extend(long id, DateTime end)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        await bookings.ExtendAsync(Actor, id, end);
        return Back(id);
    }

    [HttpPost]
    public async Task<IActionResult> Service(long id, int serviceId, int quantity, long? lineId)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        await bookings.SetServiceAsync(Actor, id, serviceId, quantity, lineId);
        return Back(id);
    }

    [HttpPost]
    public async Task<IActionResult> Collect(PaymentInput input)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        await bookings.CollectAsync(Actor, input);
        return Back(input.BookingId);
    }

    [HttpPost]
    public async Task<IActionResult> Refund(PaymentInput input)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        await bookings.RefundAsync(Actor, input);
        return Back(input.BookingId);
    }
}
