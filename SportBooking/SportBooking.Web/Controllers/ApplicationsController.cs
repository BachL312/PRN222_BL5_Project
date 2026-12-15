using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportBooking.BLL;
namespace SportBooking.Controllers;
[Authorize(Roles = "Customer,Owner")]
public sealed class ApplicationsController(PlatformService platform) : AppController
{
    [HttpGet] public async Task<IActionResult> Index() => View(await platform.ApplicationsAsync(Actor));
    [HttpGet] public async Task<IActionResult> Details(int id) => View(await platform.ApplicationAsync(Actor, id));
    [HttpGet] public async Task<IActionResult> Create(int? id)
    {
        ViewBag.Id = id;
        if (!id.HasValue) return View(new ApplicationInput());
        var a = await platform.ApplicationAsync(Actor, id.Value);
        return View(new ApplicationInput { FacilityName = a.FacilityName, Address = a.Address, Province = a.Province, Ward = a.Ward,
            ContactPhone = a.ContactPhone, ContactEmail = a.ContactEmail, Description = a.Description, VerificationDocumentUrl = a.VerificationDocumentUrl });
    }
    [HttpPost] public async Task<IActionResult> Create(ApplicationInput input, int? id)
    {
        if (!ModelState.IsValid) { ViewBag.Id = id; return View(input); }
        var result = await platform.SubmitApplicationAsync(Actor, input, id); return RedirectToAction(nameof(Details), new { id = result });
    }
}
