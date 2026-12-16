using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportBooking.BLL;
using SportBooking.Security;
using SportBooking.ViewModels;

namespace SportBooking.Controllers;

public sealed class AccountController(AccountService accounts) : AppController
{
    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        return View(new LoginViewModel { ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel input)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        try
        {
            var a = await accounts.LoginAsync(input.Email, input.Password);
            await HttpContext.SignInAsync(ApplicationCookieEvents.CreatePrincipal(a.UserId, a.FullName, a.Roles));
            if (Url.IsLocalUrl(input.ReturnUrl))
            {
                return LocalRedirect(input.ReturnUrl);
            }

            if (a.Roles.Contains("Admin"))
            {
                return RedirectToAction("Index", "Admin");
            }

            if (a.Roles.Contains("Owner"))
            {
                return RedirectToAction(nameof(Owner.FacilitiesController.Index), "Facilities", new { area = "Owner" });
            }

            var controller = a.Roles.Contains("Staff") ? "Operations" : "Home";
            return RedirectToAction("Index", controller);
        }
        catch (BusinessException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View(input);
        }
    }

    [HttpGet]
    public IActionResult Register()
    {
        return View(new RegisterInput());
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterInput input)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        try
        {
            await accounts.RegisterAsync(input);
            TempData["Success"] = "Đăng ký thành công. Hãy đăng nhập.";
            return RedirectToAction(nameof(Login));
        }
        catch (BusinessException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View(input);
        }
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var u = await accounts.FindAsync(Actor);
        if (u is null)
        {
            return NotFound();
        }

        return View(new ProfileInput { FullName = u.FullName, PhoneNumber = u.PhoneNumber });
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Profile(ProfileInput input)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        await accounts.UpdateProfileAsync(Actor, input);
        return Done(nameof(Profile));
    }

    [Authorize]
    [HttpGet]
    public IActionResult Password()
    {
        return View(new PasswordInput());
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Password(PasswordInput input)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        try
        {
            await accounts.ChangePasswordAsync(Actor, input);
            await HttpContext.SignOutAsync();
            TempData["Success"] = "Đã đổi mật khẩu. Hãy đăng nhập lại.";
            return RedirectToAction(nameof(Login));
        }
        catch (BusinessException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View(input);
        }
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
        Response.StatusCode = 403;
        return View();
    }
}
