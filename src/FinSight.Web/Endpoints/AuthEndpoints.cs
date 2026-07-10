using FinSight.Core.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace FinSight.Web.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // Sign-in must happen on a non-interactive endpoint so the auth cookie
        // can be written to the HTTP response (not possible over the SignalR circuit).
        app.MapPost("/auth/login", async (HttpContext http, IUserRepository users) =>
        {
            var form = await http.Request.ReadFormAsync(http.RequestAborted);
            var userName = form["userName"].ToString();
            var password = form["password"].ToString();
            var returnUrl = form["returnUrl"].ToString();

            var user = await users.ValidateCredentialsAsync(userName, password, http.RequestAborted);
            if (user is null)
            {
                return Results.Redirect($"/login?error=1&returnUrl={Uri.EscapeDataString(string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl)}");
            }

            await CookieSignIn.SignInAsync(http, user);

            return Results.Redirect(string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl);
        }).DisableAntiforgery();

        app.MapPost("/auth/logout", (Delegate)LogoutAsync).DisableAntiforgery();

        // The idle-timeout component triggers a full-page navigation (GET) to log out,
        // so accept GET as well to avoid a 404 on automatic sign-out.
        app.MapGet("/auth/logout", (Delegate)LogoutAsync);

        // Lightweight authenticated endpoint used by the idle-timeout component
        // to refresh the sliding auth cookie when the user chooses to stay signed in.
        app.MapGet("/auth/ping", (HttpContext http) =>
            http.User.Identity?.IsAuthenticated == true ? Results.Ok() : Results.Unauthorized());

        return app;
    }

    private static async Task<IResult> LogoutAsync(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect("/login");
    }
}
