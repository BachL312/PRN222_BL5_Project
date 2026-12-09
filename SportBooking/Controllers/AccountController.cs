using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportBooking.Models;
using SportBooking.Security;
using SportBooking.ViewModels;

namespace SportBooking.Controllers;

public sealed class AccountController(AppDbContext db, IPasswordHasher<User> passwordHasher) : Controller
{
    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectAfterLogin(returnUrl, User.IsInRole("Owner"));
        }

        return View(new LoginViewModel { ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var email = input.Email.Trim();
        var user = await db.Users.SingleOrDefaultAsync(account =>
            account.Email == email && account.Status == "Active", cancellationToken);

        if (user is null || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, input.Password)
            == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không hợp lệ.");
            return View(input);
        }

        var roles = await db.UserRoles
            .Where(assignment => assignment.UserId == user.UserId)
            .Select(assignment => assignment.Role.RoleName)
            .ToListAsync(cancellationToken);
        await HttpContext.SignInAsync(ApplicationCookieEvents.CreatePrincipal(user.UserId, user.FullName, roles));

        return RedirectAfterLogin(input.ReturnUrl, roles.Contains("Owner"));
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private IActionResult RedirectAfterLogin(string? returnUrl, bool isOwner)
    {
        if (Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return isOwner
            ? RedirectToAction("Index", "Facilities", new { area = "Owner" })
            : RedirectToAction("Index", "Home");
    }
}
