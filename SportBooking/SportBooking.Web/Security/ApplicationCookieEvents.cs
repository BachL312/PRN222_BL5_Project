using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using SportBooking.BLL;

namespace SportBooking.Security;

public sealed class ApplicationCookieEvents(AccountService accounts) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (principal is null ||
            !int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            await RejectAsync(context);
            return;
        }

        var account = await accounts.FindAsync(userId);

        if (account is null)
        {
            await RejectAsync(context);
            return;
        }

        var previousRoles = principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value);
        if (principal.Identity?.Name != account.FullName ||
            !account.Roles.ToHashSet(StringComparer.Ordinal).SetEquals(previousRoles))
        {
            context.ReplacePrincipal(CreatePrincipal(userId, account.FullName, account.Roles));
            context.ShouldRenew = true;
        }
    }

    public static ClaimsPrincipal CreatePrincipal(int userId, string fullName, IEnumerable<string> roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, fullName)
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(context.Scheme.Name);
    }
}
