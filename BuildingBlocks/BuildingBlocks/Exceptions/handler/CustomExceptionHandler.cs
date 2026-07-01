using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Hosting;
using FluentValidation;

namespace BuildingBlocks.Exceptions.handler
{
    public class CustomExceptionHandler(ILogger<CustomExceptionHandler> logger) : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
        {
            logger.LogError(exception, "An error occurred while processing the request: {exceptionMessage} , time {time}", exception.Message, DateTime.Now);

            var errorResponse = CreateErrorResponse(context, exception);

            context.Response.ContentType = "application/json";
            context.Response.StatusCode = errorResponse.Status;

            await context.Response.WriteAsync(JsonSerializer.Serialize(errorResponse, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }), cancellationToken);

            return true;
        }

        private static ErrorResponse CreateErrorResponse(HttpContext context, Exception exception) => GetExceptionHandler(exception)(exception, context);

        private static Func<Exception, HttpContext, ErrorResponse> GetExceptionHandler(Exception exception) =>
            exception switch
            {
                ValidationException validationEx => (ex, ctx) => CreateValidationErrorResponse(ctx, validationEx),
                ArgumentNullException => (ex, ctx) => CreateErrorResponse(ctx, ex, "Bad Request", HttpStatusCode.BadRequest, "Required parameter is missing"),
                ArgumentException => (ex, ctx) => CreateErrorResponse(ctx, ex, "Bad Request", HttpStatusCode.BadRequest, ex.Message),
                UnauthorizedAccessException => (ex, ctx) => CreateErrorResponse(ctx, ex, "Unauthorized", HttpStatusCode.Unauthorized, "Access denied"),
                NotImplementedException => (ex, ctx) => CreateErrorResponse(ctx, ex, "Not Implemented", HttpStatusCode.NotImplemented, "The requested functionality is not implemented"),
                NotFoundException => (ex, ctx) => CreateErrorResponse(ctx, ex, "Not Found", HttpStatusCode.NotFound, "The Resource is not found"),
                TimeoutException => (ex, ctx) => CreateErrorResponse(ctx, ex, "Request Timeout", HttpStatusCode.RequestTimeout, "The request timed out"),
                _ => (ex, ctx) => CreateDefaultErrorResponse(ex, ctx)
            };

        private static ErrorResponse CreateValidationErrorResponse(HttpContext context, ValidationException validationException) =>
            new()
            {
                Title = "Required Data in the request needed",
                Status = (int)HttpStatusCode.BadRequest,
                Detail = validationException.Errors.Select(e => e.ErrorMessage).Aggregate((a, b) => $"{a}, {b}"),
                Instance = context.Request.Path,
                CorrelationId = context.TraceIdentifier,
            };

        private static ErrorResponse CreateErrorResponse(HttpContext context, Exception exception, string title, HttpStatusCode status, string detail) =>
            new()
            {
                Title = exception.Message,
                Status = (int)status,
                Detail = detail,
                Instance = context.Request.Path,
                CorrelationId = context.TraceIdentifier,
            };

        private static ErrorResponse CreateDefaultErrorResponse(Exception exception, HttpContext context)
        {
            var environment = context.RequestServices.GetRequiredService<IWebHostEnvironment>();

            var error = new ErrorResponse()
            {
                Title = exception.Message,
                Status = (int)HttpStatusCode.InternalServerError,
                Detail = exception.StackTrace,
                Instance = context.Request.Path,
                CorrelationId = context.TraceIdentifier,
                Extensions ={
                        { "Exception", exception.GetType().Name },
                        { "StackTrace", exception.StackTrace ?? string.Empty },
                            }

            };
            if (exception is ValidationException validation)
                error.Extensions.Add("ValidationErrors", validation.Errors);
            return error;
        }
    }

    public record ErrorResponse
    {
        public string Title { get; init; } = string.Empty;
        public int Status { get; init; }
        public string? Detail { get; init; } = string.Empty;
        public string Instance { get; init; } = string.Empty;
        public DateTime Timestamp { get; init; } = DateTime.UtcNow;
        public string CorrelationId { get; init; } = string.Empty;
        public Dictionary<string, object> Extensions { get; init; } = new();


    }
}
