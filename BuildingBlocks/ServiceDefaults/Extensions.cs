using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.ServiceDiscovery;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace ServiceDefaults;

/// <summary>
/// Aspire-aligned defaults: OpenTelemetry (logs+metrics+traces -> OTLP),
/// service discovery, HTTP resilience, health probes.
/// Mirrors the canonical .NET Aspire 8.2 ServiceDefaults template.
/// </summary>
public static class Extensions
{
    private const string CorrelationHeader = "X-Correlation-Id";

    public static IHostApplicationBuilder AddServiceDefaults(this IHostApplicationBuilder builder)
    {
        builder.ConfigureOpenTelemetry();
        builder.AddDefaultHealthChecks();

        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler(options =>
            {
                // ── Timeouts ─────────────────────────────────────────────────────────
                // Defaults (10s/30s) are too aggressive for backend services that may
                // experience cold-start latency (Keycloak, EF Core warmup, etc.) and
                // they surface as "The operation was cancelled" mid-flight.
                options.AttemptTimeout.Timeout      = TimeSpan.FromSeconds(90);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(120);
                // CircuitBreaker.SamplingDuration must be at least 2x AttemptTimeout.
                options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(180);

                // ── Retry policy ─────────────────────────────────────────────────────
                // Only retry when we receive an explicit transient HTTP response from the server
                // (408 Request Timeout, 429 Too Many Requests, 5xx Server Error).
                //
                // Critically, do NOT retry on exceptions (OperationCanceledException, HttpRequestException,
                // TimeoutException, socket errors). When an exception occurs during a POST/PUT/DELETE,
                // the server may have already processed the request; retrying would cause duplicates
                // (e.g. double user registration, double checkout). The exception path means we cannot
                // be sure whether the server received the request or not.
                options.Retry.ShouldHandle = args =>
                {
                    if (args.Outcome.Exception is not null)
                        return ValueTask.FromResult(false);

                    var status = args.Outcome.Result?.StatusCode;
                    var isTransient = status is
                        System.Net.HttpStatusCode.RequestTimeout or        // 408
                        System.Net.HttpStatusCode.TooManyRequests or       // 429
                        System.Net.HttpStatusCode.InternalServerError or   // 500
                        System.Net.HttpStatusCode.BadGateway or            // 502
                        System.Net.HttpStatusCode.ServiceUnavailable or    // 503
                        System.Net.HttpStatusCode.GatewayTimeout;          // 504
                    return ValueTask.FromResult(isTransient);
                };
            });
            http.AddServiceDiscovery();
        });

        return builder;
    }

    public static IHostApplicationBuilder ConfigureOpenTelemetry(this IHostApplicationBuilder builder)
    {
        // 1) Pipe ILogger<T> -> OpenTelemetry. Without this the Aspire Dashboard "Logs" tab is empty,
        //    because Services.AddOpenTelemetry().WithLogging() alone does NOT subscribe to
        //    Microsoft.Extensions.Logging output.
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
            logging.ParseStateValues = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    // Built-in meters that drive the Aspire Dashboard graph widgets.
                    .AddMeter("Microsoft.AspNetCore.Hosting")
                    .AddMeter("Microsoft.AspNetCore.Server.Kestrel")
                    .AddMeter("Microsoft.AspNetCore.Routing")
                    .AddMeter("Microsoft.AspNetCore.Diagnostics")
                    .AddMeter("Microsoft.AspNetCore.RateLimiting")
                    .AddMeter("System.Net.Http")
                    .AddMeter("System.Net.NameResolution")
                    // Application-defined meters (any Meter created with this name flows through).
                    .AddMeter(builder.Environment.ApplicationName);
            })
            .WithTracing(tracing =>
            {
                // Always-on sampler so every request is visible in the dashboard during dev.
                if (builder.Environment.IsDevelopment())
                    tracing.SetSampler(new AlwaysOnSampler());

                tracing
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        options.Filter = ctx =>
                            !string.Equals(ctx.Request.Path.Value, "/health", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(ctx.Request.Path.Value, "/alive", StringComparison.OrdinalIgnoreCase);
                        options.RecordException = true;
                    })
                    .AddHttpClientInstrumentation(options =>
                    {
                        options.RecordException = true;
                    })
                    .AddGrpcClientInstrumentation()
                    // Activity sources emitted by common .NET libraries; safe to add even
                    // if the library is absent (no spans simply produced).
                    .AddSource("Npgsql")
                    .AddSource("Microsoft.EntityFrameworkCore")
                    .AddSource("MassTransit")
                    .AddSource("Yarp.ReverseProxy")
                    // App-defined ActivitySources keyed off the assembly name.
                    .AddSource(builder.Environment.ApplicationName);
            });

        return builder.AddOpenTelemetryExporters();
    }

    /// <summary>
    /// Wire OTLP exporter for logs+metrics+traces when an endpoint is provided
    /// (Aspire AppHost injects OTEL_EXPORTER_OTLP_ENDPOINT/PROTOCOL/HEADERS automatically).
    /// </summary>
    private static IHostApplicationBuilder AddOpenTelemetryExporters(this IHostApplicationBuilder builder)
    {
        var hasOtlp = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
        if (hasOtlp)
        {
            // Single helper that wires logs+metrics+traces OTLP exporters from env vars.
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }

        return builder;
    }

    public static IHostApplicationBuilder AddDefaultHealthChecks(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        return builder;
    }

    /// <summary>
    /// Registers correlation ID propagation (W3C trace context + <see cref="CorrelationHeader"/>).
    /// Call early in the pipeline (before endpoints).
    /// </summary>
    public static WebApplication UseCorrelationId(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var header = context.Request.Headers[CorrelationHeader].FirstOrDefault();
            var correlationId = string.IsNullOrWhiteSpace(header)
                ? Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N")
                : header!;

            Activity.Current?.SetTag("correlation.id", correlationId);
            context.Response.Headers.TryAdd(CorrelationHeader, correlationId);
            await next(context).ConfigureAwait(false);
        });

        return app;
    }

    /// <summary>
    /// Liveness probe only. Map /health separately with dependency checks via each app's mapping.
    /// </summary>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        app.MapHealthChecks("/alive", new HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains("live")
        });

        return app;
    }
}
