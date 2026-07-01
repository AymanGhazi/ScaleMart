using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Keycloak;

/// <summary>
/// Flattens Keycloak <c>realm_access</c> and <c>resource_access</c> JSON into
/// <see cref="ClaimTypes.Role"/> claims so ASP.NET Core authorization policies work.
///
/// <para>
/// <c>resource_access</c> often lists multiple clients (e.g. <c>spa-client</c>, <c>sso-client</c>, <c>account</c>).
/// Roles may live under the interactive client id rather than the API&apos;s configured <see cref="KeycloakRealmOptions.Resource"/>;
/// we therefore merge client roles from <b>every</b> entry under <c>resource_access</c>, while still prioritizing
/// the preferred client id when present.
/// </para>
/// </summary>
public static class KeycloakClaimsMapping
{
    public static void MapFromAccessTokenJwt(
        string? accessTokenJwt,
        ClaimsIdentity identity,
        string clientId,
        ILogger? logger = null)
    {
        if (string.IsNullOrEmpty(accessTokenJwt))
        {
            logger?.LogDebug("KeycloakClaimsMapping: no access_token, skipping role mapping.");
            return;
        }

        JwtSecurityToken jwt;
        try
        {
            jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessTokenJwt);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "KeycloakClaimsMapping: failed to parse access_token as JWT.");
            return;
        }

        var mapped = 0;
        foreach (var claim in jwt.Claims.Where(c => c.Type is "realm_access" or "resource_access"))
        {
            if (claim.Type == "realm_access")
                mapped += AddRealmAccessRoles(identity, claim.Value, logger);
            else
                mapped += AddResourceAccessRoles(identity, claim.Value, clientId, logger);
        }

        logger?.LogDebug("KeycloakClaimsMapping: added {Count} role claim(s) from access token.", mapped);
        LogIfNoRolesAfterMapping(mapped, identity, hasRealmClaim: jwt.Claims.Any(c => c.Type == "realm_access"),
            hasResourceClaim: jwt.Claims.Any(c => c.Type == "resource_access"), logger);
    }

    public static void MapFromPrincipal(ClaimsPrincipal? principal, string clientId, ILogger? logger = null)
    {
        if (principal?.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
            return;

        var mapped = 0;
        var hasRealmClaim = false;
        var hasResourceClaim = false;

        var realmAccess = principal.FindFirst("realm_access")?.Value;
        if (!string.IsNullOrEmpty(realmAccess))
        {
            hasRealmClaim = true;
            mapped += AddRealmAccessRoles(identity, realmAccess, logger);
        }

        var resourceAccess = principal.FindFirst("resource_access")?.Value;
        if (!string.IsNullOrEmpty(resourceAccess))
        {
            hasResourceClaim = true;
            mapped += AddResourceAccessRoles(identity, resourceAccess, clientId, logger);
        }

        if (mapped > 0)
            logger?.LogDebug("KeycloakClaimsMapping: principal received {Count} role claim(s) for {User}.",
                mapped, identity.Name ?? "(unknown)");

        LogIfNoRolesAfterMapping(mapped, identity, hasRealmClaim, hasResourceClaim, logger);
    }

    private static void LogIfNoRolesAfterMapping(
        int mappedDuringMapping,
        ClaimsIdentity identity,
        bool hasRealmClaim,
        bool hasResourceClaim,
        ILogger? logger)
    {
        if (identity.FindAll(ClaimTypes.Role).Any())
            return;

        if (mappedDuringMapping > 0)
            return;

        if (!hasRealmClaim && !hasResourceClaim)
        {
            logger?.LogWarning(
                "KeycloakClaimsMapping: JWT has no realm_access or resource_access claims. " +
                "Enable Keycloak client scope / mapper so access tokens include realm roles (openid + roles scope).");
            return;
        }

        logger?.LogWarning(
            "KeycloakClaimsMapping: realm_access/resource_access present but zero roles mapped into {RoleClaimType}. " +
            "Check JSON shape (realm_access.roles[], resource_access.*.roles[]) and role names ({Customer}/{Admin}).",
            ClaimTypes.Role, Roles.Customer, Roles.Admin);
    }

    /// <summary>realm_access JSON: <c>{"roles":["Customer","Admin",...]}</c></summary>
    private static int AddRealmAccessRoles(ClaimsIdentity identity, string json, ILogger? logger)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("roles", out var roles)
                || roles.ValueKind != JsonValueKind.Array)
                return 0;

            var added = 0;
            foreach (var role in roles.EnumerateArray())
                if (TryAddRole(identity, role.GetString())) added++;
            return added;
        }
        catch (JsonException ex)
        {
            logger?.LogWarning(ex, "KeycloakClaimsMapping: malformed realm_access JSON.");
            return 0;
        }
    }

    /// <summary>
    /// resource_access JSON: <c>{"spa-client":{"roles":[...]},"account":{"roles":[...]},...}</c>
    /// Merges roles from every client entry so tokens from <c>spa-client</c> still populate policies when API config uses <c>sso-client</c>.
    /// </summary>
    private static int AddResourceAccessRoles(
        ClaimsIdentity identity,
        string json,
        string? preferredClientId,
        ILogger? logger)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return 0;

            var added = 0;

            void MergeRoles(JsonElement clientNode)
            {
                if (clientNode.ValueKind != JsonValueKind.Object) return;
                if (!clientNode.TryGetProperty("roles", out var roles)
                    || roles.ValueKind != JsonValueKind.Array)
                    return;
                foreach (var role in roles.EnumerateArray())
                    if (TryAddRole(identity, role.GetString())) added++;
            }

            if (!string.IsNullOrEmpty(preferredClientId)
                && root.TryGetProperty(preferredClientId, out var preferred))
                MergeRoles(preferred);

            foreach (var prop in root.EnumerateObject())
            {
                if (!string.IsNullOrEmpty(preferredClientId)
                    && string.Equals(prop.Name, preferredClientId, StringComparison.Ordinal))
                    continue;
                MergeRoles(prop.Value);
            }

            return added;
        }
        catch (JsonException ex)
        {
            logger?.LogWarning(ex, "KeycloakClaimsMapping: malformed resource_access JSON.");
            return 0;
        }
    }

    private static bool TryAddRole(ClaimsIdentity identity, string? role)
    {
        if (string.IsNullOrEmpty(role)) return false;
        if (identity.HasClaim(ClaimTypes.Role, role)) return false;
        identity.AddClaim(new Claim(ClaimTypes.Role, role));
        return true;
    }
}
