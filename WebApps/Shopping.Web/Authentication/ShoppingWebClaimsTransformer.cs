using BuildingBlocks.Keycloak;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace Shopping.Web.Authentication;

/// <summary>Thin wrapper that delegates Keycloak role mapping to <see cref="KeycloakClaimsMapping"/>.</summary>
public sealed class ShoppingWebClaimsTransformer(
    IOptions<KeycloakRealmOptions> options,
    ILogger<ShoppingWebClaimsTransformer> logger) : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        KeycloakClaimsMapping.MapFromPrincipal(principal, options.Value.Resource, logger);
        return Task.FromResult(principal);
    }
}
