using BuildingBlocks.Keycloak;
using Ordering.Application.Orders.Query.GetOrderByNameQuery;

namespace Ordering.API.Endpoints
{
    public record GetOrderByNameRequest(string Name);
    public record GetOrderByNameResponse(IEnumerable<OrderDto> Orders);

    public class GetOrdersByName : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapGet("/orders/{orderName}", async (string orderName, ISender sender) =>
            {
                var result = await sender.Send(new GetOrderByNameQuery(orderName));
                var response = result.Adapt<GetOrderByNameResponse>();
                return Results.Ok(response);
            })
            .RequireAuthorization(KeycloakPolicies.RequireAdmin)
            .WithName("GetOrderByName")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Get Order By Name")
            .WithDescription("Get an existing order By Name.")
            .WithTags("Orders");
        }
    }
}
