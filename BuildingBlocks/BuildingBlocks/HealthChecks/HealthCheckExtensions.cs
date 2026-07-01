using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BuildingBlocks.HealthChecks;

public static class HealthCheckExtensions
{
    /// <summary>
    /// Optional Aspire-style HealthChecks UI (aggregate dashboard). Off by default; enable only when
    /// <c>HealthChecks:PublicBaseUrl</c> is set (absolute URL of this service for UI polling).
    /// </summary>
    public static IServiceCollection AddHealthCheckServices(
        this IServiceCollection services,
        string serviceName,
        IHostEnvironment environment,
        IConfiguration configuration,
        int evaluationTimeInSeconds = 15,
        int maxHistoryEntries = 60,
        int maxActiveRequests = 1)
    {
        var enableUi = configuration.GetValue("HealthChecks:EnableDashboardUI", false);
        var publicBaseUrl = configuration["HealthChecks:PublicBaseUrl"];

        if (!environment.IsDevelopment() || !enableUi || string.IsNullOrWhiteSpace(publicBaseUrl))
            return services;

        var healthUrl = $"{publicBaseUrl.TrimEnd('/')}/health";

        services.AddHealthChecksUI(opt =>
        {
            opt.SetEvaluationTimeInSeconds(evaluationTimeInSeconds);
            opt.MaximumHistoryEntriesPerEndpoint(maxHistoryEntries);
            opt.SetApiMaxActiveRequests(maxActiveRequests);
            opt.AddHealthCheckEndpoint(serviceName, healthUrl);
        }).AddInMemoryStorage();

        return services;
    }

    public static WebApplication MapHealthCheckEndpoints(this WebApplication app)
    {
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
        });

        var env = app.Environment;
        var enableUi = app.Configuration.GetValue("HealthChecks:EnableDashboardUI", false);
        if (env.IsDevelopment() && enableUi && !string.IsNullOrWhiteSpace(app.Configuration["HealthChecks:PublicBaseUrl"]))
            app.MapHealthChecksUI(options => options.UIPath = "/health-ui");

        return app;
    }
}
