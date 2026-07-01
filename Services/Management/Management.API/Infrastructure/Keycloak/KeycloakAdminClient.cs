using BuildingBlocks.Keycloak;
using Keycloak.Http.Api;
using Keycloak.Http.Client;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Management.API.Infrastructure.Keycloak;

/// <summary>
/// One-stop access to the typed Keycloak Admin REST API clients.
/// Call <see cref="ConnectAsync"/> once at the start of a use case and reuse the
/// returned <see cref="KeycloakAdminApis"/> across all calls in that operation.
/// </summary>
public interface IKeycloakAdminClient
{
    Task<KeycloakAdminApis> ConnectAsync(CancellationToken cancellationToken = default);
}

/// <summary>The three Keycloak Admin REST API clients needed by this service, sharing one token.</summary>
public sealed record KeycloakAdminApis(IUsersApi Users, IRolesApi Roles, IRoleMapperApi RoleMappings);

/// <summary>
/// Resolves a Keycloak Admin REST API session using a <b>service-account</b> access token only.
/// <para>
/// The token comes from <see cref="IKeycloakServiceAccountTokenProvider"/>: <c>grant_type=client_credentials</c>
/// with <c>Keycloak:Resource</c> (e.g. <c>sso-client</c>) and <c>Keycloak:Credentials:Secret</c>.
/// We do not forward the browser JWT: user access tokens typically lack <c>realm-management</c> roles,
/// which yields 403 on admin endpoints such as <c>GET …/users/{id}</c>.
/// </para>
/// </summary>
public sealed class KeycloakAdminClient(
    IHttpClientFactory httpClientFactory,
    IKeycloakServiceAccountTokenProvider serviceAccountTokens,
    IOptions<KeycloakRealmOptions> realmOptions,
    ILogger<KeycloakAdminClient> logger) : IKeycloakAdminClient
{
    public async Task<KeycloakAdminApis> ConnectAsync(CancellationToken cancellationToken = default)
    {
        var token = await serviceAccountTokens.GetAccessTokenAsync(cancellationToken);

        logger.LogDebug(
            "KeycloakAdminClient: using service-account token (client_credentials, client_id={ClientId}).",
            realmOptions.Value.Resource);

        var config = new Configuration
        {
            BasePath = $"{realmOptions.Value.AuthServerUrl.TrimEnd('/')}/admin",
            AccessToken = token,
        };

        // Pass the handler explicitly so the generated synchronous client is also
        // consistent with the named HttpClient's configuration (SSL, timeouts).
        var http    = httpClientFactory.CreateClient(KeycloakHttpClientNames.AdminApi);
        var handler = new HttpClientHandler();
        return new KeycloakAdminApis(
            Users:        new UsersApi(http, config, handler),
            Roles:        new RolesApi(http, config, handler),
            RoleMappings: new RoleMapperApi(http, config, handler));
    }
}
