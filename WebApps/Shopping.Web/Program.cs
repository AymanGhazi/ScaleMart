using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddHttpContextAccessor();

// Shared Keycloak wiring: cookie + OIDC + role policies. See BuildingBlocks.Keycloak.
builder.Services.AddKeycloakInteractiveAuthentication(
    builder.Configuration, builder.Environment, cookieName: "ShoppingWeb.Auth");
builder.Services.AddKeycloakAuthorizationPolicies();

// Admins signing in with a generic return (e.g. "/" after login) land on the admin dashboard.
const string AdminLandingPath = "/admin";
builder.Services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, o =>
{
    var prior = o.Events.OnTicketReceived;
    o.Events.OnTicketReceived = async ctx =>
    {
        if (prior is not null)
            await prior(ctx);

        var log = ctx.HttpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("AdminPostLoginRedirect");

        var principal = ctx.Principal;
        if (principal?.Identity?.IsAuthenticated != true || ctx.Properties is null)
            return;

        // Role can be on ClaimTypes.Role or the raw "roles"/"role" claim depending on mapper config.
        var isAdmin = principal.IsInRole(Roles.Admin)
                      || principal.HasClaim(c =>
                          (c.Type == System.Security.Claims.ClaimTypes.Role
                           || c.Type == "role"
                           || c.Type == "roles")
                          && string.Equals(c.Value, Roles.Admin, StringComparison.OrdinalIgnoreCase));
        if (!isAdmin)
            return;

        if (!IsDefaultPostLoginReturn(ctx.Properties.RedirectUri))
        {
            log.LogDebug(
                "Admin sign-in keeping explicit returnUrl '{ReturnUrl}'.",
                ctx.Properties.RedirectUri);
            return;
        }

        log.LogInformation(
            "Admin sign-in: rewriting post-login redirect from '{From}' to '{To}'.",
            ctx.Properties.RedirectUri ?? "(none)", AdminLandingPath);

        ctx.Properties.RedirectUri = AdminLandingPath;
        ctx.ReturnUri = AdminLandingPath;
    };
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddMemoryCache();
builder.Services.AddTransient<Microsoft.AspNetCore.Authentication.IClaimsTransformation, ShoppingWebClaimsTransformer>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddSingleton<IUserAccessTokenStore, UserAccessTokenStore>();
builder.Services.AddScoped<TokenRefreshService>();
builder.Services.AddScoped<SessionExpiredService>();
builder.Services.AddScoped<BearerTokenHandler>();

// Belt-and-suspenders token capture: hook the cookie scheme's OnValidatePrincipal so
// tokens are pushed into IUserAccessTokenStore on every authenticated HTTP request
// (including the SignalR negotiate that creates the Blazor circuit).
builder.Services.AddCookieTokenCapture();
builder.Services.AddHttpClient("KeycloakToken")
    .ConfigurePrimaryHttpMessageHandler(static () => new HttpClientHandler())
    .ConfigureHttpClient(static c => c.Timeout = TimeSpan.FromSeconds(60));

builder.Services.AddHttpClient();

var gatewayBase = builder.Configuration["Services:yarp-api-gateway:http:0"];
if (string.IsNullOrWhiteSpace(gatewayBase))
    gatewayBase = builder.Configuration["APISettings:GatewayAddress"];
if (string.IsNullOrWhiteSpace(gatewayBase))
    throw new InvalidOperationException(
        "Gateway URL missing: run under Aspire (reference yarp-api-gateway) or set APISettings:GatewayAddress.");

static void ConfigureGatewayClient(HttpClient client, Uri baseUri)
{
    client.BaseAddress = baseUri;
    // Aspire / first-hit API cold starts can exceed the default 100s on slow machines;
    // cancellation then surfaces as TaskCanceledException with a SocketException inner.
    client.Timeout = TimeSpan.FromSeconds(120);
}

var gatewayJsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var gatewayRefitSettings = new RefitSettings(new SystemTextJsonContentSerializer(gatewayJsonOptions));

builder.Services.AddRefitClient<ICatalogService>(gatewayRefitSettings)
    .ConfigureHttpClient(c => ConfigureGatewayClient(c, new Uri(gatewayBase)))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddRefitClient<IBasketService>(gatewayRefitSettings)
    .ConfigureHttpClient(c => ConfigureGatewayClient(c, new Uri(gatewayBase)))
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddRefitClient<IOrderingService>(gatewayRefitSettings)
    .ConfigureHttpClient(c => ConfigureGatewayClient(c, new Uri(gatewayBase)))
    .AddHttpMessageHandler<BearerTokenHandler>();

// Management.API runs anonymous registration; we still attach a bearer token if present so
// later admin calls (GetUsers, etc.) work without extra wiring.
builder.Services.AddRefitClient<IManagementService>(gatewayRefitSettings)
    .ConfigureHttpClient(c => ConfigureGatewayClient(c, new Uri(gatewayBase)))
    .AddHttpMessageHandler<BearerTokenHandler>();

var discountGrpcUrl = builder.Configuration["Services:discount-grpc:http:0"]
                      ?? builder.Configuration["GrpcSettings:DiscountUrl"];
if (string.IsNullOrWhiteSpace(discountGrpcUrl))
{
    throw new InvalidOperationException(
        "Discount gRPC URL missing: run Shopping.Web under Aspire with WithReference(discount-grpc), or set GrpcSettings:DiscountUrl.");
}

builder.Services.AddGrpcClient<DiscountProtoService.DiscountProtoServiceClient>(options =>
{
    options.Address = new Uri(discountGrpcUrl);
});

builder.Services.AddScoped<DiscountGrpcCouponService>();
builder.Services.AddScoped<ProductImageStorage>();
builder.Services.AddScoped<Shopping.Web.Components.UI.ToastService>();

builder.Services.AddLocalization(static o => o.ResourcesPath = "Resources");
builder.Services.Configure<RequestLocalizationOptions>(static options =>
{
    var supported = new[] { "en", "ar" };
    options.SetDefaultCulture("en")
        .AddSupportedCultures(supported)
        .AddSupportedUICultures(supported);
    options.RequestCultureProviders =
    [
        new CookieRequestCultureProvider(),
        new AcceptLanguageHeaderRequestCultureProvider(),
    ];
});

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseCorrelationId();

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// Skip in HTTP-only containers (no ASP.NET dev cert in Linux images).
if (!string.IsNullOrEmpty(app.Configuration["ASPNETCORE_HTTPS_PORTS"]))
    app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseRouting();
app.UseRequestLocalization();
app.UseAuthentication();
app.UseAuthorization();
// Must run after UseAuthentication so context.User is populated for the cookie scheme.
app.UseOAuthTokenCapture();
app.UseAntiforgery();

app.MapHealthChecks("/health");

app.MapDefaultEndpoints();

app.MapAuthEndpoints();

app.MapGet("/culture/set/{culture}", (string culture, HttpContext ctx, string? returnUrl) =>
{
    CultureInfo ci;
    try
    {
        ci = CultureInfo.GetCultureInfo(culture.Trim());
    }
    catch (CultureNotFoundException)
    {
        return Results.BadRequest();
    }

    culture = ci.TwoLetterISOLanguageName.ToLowerInvariant();
    if (culture is not ("en" or "ar"))
        return Results.BadRequest();

    ctx.Response.Cookies.Append(
        CookieRequestCultureProvider.DefaultCookieName,
        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
        new CookieOptions
        {
            IsEssential = true,
            Path = "/",
            MaxAge = TimeSpan.FromDays(365),
            SameSite = SameSiteMode.Lax,
        });

    return Results.Redirect(SanitizeLocalReturnUrl(returnUrl));
}).AllowAnonymous();

app.MapRazorComponents<Shopping.Web.Components.App>()
    .AddInteractiveServerRenderMode();

app.MapPost("/api/support-chat", async (SupportChatApiRequest? request, ICatalogService catalog, ILoggerFactory loggerFactory) =>
{
    var logger = loggerFactory.CreateLogger("SupportChat");
    if (request is null || string.IsNullOrWhiteSpace(request.Message))
        return Results.BadRequest();

    try
    {
        var answer = await catalog.GetSupportProduct(request.Message.Trim());
        return Results.Json(new SupportChatApiResponse(answer.Response));
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Support chat catalog call failed.");
        return Results.Json(new SupportChatApiResponse("Sorry, sales support is temporarily unavailable."), statusCode: 503);
    }
}).AllowAnonymous();

app.Run();

static string SanitizeLocalReturnUrl(string? returnUrl)
{
    const string fallback = "/";
    if (string.IsNullOrWhiteSpace(returnUrl))
        return fallback;

    var u = Uri.UnescapeDataString(returnUrl.Trim());
    if (!u.StartsWith('/'))
        return fallback;
    if (u.StartsWith("//", StringComparison.Ordinal))
        return fallback;
    if (u.Contains("://", StringComparison.Ordinal))
        return fallback;

    return u;
}

/// <summary>Whether the OIDC return URI is only the site root — used to send admins to the admin dashboard.</summary>
static bool IsDefaultPostLoginReturn(string? redirectUri)
{
    if (string.IsNullOrWhiteSpace(redirectUri))
        return true;
    string path;
    if (Uri.TryCreate(redirectUri, UriKind.Absolute, out var absolute))
        path = absolute.AbsolutePath;
    else
        path = redirectUri.StartsWith('/') ? redirectUri : "/" + redirectUri;
    path = path.TrimEnd('/');
    return path.Length == 0 || path == "/";
}
