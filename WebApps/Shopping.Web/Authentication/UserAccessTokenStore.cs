using Microsoft.Extensions.Caching.Memory;

namespace Shopping.Web.Authentication;

/// <summary>Snapshot of the OAuth tokens captured for a signed-in user during an HTTP request.</summary>
public sealed record OAuthTokens(string AccessToken, string? RefreshToken, DateTimeOffset? ExpiresAtUtc);

/// <summary>
/// Server-side, keyed-by-<c>sub</c> token cache. Bridges the gap between
/// the HTTP request that authenticates the user (cookie + <c>SaveTokens=true</c>)
/// and the Blazor Server circuit, where <see cref="IHttpContextAccessor.HttpContext"/> is <c>null</c>.
///
/// Populated by <see cref="OAuthTokenCaptureMiddleware"/> on every authenticated request
/// (including the SignalR negotiate request that creates the circuit).
/// </summary>
public interface IUserAccessTokenStore
{
    void Set(string userId, OAuthTokens tokens);
    OAuthTokens? Get(string userId);
    void Clear(string userId);
}

public sealed class UserAccessTokenStore(IMemoryCache cache) : IUserAccessTokenStore
{
    private static readonly TimeSpan EntryLifetime = TimeSpan.FromHours(12);

    public void Set(string userId, OAuthTokens tokens)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(tokens.AccessToken)) return;

        // Don't overwrite a fresher entry with an older one. This matters because the cookie's
        // saved tokens may be stale right after a refresh during a Blazor circuit: the next HTTP
        // request would re-read the stale cookie via OAuthTokenCaptureMiddleware and would
        // otherwise clobber the freshly-refreshed access token sitting in the store.
        var existing = cache.Get<OAuthTokens>(Key(userId));
        if (existing is { ExpiresAtUtc: { } existingExp }
            && tokens.ExpiresAtUtc is { } newExp
            && newExp < existingExp)
        {
            return;
        }

        var absoluteExpiration = tokens.ExpiresAtUtc ?? DateTimeOffset.UtcNow.Add(EntryLifetime);
        cache.Set(Key(userId), tokens, absoluteExpiration);
    }

    public OAuthTokens? Get(string userId) =>
        string.IsNullOrEmpty(userId) ? null : cache.Get<OAuthTokens>(Key(userId));

    public void Clear(string userId)
    {
        if (string.IsNullOrEmpty(userId)) return;
        cache.Remove(Key(userId));
    }

    private static string Key(string userId) => $"oauth:tokens:{userId}";
}
