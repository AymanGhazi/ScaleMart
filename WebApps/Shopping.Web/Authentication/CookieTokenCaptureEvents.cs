using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Shopping.Web.Authentication;

/// <summary>
/// Belt-and-suspenders companion to <see cref="OAuthTokenCaptureMiddleware"/>.
///
/// Wires the cookie scheme&apos;s <see cref="CookieAuthenticationEvents.OnValidatePrincipal"/>
/// so that every time the auth cookie is validated (every authenticated HTTP request,
/// including the SignalR negotiate that starts a Blazor circuit) the user&apos;s OAuth tokens
/// are pushed into <see cref="IUserAccessTokenStore"/>. This guarantees the token is
/// available to the Blazor circuit even when <c>HttpContext</c> is null.
/// </summary>
public static class CookieTokenCaptureEvents
{
    public static void AddCookieTokenCapture(this IServiceCollection services)
    {
        services.PostConfigure<CookieAuthenticationOptions>(
            CookieAuthenticationDefaults.AuthenticationScheme,
            options =>
            {
                var previous = options.Events.OnValidatePrincipal;
                options.Events.OnValidatePrincipal = async ctx =>
                {
                    if (previous is not null) await previous(ctx);
                    await CaptureAsync(ctx);
                };
            });
    }

    private static Task CaptureAsync(CookieValidatePrincipalContext ctx)
    {
        try
        {
            var sub = ctx.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                      ?? ctx.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(sub) || ctx.Properties is null) return Task.CompletedTask;

            var access = ctx.Properties.GetTokenValue("access_token");
            if (string.IsNullOrEmpty(access)) return Task.CompletedTask;

            var refresh = ctx.Properties.GetTokenValue("refresh_token");
            var expStr  = ctx.Properties.GetTokenValue("expires_at");

            DateTimeOffset? expiresAt = null;
            if (long.TryParse(expStr, out var unix))
                expiresAt = DateTimeOffset.FromUnixTimeSeconds(unix);
            else if (DateTimeOffset.TryParse(expStr, out var dt))
                expiresAt = dt;

            var store  = ctx.HttpContext.RequestServices.GetRequiredService<IUserAccessTokenStore>();
            var logger = ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("CookieTokenCapture");

            store.Set(sub, new OAuthTokens(access, refresh, expiresAt));
            logger.LogInformation(
                "OAuth token captured (cookie validation) for user sub={Sub} (expires {Expires}).",
                sub, expiresAt?.ToString("u") ?? "unknown");
        }
        catch
        {
            // Never fail authentication because of token capture.
        }
        return Task.CompletedTask;
    }
}
