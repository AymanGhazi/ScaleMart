using BuildingBlocks.Keycloak;
using Ordering.Application.Orders.Commands.UpdateOrder;

namespace Ordering.API.Endpoints
{
    public record updateOrderRequest(OrderDto Order);
    public record updateOrderResponse(bool IsSuccess);

    public class UpdateOrder : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
           app.MapPut("/orders", async (updateOrderRequest request, ISender sender) =>
            {
                var command = request.Adapt<UpdateOrderCommand>();
                var result = await sender.Send(command);
                var response = result.Adapt<updateOrderResponse>();
                if (response.IsSuccess)
                {
                    return Results.Ok(response);
                }
                else
                {
                    return Results.Problem($"Failed to update order with Id {request.Order.Id}", statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .RequireAuthorization(KeycloakPolicies.RequireAdmin)
            .WithName("UpdateOrder")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .WithSummary("Update order")
            .WithDescription("Updates an existing order.")
            .WithTags("Orders");
        }
    }
}
