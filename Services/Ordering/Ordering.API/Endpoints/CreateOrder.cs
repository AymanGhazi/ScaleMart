using BuildingBlocks.Keycloak;
using Ordering.Application.Orders.Commands.CreateOrder;

namespace Ordering.API.Endpoints
{
    public record CreateOrderRequest(OrderDto order);
    public record CreateOrderResponse(Guid Id);

    public class CreateOrder : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
           app.MapPost("/orders", async (CreateOrderRequest request, ISender sender) =>
            {

                CreateOrderResult result = await sender.Send(new CreateOrderCommand(request.order));

                var response = result.Adapt<CreateOrderResponse>();

                return Results.Created($"/orders/{response.Id}", response);

            })
            .RequireAuthorization(KeycloakPolicies.RequireCustomerOrAdmin)
            .WithName("CreateOrder")
            .Produces<CreateOrderResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .WithSummary("Create order")
            .WithDescription("Creates a new order.")
            .WithTags("Orders");
        }
    }
}
