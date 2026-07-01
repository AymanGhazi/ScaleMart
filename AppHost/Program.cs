using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Projects;

// .NET Aspire orchestrates all APIs, infrastructure, and the web app via AddProject / WithReference.
// Connection strings and service URLs are produced by Aspire (no hosts/ports/cluster addresses here).
//
// Topology nesting:
//   Postgres/SQL *database* resources already parent to their server (IResourceWithParent). If we
//   hide the server row, the dashboard often shows the DB at the root. Nest the *server* under the
//   consuming API instead so the tree is: api → postgres|sqlserver → database (and Qdrant/Redis
//   stay direct children of the API). Shared resources (messagebroker, parameters) stay top-level.

var builder = DistributedApplication.CreateBuilder(args);

// === Parameters (sourced from AppHost appsettings.json "Parameters" or env) ===
var postgresPassword = builder.AddParameter("postgres-password", secret: true);
var sqlPassword = builder.AddParameter("sql-password", secret: true);
var rabbitUser = builder.AddParameter("rabbit-user");
var rabbitPassword = builder.AddParameter("rabbit-password", secret: true);

// === Infrastructure ===
// Persistence model (per resource):
//   * Named Docker volume via WithDataVolume("scalemart-<svc>-data") -> survives container recreation.
//   * ContainerLifetime.Persistent -> Aspire reuses the same container across `dotnet run` instead
//     of creating a fresh one each launch, so data + bootstrap state are stable.
// Together these guarantee that catalog/basket/order/queue/cache/vector data is intact every time
// the AppHost is restarted from the IDE or CLI.
//
// POSTGRES_DB tells Postgres' initdb to create the logical database on FIRST boot of the volume.
// Aspire AddDatabase() only registers the name + injects the connection string; it does not CREATE
// the DB inside the server. Without POSTGRES_DB on first boot, Marten/EF gets
// "3D000: database \"catalogdb\" does not exist" until the volume is wiped.
var catalogPg = builder.AddPostgres("catalog-postgres", password: postgresPassword)
    .WithEnvironment("POSTGRES_DB", "catalogdb")
    .WithDataVolume("scalemart-catalog-postgres-data")
    .WithLifetime(ContainerLifetime.Persistent);
var catalogDatabase = catalogPg.AddDatabase("catalogdb");

var basketPg = builder.AddPostgres("basket-postgres", password: postgresPassword)
    .WithEnvironment("POSTGRES_DB", "basketdb")
    .WithDataVolume("scalemart-basket-postgres-data")
    .WithLifetime(ContainerLifetime.Persistent);
var basketDatabase = basketPg.AddDatabase("basketdb");

// Aspire 9.x runs a "CREATE DATABASE [OrderDb]" script for AddDatabase against SQL Server on
// every startup. With a persistent (or already-initialized) container that throws
// "Database 'OrderDb' already exists. Choose a different database name." Override with an
// idempotent script so the create is a no-op when the DB is already there.
var sql = builder.AddSqlServer("order-sql", password: sqlPassword)
    .WithDataVolume("scalemart-order-sql-data")
    .WithLifetime(ContainerLifetime.Persistent);
var orderDatabase = sql.AddDatabase("OrderDb")
    .WithCreationScript("IF DB_ID(N'OrderDb') IS NULL CREATE DATABASE [OrderDb];");

var redis = builder.AddRedis("redis")
    .WithDataVolume("scalemart-redis-data")
    .WithLifetime(ContainerLifetime.Persistent);

// Management UI on fixed host port 15672 (not proxied — SPA works reliably). Dashboard shows explicit loopback URL + hash route.
var rabbit = builder.AddRabbitMQ("messagebroker", userName: rabbitUser, password: rabbitPassword)
    .WithDataVolume("scalemart-rabbitmq-data")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithManagementPlugin(port: 15672)
    .WithEndpoint("management", e => e.IsProxied = false, createIfNotExists: false)
    .WithUrlForEndpoint("management", _ => new ResourceUrlAnnotation
    {
        Url = "http://127.0.0.1:15672/#/",
        DisplayText = "RabbitMQ dashboard"
    });

var vectordb = builder.AddQdrant("vectordb")
    .WithDataVolume("scalemart-qdrant-data")
    .WithLifetime(ContainerLifetime.Persistent);

