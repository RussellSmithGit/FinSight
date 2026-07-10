using System.Security.Claims;
using FinSight.Core.Abstractions;
using Microsoft.AspNetCore.Components.Authorization;

namespace FinSight.Web.Services;

/// <summary>
/// Resolves which logical pages the current user may view, based on the page
/// permissions of the security levels assigned to them. Cached for the lifetime
/// of the circuit (scoped). Administrators may view every page.
/// </summary>
public sealed class PageAccessService
{
    private readonly ISecurityRepository _security;
    private readonly AuthenticationStateProvider _authProvider;

    private HashSet<string>? _allowed;
    private bool _isAdmin;
    private bool _loaded;

    public PageAccessService(ISecurityRepository security, AuthenticationStateProvider authProvider)
    {
        _security = security;
        _authProvider = authProvider;
    }

    public async ValueTask<bool> CanViewAsync(string pageKey)
    {
        await EnsureLoadedAsync();
        return _isAdmin || _allowed!.Contains(pageKey);
    }

    /// <summary>Forces the cached permission set to be reloaded on the next check.</summary>
    public void Invalidate() => _loaded = false;

    private async ValueTask EnsureLoadedAsync()
    {
        if (_loaded)
        {
            return;
        }

        _allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _isAdmin = false;

        var state = await _authProvider.GetAuthenticationStateAsync();
        var user = state.User;

        if (user.Identity?.IsAuthenticated == true)
        {
            _isAdmin = user.IsInRole("Administrator");
            var idClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(idClaim, out var userId))
            {
                foreach (var key in await _security.GetAllowedPageKeysAsync(userId))
                {
                    _allowed.Add(key);
                }
            }
        }

        _loaded = true;
    }
}
