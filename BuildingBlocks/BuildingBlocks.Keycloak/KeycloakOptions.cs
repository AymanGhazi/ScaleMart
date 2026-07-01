namespace BuildingBlocks.Keycloak;

/// <summary>
/// All Keycloak-related configuration in one place.
///
/// Bound from:
///   Keycloak                           -> <see cref="KeycloakRealmOptions"/>
///   Keycloak:Api                       -> <see cref="KeycloakApiBearerOptions"/>
///   Keycloak:Interactive               -> <see cref="KeycloakInteractiveOptions"/>
///   Keycloak:Admin                     -> <see cref="KeycloakAdminOptions"/>
///
/// Keep secrets (Credentials:Secret / Admin:ClientSecret) in user-secrets or environment vars,
/// NEVER in appsettings.json.
/// </summary>
public sealed class KeycloakRealmOptions
{
    public const string SectionName = "Keycloak";

    /// <summary>Full OIDC issuer URL, e.g. https://host/auth/realms/MyRealm. Leave empty to derive from AuthServerUrl + Realm.</summary>
    public string Authority { get; init; } = "";

    /// <summary>Keycloak base URL (includes legacy "/auth/" for KC &lt; 17 installs).</summary>
    public string AuthServerUrl { get; init; } = "";

    public string Realm { get; init; } = "";

    /// <summary>Interactive (SPA / Blazor) OIDC client id. Used as audience hint for role mapping too.</summary>
    public string Resource { get; init; } = "";

    public bool IsPublicClient { get; init; } = true;

    public KeycloakCredentials? Credentials { get; init; }

    public string ResolvedAuthority =>
        !string.IsNullOrWhiteSpace(Authority)
            ? Authority.TrimEnd('/')
            : $"{AuthServerUrl.TrimEnd('/')}/realms/{Realm}";
}

public sealed class KeycloakCredentials
{
    public string? Secret { get; init; }
}

/// <summary>JWT bearer validation for backend microservices. Section: <c>Keycloak:Api</c>.</summary>
public sealed class KeycloakApiBearerOptions
{
    public const string SectionName = "Keycloak:Api";

    /// <summary>Single acceptable JWT <c>aud</c> value. Ignored when <see cref="Audiences"/> is non-empty.</summary>
    public string Audience { get; init; } = "account";

    /// <summary>
    /// When non-empty, the access token must include an <c>aud</c> matching one of these values.
    /// Use this when browsers log in with one Keycloak client (e.g. <c>spa-client</c>) while older configs used another (<c>sso-client</c>);
    /// Keycloak user tokens often use <c>account</c> as <c>aud</c>.
    /// </summary>
    public string[]? Audiences { get; init; }

    /// <summary>
    /// Accepted JWT issuers (<c>iss</c>). When null or empty, <see cref="AddKeycloakBearerAuthentication"/> derives variants from the realm authority (legacy <c>/auth/realms/</c> vs <c>/realms/</c>).
    /// </summary>
    public string[]? ValidIssuers { get; init; }

    public bool RequireHttpsMetadata { get; init; } = true;
    public bool MapRolesFromClaims { get; init; } = true;

    /// <summary>
    /// When <c>true</c>, the API can opt in to <c>UseKeycloakJwtDiagnostics()</c>, which logs the
    /// inbound <c>Authorization</c> header, parsed (unverified) JWT claims (<c>sub</c>/<c>aud</c>/<c>iss</c>/<c>azp</c>/<c>exp</c>/roles),
    /// post-auth <c>User.IsAuthenticated</c>, and any JWT validation failure stashed by <c>OnAuthenticationFailed</c>.
    /// The raw token is NEVER logged. Disable in production (default <c>false</c>).
    /// </summary>
    public bool LogJwtDiagnostics { get; init; } = false;
}

/// <summary>Cookie + OIDC settings for interactive apps. Section: <c>Keycloak:Interactive</c>.</summary>
public sealed class KeycloakInteractiveOptions
{
    public const string SectionName = "Keycloak:Interactive";

    public string CallbackPath { get; init; } = "/signin-oidc";
    public string SignedOutCallbackPath { get; init; } = "/signout-callback-oidc";
    public string RemoteSignOutPath { get; init; } = "/signout-oidc";
    public string AccessDeniedPath { get; init; } = "/access-denied";
    public string PostLogoutRedirectUri { get; init; } = "/";
    public int RefreshThresholdSeconds { get; init; } = 60;
    public bool RequireHttpsMetadata { get; init; } = true;
    public string[] Scopes { get; init; } = ["openid", "profile", "email", "roles", "offline_access"];
}

/// <summary>
/// Keycloak Admin REST API options. Section: <c>Keycloak:Admin</c>.
///
/// The service-account credentials (client_id / client_secret) are reused from
/// <see cref="KeycloakRealmOptions.Resource"/> and <see cref="KeycloakRealmOptions.Credentials"/>,
/// so no separate client-id/secret is needed here.
/// </summary>
public sealed class KeycloakAdminOptions
{
    public const string SectionName = "Keycloak:Admin";

    public string DefaultCustomerRoleName { get; init; } = Roles.Customer;
    public string UpdatePasswordRequiredAction { get; init; } = "UPDATE_PASSWORD";
}

public static class Roles
{
    public const string Customer = "Customer";
    public const string Admin = "Admin";
}

public static class KeycloakPolicies
{
    public const string RequireCustomer = nameof(RequireCustomer);
    public const string RequireAdmin = nameof(RequireAdmin);
    /// <summary>Authenticated user with realm role <see cref="Roles.Customer"/> or <see cref="Roles.Admin"/>.</summary>
    public const string RequireCustomerOrAdmin = nameof(RequireCustomerOrAdmin);
}

public static class KeycloakHttpClientNames
{
    /// <summary>HttpClient used only for the <c>/realms/{realm}/protocol/openid-connect/token</c> POST.</summary>
    public const string TokenEndpoint = "Keycloak.TokenEndpoint";

    /// <summary>
    /// HttpClient handed to the generated <c>Keycloak.Http</c> typed API clients
    /// (<c>UsersApi</c>, <c>RolesApi</c>, <c>RoleMapperApi</c>). No <c>BaseAddress</c> is set —
    /// the client passes the full base URL via <c>Configuration.BasePath</c>.
    /// </summary>
    public const string AdminApi = "Keycloak.AdminApi";
}
