using Microsoft.AspNetCore.Mvc;
using SportBooking.BLL;

namespace SportBooking.Controllers;

public sealed class CourtsController(CatalogService catalog) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] SearchInput filter)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(await catalog.SearchAsync(filter));
    }

    [HttpGet]
    public async Task<IActionResult> Facility(int id)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        var model = await catalog.FacilityAsync(id);
        return model == null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, DateOnly? date)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        var court = await catalog.CourtAsync(id);
        if (court == null)
        {
            return NotFound();
        }

        var day = date ?? DateOnly.FromDateTime(VietnamTime.Now);
        ViewBag.Date = day;
        ViewBag.Schedule = await catalog.ScheduleAsync(id, day);
        ViewBag.Maintenance = await catalog.MaintenanceAsync(id, day);
        return View(court);
    }
}
