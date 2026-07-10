using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using FinSight.Core.Abstractions;
using FinSight.Core.Models;
using Fido2NetLib;
using Fido2NetLib.Objects;

namespace FinSight.Web.Endpoints;

/// <summary>
/// WebAuthn / FIDO2 passkey endpoints. These are plain HTTP endpoints (not the
/// Blazor circuit) so the auth cookie can be written on a successful assertion.
/// The in-progress ceremony options are kept in the session between begin/complete.
/// </summary>
public static class PasskeyEndpoints
{
    private const string AttestationSessionKey = "fido2.attestationOptions";
    private const string AssertionSessionKey = "fido2.assertionOptions";

    public static IEndpointRouteBuilder MapPasskeyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth/passkey").DisableAntiforgery();

        // --- Registration (requires an authenticated user) ---

        group.MapPost("/register/begin", async (HttpContext http, IFido2 fido2, IUserRepository users) =>
        {
            var userId = GetUserId(http);
            if (userId is null) return Results.Unauthorized();

            var user = await users.GetByIdAsync(userId.Value, http.RequestAborted);
            if (user is null) return Results.Unauthorized();

            // Reuse the stable per-user handle when the user already has passkeys.
            var userHandle = await users.GetPasskeyUserHandleAsync(userId.Value, http.RequestAborted)
                             ?? RandomNumberGenerator.GetBytes(32);

            var existing = await users.GetPasskeysByUserAsync(userId.Value, http.RequestAborted);
            var excludeCredentials = existing
                .Select(p => new PublicKeyCredentialDescriptor(p.CredentialId))
                .ToList();

            var fido2User = new Fido2User
            {
                Id = userHandle,
                Name = user.UserName,
                DisplayName = user.FullName
            };

            var options = fido2.RequestNewCredential(new RequestNewCredentialParams
            {
                User = fido2User,
                ExcludeCredentials = excludeCredentials,
                AuthenticatorSelection = new AuthenticatorSelection
                {
                    ResidentKey = ResidentKeyRequirement.Required,
                    UserVerification = UserVerificationRequirement.Preferred
                },
                AttestationPreference = AttestationConveyancePreference.None
            });

            http.Session.SetString(AttestationSessionKey, options.ToJson());
            return Results.Content(options.ToJson(), "application/json");
        }).RequireAuthorization();

        group.MapPost("/register/complete", async (HttpContext http, IFido2 fido2, IUserRepository users) =>
        {
            var userId = GetUserId(http);
            if (userId is null) return Results.Unauthorized();

            var optionsJson = http.Session.GetString(AttestationSessionKey);
            if (string.IsNullOrEmpty(optionsJson))
                return Results.BadRequest(new { error = "No registration in progress." });

            try
            {
                var body = await ReadBodyAsync(http);
                var attestation = JsonSerializer.Deserialize<AuthenticatorAttestationRawResponse>(body)
                    ?? throw new InvalidOperationException("Invalid attestation response.");

                var options = CredentialCreateOptions.FromJson(optionsJson);

                var result = await fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
                {
                    AttestationResponse = attestation,
                    OriginalOptions = options,
                    IsCredentialIdUniqueToUserCallback = async (args, ct) =>
                        await users.GetPasskeyByCredentialIdAsync(args.CredentialId, ct) is null
                }, http.RequestAborted);

                var name = http.Request.Query["name"].ToString();
                await users.AddPasskeyAsync(new PasskeyCredential
                {
                    UserId = userId.Value,
                    CredentialId = result.Id,
                    PublicKey = result.PublicKey,
                    UserHandle = options.User.Id,
                    SignCount = result.SignCount,
                    AaGuid = result.AaGuid,
                    Transports = result.Transports is { Length: > 0 }
                        ? string.Join(',', result.Transports)
                        : null,
                    DisplayName = string.IsNullOrWhiteSpace(name) ? "Passkey" : name.Trim()
                }, http.RequestAborted);

                http.Session.Remove(AttestationSessionKey);
                return Results.Json(new { ok = true });
            }
            catch (Exception ex)
            {
                http.Session.Remove(AttestationSessionKey);
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization();

        // --- Sign-in (anonymous, usernameless / discoverable credential) ---

        group.MapPost("/login/begin", (HttpContext http, IFido2 fido2) =>
        {
            var options = fido2.GetAssertionOptions(new GetAssertionOptionsParams
            {
                AllowedCredentials = Array.Empty<PublicKeyCredentialDescriptor>(),
                UserVerification = UserVerificationRequirement.Preferred
            });

            http.Session.SetString(AssertionSessionKey, options.ToJson());
            return Results.Content(options.ToJson(), "application/json");
        }).AllowAnonymous();

        group.MapPost("/login/complete", async (HttpContext http, IFido2 fido2, IUserRepository users) =>
        {
            var optionsJson = http.Session.GetString(AssertionSessionKey);
            if (string.IsNullOrEmpty(optionsJson))
                return Results.BadRequest(new { error = "No sign-in in progress." });

            try
            {
                var body = await ReadBodyAsync(http);
                var assertion = JsonSerializer.Deserialize<AuthenticatorAssertionRawResponse>(body)
                    ?? throw new InvalidOperationException("Invalid assertion response.");

                var stored = await users.GetPasskeyByCredentialIdAsync(assertion.RawId, http.RequestAborted);
                if (stored is null)
                    return Results.BadRequest(new { error = "Unrecognized passkey." });

                var options = AssertionOptions.FromJson(optionsJson);

                var result = await fido2.MakeAssertionAsync(new MakeAssertionParams
                {
                    AssertionResponse = assertion,
                    OriginalOptions = options,
                    StoredPublicKey = stored.PublicKey,
                    StoredSignatureCounter = (uint)stored.SignCount,
                    IsUserHandleOwnerOfCredentialIdCallback = (args, ct) =>
                        Task.FromResult(
                            CryptographicOperations.FixedTimeEquals(args.CredentialId, stored.CredentialId) &&
                            CryptographicOperations.FixedTimeEquals(args.UserHandle, stored.UserHandle))
                }, http.RequestAborted);

                await users.UpdatePasskeySignCountAsync(stored.CredentialId, result.SignCount, http.RequestAborted);

                var user = await users.GetByIdAsync(stored.UserId, http.RequestAborted);
                if (user is null)
                    return Results.BadRequest(new { error = "User not found." });

                await CookieSignIn.SignInAsync(http, user);

                http.Session.Remove(AssertionSessionKey);

                var returnUrl = http.Request.Query["returnUrl"].ToString();
                return Results.Json(new { ok = true, redirect = string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl });
            }
            catch (Exception ex)
            {
                http.Session.Remove(AssertionSessionKey);
                return Results.BadRequest(new { error = ex.Message });
            }
        }).AllowAnonymous();

        return app;
    }

    private static int? GetUserId(HttpContext http)
    {
        var idClaim = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(idClaim, out var id) ? id : null;
    }

    private static async Task<string> ReadBodyAsync(HttpContext http)
    {
        using var reader = new StreamReader(http.Request.Body);
        return await reader.ReadToEndAsync(http.RequestAborted);
    }
}
