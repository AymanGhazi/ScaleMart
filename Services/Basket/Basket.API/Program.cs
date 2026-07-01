using BuildingBlock.Messaging.MassTransit;
using BuildingBlocks.Behaviors;
using BuildingBlocks.Exceptions.handler;
using BuildingBlocks.HealthChecks;
using BuildingBlocks.Keycloak;
using Basket.API.Discount;
using Npgsql;
using ServiceDefaults;

// gRPC over HTTP/2 without TLS; address from Aspire Services:discount-grpc:http:0 or GrpcSettings:DiscountUrl
AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var rawConnectionString = builder.Configuration.GetConnectionString("basketdb")
    ?? builder.Configuration.GetConnectionString("Database");
var redisConnection = builder.Configuration.GetConnectionString("redis")
    ?? builder.Configuration.GetConnectionString("Redis");
if (string.IsNullOrWhiteSpace(rawConnectionString))
    throw new InvalidOperationException("PostgreSQL connection not configured: use Aspire WithReference(basketdb) or set ConnectionStrings:basketdb.");
if (string.IsNullOrWhiteSpace(redisConnection))
    throw new InvalidOperationException("Redis not configured: use Aspire WithReference(redis) or set ConnectionStrings:redis.");

// Give Marten room for first-run schema build; default 30s causes
// "PostgreSQL timed out while trying to read data" on cold start.
var connectionString = new NpgsqlConnectionStringBuilder(rawConnectionString)
{
    Timeout = 30,
    CommandTimeout = 300,
    KeepAlive = 30,
}.ToString();
var assembly = typeof(Program).Assembly;

builder.Services.AddCarter();
builder.Services.AddMediatR(config =>
{
    config.RegisterServicesFromAssembly(assembly);
    config.AddOpenBehavior(typeof(ValidationBehavior<,>));
    config.AddOpenBehavior(typeof(LoggingBehavior<,>));
});
builder.Services.AddValidatorsFromAssembly(assembly);

builder.Services.AddMarten(opts =>
{
    opts.Connection(connectionString!);
    opts.Schema.For<ShoppingCart>().Identity(x => x.UserName);
}).UseLightweightSessions();
builder.Services.AddScoped<IBasketRepository, BasketRepository>();

builder.Services.Decorate<IBasketRepository, CachedBasketRepository>();
builder.Services.AddStackExchangeRedisCache(opt =>
{
    opt.Configuration = redisConnection;
});

var discountUrl = builder.Configuration["Services:discount-grpc:http:0"]
    ?? builder.Configuration["GrpcSettings:DiscountUrl"]
    ?? throw new InvalidOperationException(
        "Discount gRPC URL missing: run under Aspire (WithReference discount-grpc) or set GrpcSettings:DiscountUrl.");

builder.Services.AddHttpContextAccessor();

builder.Services.AddGrpcClient<DiscountProtoService.DiscountProtoServiceClient>(opt =>
{
    opt.Address = new Uri(discountUrl);
}).ConfigurePrimaryHttpMessageHandler(() =>
{
    var handler = new HttpClientHandler();
    if (builder.Environment.IsDevelopment())
    {
        handler.ServerCertificateCustomValidationCallback =
            HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    }

    return handler;
});

var catalogPricingBase = builder.Configuration["Services:catalog-api:http:0"]
    ?? builder.Configuration["Catalog:BaseUrl"]
    ?? "http://catalog-api";

builder.Services.AddHttpClient(BasketDiscountPricingService.CatalogPricingHttpClientName, c =>
{
    c.BaseAddress = new Uri($"{catalogPricingBase.TrimEnd('/')}/");
});
builder.Services.AddScoped<BasketDiscountPricingService>();

builder.Services.AddMessageBroker(builder.Configuration);

builder.Services.AddHealthCheckServices("Basket.API", builder.Environment, builder.Configuration);

builder.Services.AddHealthChecks().AddRedis(redisConnection!);

builder.Services.AddExceptionHandler<CustomExceptionHandler>();

builder.Services.AddKeycloakBearerAuthentication(builder.Configuration);
builder.Services.AddKeycloakAuthorizationPolicies();

var app = builder.Build();

app.UseCorrelationId();

app.UseExceptionHandler(opt => { });

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthCheckEndpoints();
app.MapDefaultEndpoints();

app.MapCarter();

app.Run();
