using BuildingBlocks.Keycloak;
using catalog.API.Configuration;
using Discount.Grpc;
using Npgsql;
using ServiceDefaults;

// gRPC over HTTP/2 without TLS; address from Aspire Services:discount-grpc:http:0 or GrpcSettings:DiscountUrl.
AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

// Aspire injects ConnectionStrings:catalogdb from WithReference(catalogdb); Database is optional override.
var rawConnectionString = builder.Configuration.GetConnectionString("catalogdb")
    ?? builder.Configuration.GetConnectionString("Database");
if (string.IsNullOrWhiteSpace(rawConnectionString))
    throw new InvalidOperationException("PostgreSQL connection not configured: use Aspire WithReference(catalogdb) or set ConnectionStrings:catalogdb.");

// Give Marten room for first-run schema build + seed; default 30s causes
// "PostgreSQL timed out while trying to read data" on cold start.
var connectionString = new NpgsqlConnectionStringBuilder(rawConnectionString)
{
    Timeout = 30,
    CommandTimeout = 300,
    KeepAlive = 30,
}.ToString();
var assembly = typeof(Program).Assembly;

builder.Services.AddMediatR(config =>
{
    config.RegisterServicesFromAssembly(assembly);
    config.AddOpenBehavior(typeof(ValidationBehavior<,>));
    config.AddOpenBehavior(typeof(LoggingBehavior<,>));
});

builder.Services.AddValidatorsFromAssembly(assembly);

MappingConfig.Register();

builder.Services.Configure<StorefrontOptions>(
    builder.Configuration.GetSection(StorefrontOptions.SectionName));

builder.Services.AddAIServices(builder.Configuration);

var discountUrl = builder.Configuration["Services:discount-grpc:http:0"]
    ?? builder.Configuration["GrpcSettings:DiscountUrl"];

if (!string.IsNullOrWhiteSpace(discountUrl))
{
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
}

builder.AddQdrantClient("vectordb");
builder.Services.AddQdrantCollection<Guid, ProductVector>("product-vectors");


builder.Services.AddMarten(opts =>
{
    opts.Connection(connectionString!);
}).UseLightweightSessions();

if (builder.Environment.IsDevelopment())
    builder.Services.InitializeMartenWith<CatalogIntialData>();

builder.Services.AddExceptionHandler<CustomExceptionHandler>();

builder.Services.AddKeycloakBearerAuthentication(builder.Configuration);
builder.Services.AddKeycloakAuthorizationPolicies();

builder.Services.AddCarter();

builder.Services.AddHealthCheckServices("Catalog.API", builder.Environment, builder.Configuration);

builder.Services.AddHealthChecks().AddNpgSql(connectionString!);

var app = builder.Build();

app.UseCorrelationId();

app.UseExceptionHandler(opt => { });

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthCheckEndpoints();
app.MapDefaultEndpoints();

app.MapCarter();

app.Run();
