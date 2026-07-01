using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("fixed", limiterOptions =>
    {
        limiterOptions.PermitLimit = 5;
        limiterOptions.Window = TimeSpan.FromSeconds(10);
    });
});

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseCorrelationId();

app.UseForwardedHeaders();

app.UseRateLimiter();

// Development-only probe: confirms whether the inbound request carries an Authorization header.
// Never logs the raw token; only scheme + length + last-4 chars. Off in production.
if (app.Environment.IsDevelopment())
{
    app.Use(async (ctx, next) =>
    {
        var log = ctx.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("Yarp.AuthHeaderProbe");
        var raw = ctx.Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(raw))
        {
            log.LogInformation("YARP IN  {Method} {Path}: no Authorization header.",
                ctx.Request.Method, ctx.Request.Path);
        }
        else
        {
            var parts = raw.Split(' ', 2);
            var scheme = parts.Length > 0 ? parts[0] : "";
            var token  = parts.Length > 1 ? parts[1] : "";
            var last4  = token.Length >= 4 ? token[^4..] : token;
            log.LogInformation(
                "YARP IN  {Method} {Path}: Authorization scheme={Scheme} len={Len} last4=…{Last4}.",
                ctx.Request.Method, ctx.Request.Path, scheme, token.Length, last4);
        }
        await next();
    });
}

app.MapHealthChecks("/health");

app.MapDefaultEndpoints();

app.MapReverseProxy();

app.Run();
