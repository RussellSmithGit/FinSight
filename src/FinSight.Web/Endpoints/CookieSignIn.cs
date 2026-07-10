using System.Security.Claims;
using FinSight.Core.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace FinSight.Web.Endpoints;

/// <summary>
/// Shared helper that writes the FinSight auth cookie for a validated user.
/// Used by both password sign-in and passkey sign-in so the resulting claims
/// principal is identical regardless of the credential type.
/// </summary>
internal static class CookieSignIn
{
    public static Task SignInAsync(HttpContext http, AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new("FullName", user.FullName),
            new(ClaimTypes.Email, user.Email),
        };
        foreach (var level in user.SecurityLevels)
        {
            claims.Add(new Claim(ClaimTypes.Role, level.Name));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });
    }
}
