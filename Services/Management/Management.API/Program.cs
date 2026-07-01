using System.Reflection;
using BuildingBlocks.Behaviors;
using BuildingBlocks.HealthChecks;
using Management.API.Infrastructure.Keycloak;
using Management.API.Infrastructure.Ordering;
using Microsoft.OpenApi.Models;
using ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

// ------------------------------------------------------------------ Cross-cutting --
var assembly = typeof(Program).Assembly;

builder.Services.AddCarter();
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(assembly);
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
    cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
});
builder.Services.AddValidatorsFromAssembly(assembly);
builder.Services.AddExceptionHandler<CustomExceptionHandler>();
builder.Services.AddProblemDetails();

// ------------------------------------------------------------------ Keycloak --
// Authentication: JWT bearer (Admin-only endpoints validate via Authorization policies).
builder.Services.AddKeycloakBearerAuthentication(builder.Configuration);
builder.Services.AddKeycloakAuthorizationPolicies();

// Admin HttpClient: client-credentials -> Bearer header on every Keycloak /admin/realms/{realm}/* call.
builder.Services.AddKeycloakAdminClient(builder.Configuration, builder.Environment);

builder.Services.AddScoped<IKeycloakAdminClient, KeycloakAdminClient>();
builder.Services.AddScoped<IKeycloakUserService, KeycloakUserService>();

builder.Services.Configure<OrderingRegistrationOptions>(builder.Configuration.GetSection("Ordering"));
builder.Services.AddHttpClient<IOrderingCustomerRegistrationClient, OrderingCustomerRegistrationClient>((sp, client) =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var baseUrl = cfg["Ordering:BaseUrl"];
    client.BaseAddress = string.IsNullOrWhiteSpace(baseUrl)
        ? new Uri("https+http://ordering-api")
        : new Uri(baseUrl);
});

// ------------------------------------------------------------------ Swagger --
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "Management.API", Version = "v1" });

    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste a Keycloak access token. Example: 'Bearer eyJhbGciOi...'.",
    });

    o.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
        }] = []
    });
});

builder.Services.AddHealthCheckServices("Management.API", builder.Environment, builder.Configuration);
builder.Services.AddHealthChecks();

// ------------------------------------------------------------------ Pipeline --
var app = builder.Build();

app.UseCorrelationId();
app.UseExceptionHandler(_ => { });

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthCheckEndpoints();
app.MapDefaultEndpoints();

app.MapCarter();

app.Run();
