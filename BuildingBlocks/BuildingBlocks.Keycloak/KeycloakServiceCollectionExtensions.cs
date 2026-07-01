using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.Keycloak;

/// <summary>
/// One-stop registration for the three Keycloak integration modes used in the solution.
///
///   AddKeycloakBearerAuthentication       -- backend APIs (Catalog, Basket, Ordering, Management)
///   AddKeycloakInteractiveAuthentication  -- Blazor Server (cookie + OIDC redirect)
///   AddKeycloakAdminClient                -- Management.API only (Admin REST calls via HttpClient)
///   AddKeycloakAuthorizationPolicies      -- shared role policies (Customer / Admin)
/// </summary>
public static class KeycloakServiceCollectionExtensions
{
    // -------- 1) JWT Bearer for backend APIs --------
    public static IServiceCollection AddKeycloakBearerAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<KeycloakRealmOptions>(configuration.GetSection(KeycloakRealmOptions.SectionName));
        services.Configure<KeycloakApiBearerOptions>(configuration.GetSection(KeycloakApiBearerOptions.SectionName));

        var realm = configuration.GetSection(KeycloakRealmOptions.SectionName).Get<KeycloakRealmOptions>()
                    ?? throw new InvalidOperationException($"Missing config section '{KeycloakRealmOptions.SectionName}'.");
        var api = configuration.GetSection(KeycloakApiBearerOptions.SectionName).Get<KeycloakApiBearerOptions>()
                  ?? new KeycloakApiBearerOptions();

        var acceptedAudiences = api.Audiences is { Length: > 0 }
            ? api.Audiences
            : (!string.IsNullOrWhiteSpace(api.Audience) ? new[] { api.Audience } : Array.Empty<string>());

