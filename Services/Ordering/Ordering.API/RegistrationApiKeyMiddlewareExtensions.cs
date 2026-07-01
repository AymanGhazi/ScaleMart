namespace Ordering.API;

internal static class RegistrationApiKeyMiddlewareExtensions
{
    /// <summary>
    /// When <c>Registration:InternalApiKey</c> is set, POST /customers must send matching <c>X-Registration-Key</c>.
    /// Empty key skips validation (local dev).
    /// </summary>
    public static IApplicationBuilder UseRegistrationApiKeyProtection(this IApplicationBuilder app, IConfiguration configuration)
    {
        var expectedKey = configuration["Registration:InternalApiKey"];
        if (string.IsNullOrEmpty(expectedKey))
            return app;

        return app.Use(async (context, next) =>
        {
            if (HttpMethods.IsPost(context.Request.Method)
                && context.Request.Path.StartsWithSegments("/customers"))
            {
                if (!context.Request.Headers.TryGetValue("X-Registration-Key", out var provided)
                    || !string.Equals(provided.ToString(), expectedKey, StringComparison.Ordinal))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsync("Invalid registration API key.");
                    return;
                }
            }

            await next();
        });
    }
}
