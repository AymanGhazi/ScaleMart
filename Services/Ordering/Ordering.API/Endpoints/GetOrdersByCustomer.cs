using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BuildingBlocks.Keycloak;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ordering.Application.Orders.Query.GetOrdersByCustomer;

namespace Ordering.API.Endpoints;

public record GetOrderByCustomerRequest(Guid Id);
public record GetOrderByCustomerResponse(IEnumerable<OrderDto> Orders);

/// <summary>
/// GET /orders/customer/{customerId}
///
/// Authorization:
///   - <see cref="KeycloakPolicies.RequireCustomerOrAdmin"/> — JWT must validate; roles are mapped from Keycloak
///     <c>realm_access</c> / <c>resource_access</c> into <see cref="ClaimTypes.Role"/> by
///     <see cref="KeycloakClaimsMapping"/> during JwtBearer <c>OnTokenValidated</c>.
/// Endpoint filter (<see cref="CustomerOwnershipFilter"/>):
///   - <see cref="Roles.Admin"/>: any customer id.
///   - <see cref="Roles.Customer"/>: only when route <c>customerId</c> equals JWT <c>sub</c>.
/// </summary>
public class GetOrdersByCustomer : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/orders/customer/{customerId:guid}", async (Guid customerId, ISender sender) =>
            {
                var result = await sender.Send(new GetOrdersbyCustomerQuery(customerId));
                var response = result.Adapt<GetOrderByCustomerResponse>();
                return Results.Ok(response);
            })
            .RequireAuthorization(KeycloakPolicies.RequireCustomerOrAdmin)
            .AddEndpointFilter(CustomerOwnershipFilter.InvokeAsync)
            .WithName("GetOrdersByCustomer")
            .Produces<GetOrderByCustomerResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .WithSummary("Get orders by customer")
            .WithDescription(
                "Returns orders for the given customerId. " +
                "Customers may only request their own id; admins may request any id.")
            .WithTags("Orders");
    }
}

/// <summary>
/// Endpoint filter that enforces customer-owns-data for <c>GET /orders/customer/{customerId}</c>.
/// Admins bypass the ownership check entirely.
/// </summary>
internal static class CustomerOwnershipFilter
{
    internal static async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext ctx,
        EndpointFilterDelegate next)
    {
        var user = ctx.HttpContext.User;

        // RequireCustomerOrAdmin should already guarantee one of these roles; this keeps behaviour explicit for auditing.
        if (user.IsInRole(Roles.Admin))
            return await next(ctx);

        if (!user.IsInRole(Roles.Customer))
        {
            LogRolesDiagnostic(ctx, missingCustomerOrAdmin: true);
            return Results.Forbid();
        }

        // Parse the route value (already validated by :guid constraint).
        if (!ctx.HttpContext.Request.RouteValues.TryGetValue("customerId", out var rv)
            || !Guid.TryParse(rv?.ToString(), out var routeCustomerId))
        {
            return Results.BadRequest("Invalid or missing customerId.");
        }

        // Customer role → sub claim must match the requested customerId (same id used when mirroring Keycloak → Ordering).
        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
                  ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(sub, out var tokenUserId) || tokenUserId != routeCustomerId)
        {
            LogRolesDiagnostic(ctx, missingCustomerOrAdmin: false);
            return Results.Forbid();
        }

        return await next(ctx);
    }

    private static void LogRolesDiagnostic(EndpointFilterInvocationContext ctx, bool missingCustomerOrAdmin)
    {
        var factory = ctx.HttpContext.RequestServices.GetService<ILoggerFactory>();
        var log = factory?.CreateLogger("Ordering.CustomerOwnership");
        var roles = ctx.HttpContext.User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray();
        if (missingCustomerOrAdmin)
            log?.LogWarning(
                "GET orders/customer denied: user lacks both {Admin} and {Customer}. Mapped roles: [{Roles}].",
                Roles.Admin, Roles.Customer, string.Join(", ", roles));
        else
            log?.LogWarning(
                "GET orders/customer forbidden: JWT sub does not match route customerId. Mapped roles: [{Roles}].",
                string.Join(", ", roles));
    }
}
