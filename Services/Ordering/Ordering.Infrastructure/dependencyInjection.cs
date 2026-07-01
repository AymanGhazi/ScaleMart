
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Ordering.Application.Data;

namespace Ordering.Infrastructure
{
    public static class dependencyInjection
    {
        public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
            services.AddScoped<ISaveChangesInterceptor, DispatchDomainEventsInterceptor>();

            var rawConnectionString = configuration.GetConnectionString("OrderDb")
                ?? configuration.GetConnectionString("Database")
                ?? throw new InvalidOperationException(
                    "SQL Server connection not configured: use Aspire WithReference(OrderDb) or set ConnectionStrings:OrderDb.");

            // SQL Server takes ~30-60s to boot in a fresh container; EF's default 15s connect
            // timeout causes "transient failure" during cold start. Bump it and rely on
            // EnableRetryOnFailure for runtime resilience and migration retries.
            var connectionString = new SqlConnectionStringBuilder(rawConnectionString)
            {
                ConnectTimeout = 60,
                CommandTimeout = 120,
                TrustServerCertificate = true,
            }.ToString();

            services.AddDbContext<ApplicationDbContext>((sp, options) =>
            {
                options.AddInterceptors(sp.GetServices<ISaveChangesInterceptor>());
                options.UseSqlServer(connectionString, sql =>
                {
                    sql.EnableRetryOnFailure(
                        maxRetryCount: 10,
                        maxRetryDelay: TimeSpan.FromSeconds(15),
                        errorNumbersToAdd: new[] { 18456 });
                    sql.CommandTimeout(120);
                });
            });

            services.AddScoped<IApplicationDbContext, ApplicationDbContext>();
            return services;
        }
    }
}
