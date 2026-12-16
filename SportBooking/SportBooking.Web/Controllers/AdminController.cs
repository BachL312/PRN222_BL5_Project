using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportBooking.BLL;

namespace SportBooking.Controllers;

[Authorize(Roles = "Admin")]
public sealed class AdminController(PlatformService platform, SettingsService settings) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await platform.DashboardAsync(Actor));
    }

    [HttpGet]
    public async Task<IActionResult> Users(string? query, string? status)
    {
        return View(await platform.UsersAsync(Actor, query, status));
    }

    [HttpGet]
    public async Task<IActionResult> UserDetails(int id)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(await platform.UserAsync(Actor, id));
    }

    [HttpPost]
    public async Task<IActionResult> UserStatus(int id, bool active)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await platform.SetUserStatusAsync(Actor, id, active);
        return Done(nameof(UserDetails), route: new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Applications(string? status)
    {
        return View(await platform.ReviewQueueAsync(Actor, status));
    }

    [HttpGet]
    public async Task<IActionResult> Application(int id)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(await platform.ApplicationAsync(Actor, id, true));
    }

    [HttpPost]
    public async Task<IActionResult> Review(int id, bool approve, string? reason)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await platform.ReviewAsync(Actor, id, approve, reason);
        return Done(nameof(Application), route: new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Facilities(string? query)
    {
        return View(await platform.FacilitiesAsync(Actor, query));
    }

    [HttpGet]
    public async Task<IActionResult> Facility(int id)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(await platform.FacilityAsync(Actor, id));
    }

    [HttpPost]
    public async Task<IActionResult> Suspend(int id, bool suspend, string? reason)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await platform.SuspendAsync(Actor, id, suspend, reason);
        return Done(nameof(Facility), route: new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Categories()
    {
        return View(await platform.CategoriesAsync(Actor));
    }

    [HttpPost]
    public async Task<IActionResult> Category(CategoryInput input)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        await platform.SaveCategoryAsync(Actor, input);
        return Done(nameof(Categories));
    }

    [HttpGet]
    public async Task<IActionResult> Complaints(string? status)
    {
        return View(await platform.ComplaintQueueAsync(Actor, status));
    }

    [HttpGet]
    public async Task<IActionResult> Complaint(long id)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(await platform.ComplaintAsync(Actor, id));
    }

    [HttpPost]
    public async Task<IActionResult> Resolve(long id, string response)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await platform.ResolveAsync(Actor, id, response);
        return Done(nameof(Complaint), route: new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Audit(string? actionFilter, int? facilityId)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        return View(await platform.AuditAsync(Actor, actionFilter, facilityId));
    }

    [HttpGet]
    public async Task<IActionResult> Settings()
    {
        return View(await settings.GetAsync(Actor));
    }

    [HttpPost]
    public async Task<IActionResult> Settings(WebsiteSettingsInput input)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        await settings.SaveAsync(Actor, input);
        return Done(nameof(Settings));
    }
}
