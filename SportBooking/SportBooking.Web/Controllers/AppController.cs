using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
namespace SportBooking.Controllers;
public abstract class AppController : Controller
{
    protected int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    protected IActionResult Done(string action, string message = "Đã lưu thay đổi.", object? route = null)
    { TempData["Success"] = message; return RedirectToAction(action, route); }
}
