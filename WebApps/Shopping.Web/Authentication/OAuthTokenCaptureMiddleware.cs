using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Shopping.Web.Authentication;

/// <summary>
/// On every authenticated HTTP request, snapshots the user&apos;s OAuth tokens
/// (saved on the auth cookie via <c>SaveTokens=true</c>) into <see cref="IUserAccessTokenStore"/>
/// keyed by the user&apos;s Keycloak <c>sub</c>.
///
/// This is what lets the Blazor circuit (where <c>HttpContext</c> is null) still send a bearer
/// token on outbound API calls. The <c>cookie</c> scheme is queried explicitly so the lookup
/// works regardless of whether the request&apos;s default scheme is cookie or OIDC.
/// </summary>
public sealed class OAuthTokenCaptureMiddleware(
    RequestDelegate next,
    ILogger<OAuthTokenCaptureMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, IUserAccessTokenStore store)
    {
        try
        {
            if (context.User?.Identity?.IsAuthenticated == true)
            {
                var sub = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                          ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);

                if (!string.IsNullOrEmpty(sub))
                {
                    var access = await context
                        .GetTokenAsync(CookieAuthenticationDefaults.AuthenticationScheme, "access_token")
                        .ConfigureAwait(false);

                    if (!string.IsNullOrEmpty(access))
                    {
                        var refresh = await context
                            .GetTokenAsync(CookieAuthenticationDefaults.AuthenticationScheme, "refresh_token")
                            .ConfigureAwait(false);
                        var expiresAtStr = await context
                            .GetTokenAsync(CookieAuthenticationDefaults.AuthenticationScheme, "expires_at")
                            .ConfigureAwait(false);

                        DateTimeOffset? expiresAt = null;
                        if (long.TryParse(expiresAtStr, out var unix))
                            expiresAt = DateTimeOffset.FromUnixTimeSeconds(unix);
                        else if (DateTimeOffset.TryParse(expiresAtStr, out var dt))
                            expiresAt = dt;

                        store.Set(sub, new OAuthTokens(access, refresh, expiresAt));
                        logger.LogInformation(
                            "OAuth token captured for user sub={Sub} from path={Path} (expires {Expires}).",
                            sub, context.Request.Path, expiresAt?.ToString("u") ?? "unknown");
                    }
                    else
                    {
                        logger.LogDebug(
                            "Authenticated request to {Path} has no access_token on the auth cookie.",
                            context.Request.Path);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to capture OAuth tokens for the current user on {Path}.",
                context.Request.Path);
        }

        await next(context).ConfigureAwait(false);
    }
}

public static class OAuthTokenCaptureMiddlewareExtensions
{
    public static IApplicationBuilder UseOAuthTokenCapture(this IApplicationBuilder app)
        => app.UseMiddleware<OAuthTokenCaptureMiddleware>();
}
