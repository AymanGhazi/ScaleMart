using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using BuildingBlocks.Keycloak;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Shopping.Web.Authentication;

/// <summary>
/// Returns a usable access token for the current user.
///
/// Lookup order:
///   1. <see cref="IHttpContextAccessor.HttpContext"/> cookie (available on HTTP requests).
///   2. <see cref="IUserAccessTokenStore"/> keyed by the user&apos;s <c>sub</c>
///      (populated by <see cref="OAuthTokenCaptureMiddleware"/> on every HTTP request including
///      the SignalR negotiate that creates the Blazor circuit).
///
/// When the access token is expired (or about to expire within
/// <see cref="KeycloakInteractiveOptions.RefreshThresholdSeconds"/>), the service uses the
/// refresh token to obtain a new access token from Keycloak (<c>grant_type=refresh_token</c>)
/// and updates <see cref="IUserAccessTokenStore"/>. The user only has to re-login when the
/// refresh token itself is revoked / expired.
/// </summary>
public sealed class TokenRefreshService(
    IHttpContextAccessor httpContextAccessor,
    CurrentUser currentUser,
    IUserAccessTokenStore tokenStore,
    IHttpClientFactory httpClientFactory,
    IOptions<KeycloakInteractiveOptions> authOptions,
    IOptions<KeycloakRealmOptions> realmOptions,
    ILogger<TokenRefreshService> logger)
{
    /// <summary>Serialises refresh-token exchanges per user sub to avoid thundering-herd refreshes
    /// when several Blazor components fire API calls in parallel after a token expires.</summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> RefreshGate = new();

    public async Task<string?> GetValidAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        var tokens = await ResolveAsync().ConfigureAwait(false);

        if (tokens is null || string.IsNullOrEmpty(tokens.AccessToken))
        {
            logger.LogDebug("No access token available for the current user.");
            return null;
        }

        var threshold = TimeSpan.FromSeconds(Math.Max(0, authOptions.Value.RefreshThresholdSeconds));
        var expiringSoon = tokens.ExpiresAtUtc.HasValue
                           && DateTimeOffset.UtcNow + threshold >= tokens.ExpiresAtUtc.Value;

        if (!expiringSoon)
            return tokens.AccessToken;

        // Expired (or about to). Try refresh_token first; only force re-login when that fails.
        var userId = currentUser.UserId;
        var refreshed = await TryRefreshAsync(userId, tokens.RefreshToken, cancellationToken)
            .ConfigureAwait(false);
        if (refreshed is not null)
        {
            if (!string.IsNullOrEmpty(userId))
                tokenStore.Set(userId, refreshed);
            logger.LogInformation(
                "Refreshed access token for sub={Sub} (new exp={Expires}).",
                userId, refreshed.ExpiresAtUtc?.ToString("u") ?? "unknown");
            return refreshed.AccessToken;
        }

        logger.LogInformation(
            "Access token expired and refresh failed (threshold={Threshold}s). User must log in again.",
            threshold.TotalSeconds);
        if (!string.IsNullOrEmpty(userId))
            tokenStore.Clear(userId);
        return null;
    }

    private async Task<OAuthTokens?> ResolveAsync()
    {
        var http = httpContextAccessor.HttpContext;
        if (http?.User.Identity?.IsAuthenticated == true)
        {
            var access = await http
                .GetTokenAsync(
                    Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme,
                    "access_token")
                .ConfigureAwait(false);
            if (!string.IsNullOrEmpty(access))
            {
                var refresh = await http
                    .GetTokenAsync(
                        Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme,
                        "refresh_token")
                    .ConfigureAwait(false);
                var expiresAtStr = await http
                    .GetTokenAsync(
                        Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme,
                        "expires_at")
                    .ConfigureAwait(false);
                DateTimeOffset? expiresAt = null;
                if (long.TryParse(expiresAtStr, out var unix))
                    expiresAt = DateTimeOffset.FromUnixTimeSeconds(unix);
                else if (DateTimeOffset.TryParse(expiresAtStr, out var dt))
                    expiresAt = dt;

                // Cross-check with the store: if a previous refresh already produced a newer
                // token (e.g. during the Blazor circuit), prefer that one over the stale cookie.
                var userId = currentUser.UserId;
                if (!string.IsNullOrEmpty(userId))
                {
                    var stored = tokenStore.Get(userId);
                    if (stored is { ExpiresAtUtc: { } storedExp }
                        && (!expiresAt.HasValue || storedExp > expiresAt.Value))
                    {
                        logger.LogDebug("Using fresher token from store over stale cookie for sub={Sub}.", userId);
                        return stored;
                    }
                }

                logger.LogDebug("Resolved access token from HttpContext (cookie).");
                return new OAuthTokens(access, refresh, expiresAt);
            }
        }

        // Blazor circuit path: HttpContext is null, fetch tokens captured during the SignalR negotiate.
        var subId = currentUser.UserId;
        if (string.IsNullOrEmpty(subId))
        {
            logger.LogWarning(
                "Cannot resolve access token: no HttpContext and no user sub from AuthenticationStateProvider.");
            return null;
        }

        var stored2 = tokenStore.Get(subId);
        if (stored2 is null)
        {
            logger.LogWarning(
                "Cannot resolve access token: no entry in IUserAccessTokenStore for sub={Sub}. " +
                "OAuthTokenCaptureMiddleware/OnValidatePrincipal probably did not run on the SignalR negotiate.",
                subId);
            return null;
        }

        logger.LogDebug("Resolved access token from IUserAccessTokenStore for sub={Sub}.", subId);
        return stored2;
    }

    private async Task<OAuthTokens?> TryRefreshAsync(
        string? userId,
        string? refreshToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            logger.LogWarning("Cannot refresh access token: no refresh_token on cookie/store for sub={Sub}.", userId);
            return null;
        }

        var realm = realmOptions.Value;
        if (string.IsNullOrEmpty(realm.ResolvedAuthority) || string.IsNullOrEmpty(realm.Resource))
        {
            logger.LogWarning("Cannot refresh access token: KeycloakRealmOptions is missing Authority/Resource.");
            return null;
        }

        // Serialise per-user refreshes (Blazor circuits often fan out parallel API calls).
        var gate = string.IsNullOrEmpty(userId) ? null : RefreshGate.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        if (gate is not null)
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Another waiter on the same gate may have already refreshed — re-check the store first.
            if (!string.IsNullOrEmpty(userId))
            {
                var existing = tokenStore.Get(userId);
                if (existing is { ExpiresAtUtc: { } exp }
                    && DateTimeOffset.UtcNow + TimeSpan.FromSeconds(authOptions.Value.RefreshThresholdSeconds) < exp)
                {
                    return existing;
                }
            }

            var tokenEndpoint = $"{realm.ResolvedAuthority.TrimEnd('/')}/protocol/openid-connect/token";

            var form = new List<KeyValuePair<string, string>>
            {
                new("grant_type", "refresh_token"),
                new("client_id", realm.Resource),
                new("refresh_token", refreshToken),
            };
            if (!realm.IsPublicClient && !string.IsNullOrEmpty(realm.Credentials?.Secret))
                form.Add(new("client_secret", realm.Credentials.Secret));

            using var request = new HttpRequestMessage(HttpMethod.Post, tokenEndpoint)
            {
                Content = new FormUrlEncodedContent(form),
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var client = httpClientFactory.CreateClient("KeycloakToken");
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                // Keycloak returns 400 "invalid_grant" when the refresh token is itself expired/revoked.
                logger.LogWarning(
                    "Keycloak refresh_token grant failed: {Status} {Body}.", (int)response.StatusCode, Truncate(body, 256));
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var newAccess = root.TryGetProperty("access_token", out var at) ? at.GetString() : null;
            if (string.IsNullOrEmpty(newAccess))
            {
                logger.LogWarning("Keycloak refresh response did not include an access_token.");
                return null;
            }
            var newRefresh = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : refreshToken;
            var expiresIn = root.TryGetProperty("expires_in", out var ei) && ei.TryGetInt32(out var ein) ? ein : 300;

            return new OAuthTokens(newAccess!, newRefresh, DateTimeOffset.UtcNow.AddSeconds(expiresIn));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Unexpected error while refreshing access token via Keycloak.");
            return null;
        }
        finally
        {
            gate?.Release();
        }
    }

    private static string Truncate(string s, int max) =>
        string.IsNullOrEmpty(s) || s.Length <= max ? s : s[..max] + "…";
}
