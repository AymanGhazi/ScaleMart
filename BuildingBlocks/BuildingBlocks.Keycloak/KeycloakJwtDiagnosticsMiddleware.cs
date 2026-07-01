using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Keycloak;

/// <summary>
/// Stable keys used by <see cref="KeycloakJwtDiagnosticsMiddleware"/> and the JWT bearer pipeline
/// to exchange diagnostic information through <see cref="HttpContext.Items"/>.
/// </summary>
internal static class KeycloakDiagnosticsKeys
{
    /// <summary>Set by JwtBearer <c>OnAuthenticationFailed</c> with a short reason for the failure.</summary>
    public const string JwtFailure = "jwt.failure";
}

/// <summary>
/// Opt-in middleware that logs the inbound <c>Authorization</c> header and post-auth user state
/// for backend APIs using <see cref="KeycloakServiceCollectionExtensions.AddKeycloakBearerAuthentication"/>.
///
/// Enable via configuration: <c>Keycloak:Api:LogJwtDiagnostics = true</c>.
///
/// The middleware NEVER logs the raw token; only the JWT length, last 4 chars, and unverified
/// payload claims (<c>sub</c>, <c>aud</c>, <c>iss</c>, <c>azp</c>, <c>exp</c>, realm + resource roles).
/// Use only in non-production environments.
/// </summary>
public sealed class KeycloakJwtDiagnosticsMiddleware(
    RequestDelegate next,
    ILogger<KeycloakJwtDiagnosticsMiddleware> logger)
{
    private static readonly JwtSecurityTokenHandler TokenHandler = new() { MapInboundClaims = false };

    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
        var method  = context.Request.Method;
        var path    = context.Request.Path.Value ?? "";

        var authHeader = context.Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authHeader))
        {
            logger.LogInformation(
                "[trace {Trace}] {Method} {Path} INCOMING: no Authorization header.",
                traceId, method, path);
        }
        else
        {
            var parts  = authHeader.Split(' ', 2);
            var scheme = parts.Length > 0 ? parts[0] : "";
            var token  = parts.Length > 1 ? parts[1] : "";
            var last4  = token.Length >= 4 ? token[^4..] : token;

            logger.LogInformation(
                "[trace {Trace}] {Method} {Path} INCOMING: Authorization scheme={Scheme} len={Len} last4=…{Last4}.",
                traceId, method, path, scheme, token.Length, last4);

            if (string.Equals(scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(token))
            {
                TryLogUnverifiedClaims(traceId, method, path, token);
            }
        }

        await next(context).ConfigureAwait(false);

        var user = context.User;
        var authed = user?.Identity?.IsAuthenticated == true;
        var sub = user?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                  ?? user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var roles = user is null
            ? Array.Empty<string>()
            : user.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.Ordinal).ToArray();

        var failure = context.Items.TryGetValue(KeycloakDiagnosticsKeys.JwtFailure, out var f)
            ? f as string : null;

        if (failure is not null)
        {
            logger.LogWarning(
                "[trace {Trace}] {Method} {Path} RESULT: status={Status} authenticated={Authed} sub={Sub} roles=[{Roles}] jwtFailure={Failure}.",
                traceId, method, path, context.Response.StatusCode, authed, sub, string.Join(",", roles), failure);
        }
        else
        {
            logger.LogInformation(
                "[trace {Trace}] {Method} {Path} RESULT: status={Status} authenticated={Authed} sub={Sub} roles=[{Roles}].",
                traceId, method, path, context.Response.StatusCode, authed, sub, string.Join(",", roles));
        }
    }

    private void TryLogUnverifiedClaims(string traceId, string method, string path, string token)
    {
        try
        {
            if (!TokenHandler.CanReadToken(token))
            {
                logger.LogWarning(
                    "[trace {Trace}] {Method} {Path} Authorization token is not a parseable JWT.",
                    traceId, method, path);
                return;
            }

            var jwt = TokenHandler.ReadJwtToken(token);
            string sub = jwt.Subject ?? jwt.Claims.FirstOrDefault(c => c.Type == "sub")?.Value ?? "";
            string iss = jwt.Issuer ?? "";
            string aud = string.Join(",", jwt.Audiences);
            string azp = jwt.Claims.FirstOrDefault(c => c.Type == "azp")?.Value ?? "";
            string exp = jwt.ValidTo == DateTime.MinValue ? "" : jwt.ValidTo.ToString("u");

            var realmRoles = jwt.Claims
                .Where(c => c.Type == "realm_access")
                .Select(c => c.Value)
                .ToArray();
            var resourceRoles = jwt.Claims
                .Where(c => c.Type == "resource_access")
                .Select(c => c.Value)
                .ToArray();

            logger.LogInformation(
                "[trace {Trace}] {Method} {Path} JWT(unverified) sub={Sub} iss={Iss} aud=[{Aud}] azp={Azp} exp={Exp} realm_access={Realm} resource_access={Resource}.",
                traceId, method, path,
                sub, iss, aud, azp, exp,
                realmRoles.Length == 0 ? "(none)" : string.Join(" | ", realmRoles),
                resourceRoles.Length == 0 ? "(none)" : string.Join(" | ", resourceRoles));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "[trace {Trace}] {Method} {Path} failed to parse JWT for diagnostics: {Error}.",
                traceId, method, path, ex.Message);
        }
    }
}

public static class KeycloakJwtDiagnosticsExtensions
{
    /// <summary>
    /// Registers <see cref="KeycloakJwtDiagnosticsMiddleware"/> when
    /// <c>Keycloak:Api:LogJwtDiagnostics = true</c>. Otherwise this is a zero-cost no-op.
    /// Place after <c>UseAuthentication()</c>/<c>UseAuthorization()</c> so the post-pipeline log
    /// reflects the authenticated user.
    /// </summary>
    public static IApplicationBuilder UseKeycloakJwtDiagnostics(this IApplicationBuilder app)
    {
        var options = app.ApplicationServices
            .GetService<IOptions<KeycloakApiBearerOptions>>()?.Value;

        if (options is null || !options.LogJwtDiagnostics)
            return app;

        return app.UseMiddleware<KeycloakJwtDiagnosticsMiddleware>();
    }
}