// === Optional config: GitHub Models token from user-secrets / env, endpoint & model from JSON ===
var gitHubModels = builder.Configuration.GetSection("GitHubModels");

// === Projects ===
// Each project gets a distinctive Filled FluentUI icon so APIs visually pop in the
// dashboard table and graph against the muted infrastructure (database, cache, queue).
// Aspire 9.5.x has a known bug (microsoft/aspire#12100) where custom icons sometimes
// fall back to defaults in graph view; once patched the icons render in both views.
var discountGrpc = builder.AddProject<Projects.Discount_Grpc>("discount-grpc")
    .WithIconName("Tag", IconVariant.Filled);

// Startup order: each API waits until referenced infra / downstream projects report Running,
// so apps do not race connections against databases, caches, brokers, or peer services.
var catalogApi = builder.AddProject<Projects.catalog_API>("catalog-api")
    .WithReference(catalogDatabase)
    .WithReference(vectordb)
    .WithReference(discountGrpc)
    .WaitFor(catalogDatabase)
    .WaitFor(vectordb)
    .WaitFor(discountGrpc)
    .WithIconName("BoxMultiple", IconVariant.Filled)
    .WithEnvironment("GitHubModels__Token", gitHubModels["Token"] ?? string.Empty)
    .WithEnvironment("GitHubModels__Endpoint", gitHubModels["Endpoint"] ?? string.Empty)
    .WithEnvironment("GitHubModels__Model", gitHubModels["Model"] ?? string.Empty)
    .WithEnvironment("GitHubModels__EmbeddingModel", gitHubModels["EmbeddingModel"] ?? string.Empty);


var basketApi = builder.AddProject<Projects.Basket_API>("basket-api")
    .WithReference(basketDatabase)
    .WithReference(redis)
    .WithReference(rabbit)
    .WithReference(discountGrpc)
    .WaitFor(basketDatabase)
    .WaitFor(redis)
    .WaitFor(rabbit)
    .WaitFor(discountGrpc)
    .WithIconName("ShoppingBag", IconVariant.Filled);

var orderingApi = builder.AddProject<Projects.Ordering_API>("ordering-api")
    .WithReference(orderDatabase)
    .WithReference(rabbit)
    .WaitFor(orderDatabase)
    .WaitFor(rabbit)
    .WithEnvironment("FeatureManagement__OrderFullfilment", "true")
    .WithIconName("Receipt", IconVariant.Filled);

// Management.API has no datastore of its own; it forwards everything to Keycloak Admin REST API.
// Authority + admin client credentials are supplied via configuration (user-secrets / env).
var managementApi = builder.AddProject<Projects.Management_API>("management-api")
    .WithReference(orderingApi)
    .WaitFor(orderingApi)
    .WithIconName("Person", IconVariant.Filled);

var yarp = builder.AddProject<Projects.YarpApiGateway>("yarp-api-gateway")
    .WithReference(catalogApi)
    .WithReference(basketApi)
    .WithReference(orderingApi)
    .WithReference(managementApi)
    .WaitFor(catalogApi)
    .WaitFor(basketApi)
    .WaitFor(orderingApi)
    .WaitFor(managementApi)
    .WithIconName("Globe", IconVariant.Filled);

var shoppingWeb = builder.AddProject<Projects.Shopping_Web>("shopping-web")
    .WithReference(yarp)
    .WithReference(discountGrpc)
    .WaitFor(yarp)
    .WaitFor(discountGrpc)
    .WithIconName("Storefront", IconVariant.Filled);

// === Dashboard topology nesting ===

vectordb.WithParentRelationship(catalogApi);
catalogPg.WithParentRelationship(catalogApi);
basketPg.WithParentRelationship(basketApi);
sql.WithParentRelationship(orderingApi);
redis.WithParentRelationship(basketApi);

builder.Eventing.Subscribe<BeforeStartEvent>(async (e, ct) =>
{
    var notifications = e.Services.GetRequiredService<ResourceNotificationService>();

    foreach (var parameter in e.Model.Resources.OfType<ParameterResource>())
        await notifications.PublishUpdateAsync(parameter, s => s with { IsHidden = true });
});

builder.Build().Run();
