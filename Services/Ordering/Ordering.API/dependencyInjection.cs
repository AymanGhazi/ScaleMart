using BuildingBlocks.Exceptions.handler;
using BuildingBlocks.HealthChecks;
using BuildingBlocks.Keycloak;
using ServiceDefaults;

namespace Ordering.API
{
    public static class dependencyInjection
    {
        public static IServiceCollection AddApiServices(this IServiceCollection services,IConfiguration configuration, IHostEnvironment environment)
        {
            services.AddCarter();
            services.AddExceptionHandler<CustomExceptionHandler>();

            services.AddKeycloakBearerAuthentication(configuration);
            services.AddKeycloakAuthorizationPolicies();

            var connectionString = configuration.GetConnectionString("Database")
                ?? configuration.GetConnectionString("OrderDb");

            services.AddHealthCheckServices("Order.API", environment, configuration);

            services.AddHealthChecks().AddSqlServer(connectionString!);

            return services;
        }
        public static WebApplication UseApiServices(this WebApplication app)
        {
            app.UseRegistrationApiKeyProtection(app.Configuration);

            app.UseAuthentication();
            app.UseAuthorization();

            // Opt-in: logs Authorization header presence, parsed JWT claims, and post-auth user state.
            // Gated by Keycloak:Api:LogJwtDiagnostics in appsettings; no-op when disabled.
            app.UseKeycloakJwtDiagnostics();

            app.MapHealthCheckEndpoints();
            app.MapDefaultEndpoints();
            app.MapCarter();

            return app;
        }
    }
}
