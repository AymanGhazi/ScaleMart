using BuildingBlocks.Keycloak;
using Ordering.Application.Orders.Commands.DeleteOrder;

namespace Ordering.API.Endpoints
{
    public record DeleteOrderRequest(Guid Id);
    public record DeleteOrderResponse(bool IsSuccess);
    public class DeleteOrder : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapDelete("/orders/{id}", async (Guid id, ISender sender) =>
            {
                var command = new DeleteOrderCommand(id);
                var  result = await sender.Send(command);
                DeleteOrderResponse? response = result.Adapt<DeleteOrderResponse>();
                if (response.IsSuccess)
                {
                    return Results.Ok(response);
                }
                else
                {
                    return Results.Problem($"Failed to delete order with Id {id}", statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .RequireAuthorization(KeycloakPolicies.RequireAdmin)
            .WithName("DeleteOrder")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Delete order")
            .WithDescription("Delete an existing order.")
            .WithTags("Orders");
        }
    }
}
