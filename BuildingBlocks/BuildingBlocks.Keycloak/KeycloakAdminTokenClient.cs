using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Keycloak;

/// <summary>Acquires and caches a service-account token via <c>grant_type=client_credentials</c>.</summary>
public interface IKeycloakServiceAccountTokenProvider
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default);
}

public sealed class KeycloakServiceAccountTokenProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<KeycloakRealmOptions> realmOptions,
    ILogger<KeycloakServiceAccountTokenProvider> logger) : IKeycloakServiceAccountTokenProvider
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    // cancellationToken is intentionally ignored: acquiring a shared service-account
    // token must never be aborted by an individual caller's lifetime (e.g. a Blazor
    // circuit being torn down). Both the semaphore and the HTTP call use None.
    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(CancellationToken.None);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _expiresAt)
                return _token;

            (_token, _expiresAt) = await FetchTokenAsync();
            return _token;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<(string Token, DateTimeOffset ExpiresAt)> FetchTokenAsync()
    {
        var realm = realmOptions.Value;

        if (string.IsNullOrWhiteSpace(realm.AuthServerUrl) || string.IsNullOrWhiteSpace(realm.Realm))
            throw new InvalidOperationException("Keycloak: 'Keycloak:AuthServerUrl' and 'Keycloak:Realm' are required.");
        if (string.IsNullOrWhiteSpace(realm.Resource))
            throw new InvalidOperationException("Keycloak: 'Keycloak:Resource' (client_id) is required.");
        if (string.IsNullOrWhiteSpace(realm.Credentials?.Secret))
            throw new InvalidOperationException("Keycloak: 'Keycloak:Credentials:Secret' (client_secret) is required.");

        var tokenUrl = $"{realm.AuthServerUrl.TrimEnd('/')}/realms/{realm.Realm}/protocol/openid-connect/token";

        using var body = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"]    = "client_credentials",
            ["client_id"]     = realm.Resource,
            ["client_secret"] = realm.Credentials.Secret!,
        });

        var http = httpClientFactory.CreateClient(KeycloakHttpClientNames.TokenEndpoint);

        // CancellationToken.None: token fetch must complete regardless of the caller's lifecycle.
        using var response = await http.PostAsync(tokenUrl, body, CancellationToken.None);
        var json = await response.Content.ReadAsStringAsync(CancellationToken.None);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Keycloak token request failed ({Status}): {Body}", (int)response.StatusCode, json);
            response.EnsureSuccessStatusCode();
        }

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var token = root.GetProperty("access_token").GetString()
                    ?? throw new InvalidOperationException("Keycloak token response is missing 'access_token'.");

        var expiresIn = root.TryGetProperty("expires_in", out var exp) && exp.TryGetInt32(out var sec) ? sec : 60;
        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(expiresIn - 30); // renew 30s early

        logger.LogInformation("Keycloak: service-account token acquired (expires in {ExpiresIn}s).", expiresIn);
        return (token, expiresAt);
    }
}
