using BuildingBlocks.Keycloak;
using BuildingBlocks.Pagination;
using Ordering.Application.Orders.Query.GetOrders;

namespace Ordering.API.Endpoints
{
    public record GetOrdersRequest(PaginationRequest PaginationRequest);
    public record GetOrdersResponse(PaginationResult<OrderDto> Orders);

    public class GetOrders : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
           app.MapGet("/orders", async ([AsParameters]PaginationRequest paginationRequest, ISender sender) =>
            {
                var result = await sender.Send(new GetOrdersQuery(paginationRequest));
                var response = result.Adapt<GetOrdersResponse>();
                return Results.Ok(response);
            })
            .WithName("GetOrders")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .WithSummary("Get Orders")
            .WithDescription("Get a paginated list of orders.")
            .WithTags("Orders")
            .RequireAuthorization(KeycloakPolicies.RequireAdmin);
        }
    }
}