        var validIssuers = api.ValidIssuers is { Length: > 0 }
            ? api.ValidIssuers
            : BuildKeycloakIssuerVariants(realm.ResolvedAuthority);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.Authority = realm.ResolvedAuthority;
                // Single audience flows through JwtBearerOptions for metadata compatibility; multi-audience only uses TokenValidationParameters.
                o.Audience = acceptedAudiences.Length == 1 ? acceptedAudiences[0] : null;
                o.RequireHttpsMetadata = api.RequireHttpsMetadata;
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateAudience = acceptedAudiences.Length > 0,
                    ValidAudiences = acceptedAudiences.Length > 0 ? acceptedAudiences : null,
                    ValidateIssuer = validIssuers.Length > 0,
                    ValidIssuers = validIssuers.Length > 0 ? validIssuers : null,
                    NameClaimType = "preferred_username",
                    RoleClaimType = ClaimTypes.Role,
                };

                o.Events = new JwtBearerEvents
                {
                    OnTokenValidated = ctx =>
                    {
                        if (!api.MapRolesFromClaims) return Task.CompletedTask;
                        var log = ctx.HttpContext.RequestServices
                            .GetRequiredService<ILoggerFactory>()
                            .CreateLogger("KeycloakJwtBearer");
                        KeycloakClaimsMapping.MapFromPrincipal(ctx.Principal, realm.Resource, log);
                        return Task.CompletedTask;
                    },
                    OnAuthenticationFailed = ctx =>
                    {
                        var log = ctx.HttpContext.RequestServices
                            .GetRequiredService<ILoggerFactory>()
                            .CreateLogger("KeycloakJwtBearer");
                        log.LogWarning(ctx.Exception,
                            "JWT auth failed for {Method} {Path}: {Error}",
                            ctx.HttpContext.Request.Method,
                            ctx.HttpContext.Request.Path,
                            ctx.Exception.Message);
                        // Stash for KeycloakJwtDiagnosticsMiddleware to render in the post-pipeline log line.
                        ctx.HttpContext.Items[KeycloakDiagnosticsKeys.JwtFailure] =
                            $"{ctx.Exception.GetType().Name}: {ctx.Exception.Message}";
                        return Task.CompletedTask;
                    },
                    OnChallenge = ctx =>
                    {
                        if (ctx.AuthenticateFailure is not null)
                            return Task.CompletedTask;
                        var log = ctx.HttpContext.RequestServices
                            .GetRequiredService<ILoggerFactory>()
                            .CreateLogger("KeycloakJwtBearer");
                        log.LogInformation("JWT challenge issued for {Method} {Path}.",
                            ctx.HttpContext.Request.Method, ctx.HttpContext.Request.Path);
                        return Task.CompletedTask;
                    },
                };
            });

        return services;
    }

    // -------- 2) Cookie + OIDC for Blazor Server / MVC --------
    public static IServiceCollection AddKeycloakInteractiveAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        string cookieName)
    {
        services.Configure<KeycloakRealmOptions>(configuration.GetSection(KeycloakRealmOptions.SectionName));
        services.Configure<KeycloakInteractiveOptions>(configuration.GetSection(KeycloakInteractiveOptions.SectionName));

        var realm = configuration.GetSection(KeycloakRealmOptions.SectionName).Get<KeycloakRealmOptions>()
                    ?? throw new InvalidOperationException($"Missing config section '{KeycloakRealmOptions.SectionName}'.");
        var auth = configuration.GetSection(KeycloakInteractiveOptions.SectionName).Get<KeycloakInteractiveOptions>()
                   ?? new KeycloakInteractiveOptions();

        if (string.IsNullOrWhiteSpace(realm.ResolvedAuthority))
            throw new InvalidOperationException("Keycloak: set 'Keycloak:Authority' or 'Keycloak:AuthServerUrl' + 'Keycloak:Realm'.");
        if (string.IsNullOrWhiteSpace(realm.Resource))
            throw new InvalidOperationException("Keycloak:Resource (client id) is required.");
        if (!realm.IsPublicClient && string.IsNullOrWhiteSpace(realm.Credentials?.Secret))
            throw new InvalidOperationException("Keycloak: confidential client requires 'Keycloak:Credentials:Secret'.");

        services
            .AddAuthentication(o =>
            {
                o.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                o.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
                o.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(o =>
            {
                o.Cookie.Name = environment.IsProduction() ? $"__Host-{cookieName}" : cookieName;
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                o.ExpireTimeSpan = TimeSpan.FromHours(8);
                o.SlidingExpiration = true;
                o.AccessDeniedPath = auth.AccessDeniedPath;
            })
            .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, o =>
            {
                o.Authority = realm.ResolvedAuthority;
                o.ClientId = realm.Resource;
                if (!realm.IsPublicClient && !string.IsNullOrEmpty(realm.Credentials?.Secret))
                    o.ClientSecret = realm.Credentials.Secret;

                o.ResponseType = OpenIdConnectResponseType.Code;
                o.UsePkce = true;
                o.SaveTokens = true;
                o.GetClaimsFromUserInfoEndpoint = true;
                o.RequireHttpsMetadata = auth.RequireHttpsMetadata;
                // Keycloak advertises PAR endpoint; public clients can't authenticate to it,
                // so disable PAR and use the classic auth code + PKCE redirect.
                o.PushedAuthorizationBehavior = PushedAuthorizationBehavior.Disable;

                o.CallbackPath = auth.CallbackPath;
                o.SignedOutCallbackPath = auth.SignedOutCallbackPath;
                o.RemoteSignOutPath = auth.RemoteSignOutPath;

                o.MapInboundClaims = false;
                o.TokenValidationParameters.NameClaimType = "preferred_username";
                o.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;

                o.Scope.Clear();
                foreach (var scope in auth.Scopes) o.Scope.Add(scope);

                o.Events.OnRedirectToIdentityProviderForSignOut = ctx =>
                {
                    var req = ctx.HttpContext.Request;
                    var baseUri = $"{req.Scheme}://{req.Host}{req.PathBase}";
                    ctx.ProtocolMessage.PostLogoutRedirectUri =
                        string.IsNullOrWhiteSpace(auth.PostLogoutRedirectUri)
                            ? baseUri.TrimEnd('/')
                            : new Uri(new Uri(baseUri), auth.PostLogoutRedirectUri).ToString();
                    return Task.CompletedTask;
                };

                o.Events.OnTokenValidated = ctx =>
                {
                    var log = ctx.HttpContext.RequestServices
                        .GetRequiredService<ILoggerFactory>()
                        .CreateLogger("KeycloakOidc");
                    if (ctx.Principal?.Identity is ClaimsIdentity identity)
                        KeycloakClaimsMapping.MapFromAccessTokenJwt(
                            ctx.TokenEndpointResponse?.AccessToken, identity, realm.Resource, log);
                    return Task.CompletedTask;
                };

                o.Events.OnRemoteFailure = ctx =>
                {
                    var log = ctx.HttpContext.RequestServices
                        .GetRequiredService<ILoggerFactory>()
                        .CreateLogger("KeycloakOidc");
                    log.LogError(ctx.Failure,
                        "OIDC remote failure from {Authority}: {Message}",
                        realm.ResolvedAuthority, ctx.Failure?.Message);
                    ctx.Response.Redirect(auth.AccessDeniedPath);
                    ctx.HandleResponse();
                    return Task.CompletedTask;
                };
            });

        return services;
    }

    // -------- 3) Authorization policies (shared) --------
    public static AuthorizationBuilder AddKeycloakAuthorizationPolicies(this IServiceCollection services)
    {
        return services.AddAuthorizationBuilder()
            .AddPolicy(KeycloakPolicies.RequireCustomer,
                p => p.RequireAuthenticatedUser().RequireRole(Roles.Customer))
            .AddPolicy(KeycloakPolicies.RequireAdmin,
                p => p.RequireAuthenticatedUser().RequireRole(Roles.Admin))
            .AddPolicy(KeycloakPolicies.RequireCustomerOrAdmin,
                p => p.RequireAuthenticatedUser().RequireAssertion(ctx =>
                    ctx.User.IsInRole(Roles.Customer) || ctx.User.IsInRole(Roles.Admin)));
    }

    // -------- 4) Keycloak Admin REST client (Management.API) --------
    /// <summary>
    /// Registers everything a service needs to call the Keycloak Admin REST API:
    /// <list type="bullet">
    ///   <item><see cref="IKeycloakServiceAccountTokenProvider"/> (cached client_credentials token)</item>
    ///   <item>Two named HttpClients (see <see cref="KeycloakHttpClientNames"/>)</item>
    /// </list>
    /// Pass <paramref name="environment"/> so self-signed certs are accepted only in Development.
    /// </summary>
    public static IServiceCollection AddKeycloakAdminClient(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? environment = null)
    {
        services.Configure<KeycloakRealmOptions>(configuration.GetSection(KeycloakRealmOptions.SectionName));
        services.Configure<KeycloakAdminOptions>(configuration.GetSection(KeycloakAdminOptions.SectionName));
        services.AddHttpContextAccessor();
        services.AddSingleton<IKeycloakServiceAccountTokenProvider, KeycloakServiceAccountTokenProvider>();

        var allowSelfSigned = environment?.IsDevelopment() ?? false;

        services.AddHttpClient(KeycloakHttpClientNames.TokenEndpoint)
            .ConfigurePrimaryHttpMessageHandler(() => BuildPrimaryHandler(allowSelfSigned));

        services.AddHttpClient(KeycloakHttpClientNames.AdminApi, c => c.Timeout = TimeSpan.FromSeconds(120))
            .ConfigurePrimaryHttpMessageHandler(() => BuildPrimaryHandler(allowSelfSigned));

        return services;
    }

    /// <summary>
    /// Keycloak may emit <c>iss</c> with or without the legacy <c>/auth/</c> segment. Accept both so JWT validation matches the token.
    /// </summary>
    private static string[] BuildKeycloakIssuerVariants(string resolvedAuthority)
    {
        var a = resolvedAuthority.TrimEnd('/');
        if (string.IsNullOrEmpty(a))
            return [];

        var set = new HashSet<string>(StringComparer.Ordinal) { a };

        const StringComparison cmp = StringComparison.OrdinalIgnoreCase;
        if (a.Contains("/auth/realms/", cmp))
            set.Add(a.Replace("/auth/realms/", "/realms/", cmp));
        else if (a.Contains("/realms/", cmp) && !a.Contains("/auth/", cmp))
            set.Add(a.Replace("/realms/", "/auth/realms/", cmp));

        return set.ToArray();
    }

    private static HttpClientHandler BuildPrimaryHandler(bool allowSelfSigned)
    {
        var handler = new HttpClientHandler();
        if (allowSelfSigned)
            handler.ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
        return handler;
    }
}
