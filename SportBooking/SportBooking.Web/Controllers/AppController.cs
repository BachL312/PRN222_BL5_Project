using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace SportBooking.Controllers;

public abstract class AppController : Controller
{
    protected int Actor => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : throw new InvalidOperationException("Thiếu mã người dùng hợp lệ.");

    protected IActionResult Done(string action, string message = "Đã lưu thay đổi.", object? route = null)
    {
        TempData["Success"] = message;
        return RedirectToAction(action, route);
    }
}
