using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Shopping.Web.Authentication;

/// <summary>
/// View of the current user that works in BOTH HTTP-request scope (where
/// <see cref="IHttpContextAccessor.HttpContext"/> is non-null) AND inside a
/// Blazor Server circuit (where it is null).
///
/// During a circuit, the principal is sourced from
/// <see cref="AuthenticationStateProvider"/>, which is the canonical Blazor API.
/// </summary>
public sealed class CurrentUser(
    AuthenticationStateProvider authStateProvider,
    IHttpContextAccessor httpContextAccessor)
{
    private ClaimsPrincipal? _cached;

    private ClaimsPrincipal User
    {
        get
        {
            if (_cached is not null)
                return _cached;

            var fromHttp = httpContextAccessor.HttpContext?.User;
            if (fromHttp?.Identity?.IsAuthenticated == true)
                return _cached = fromHttp;

            // Blazor circuit: ServerAuthenticationStateProvider returns an already-completed task,
            // so blocking is safe here. We cache the result so repeated property reads are cheap.
            var state = authStateProvider.GetAuthenticationStateAsync().GetAwaiter().GetResult();
            return _cached = state.User;
        }
    }

    public bool IsAuthenticated => User.Identity?.IsAuthenticated == true;

    /// <summary>Keycloak subject (<c>sub</c>) claim.</summary>
    public string UserId => User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                             ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
                             ?? string.Empty;

    /// <summary>Preferred username (aligned with OIDC NameClaimType).</summary>
    public string UserName =>
        User.FindFirstValue("preferred_username")
        ?? User.Identity?.Name
        ?? User.FindFirstValue(JwtRegisteredClaimNames.UniqueName)
        ?? User.FindFirstValue(ClaimTypes.Name)
        ?? string.Empty;

    public string Email => User.FindFirstValue(JwtRegisteredClaimNames.Email)
                           ?? User.FindFirstValue(ClaimTypes.Email)
                           ?? string.Empty;

    public IReadOnlyList<string> Roles =>
        User.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.Ordinal).ToList();

    public bool IsInRole(string role) => User.IsInRole(role);

    public Guid UserGuidOrEmpty => Guid.TryParse(UserId, out var id) ? id : Guid.Empty;
}
