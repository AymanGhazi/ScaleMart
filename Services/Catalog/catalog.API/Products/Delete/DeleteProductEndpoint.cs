
using catalog.API.Products.Get;

namespace catalog.API.Products.Delete
{
    public record class DeleteProductResponse(bool isSuccess);

    public class DeleteProductEndpoint : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapDelete("/products/{id}", async (Guid Id, ISender sender) =>
            {
                var req = await sender.Send(new DeleteProductCommand(Id));
                var response = req.Adapt<DeleteProductResponse>();
                return Results.Ok(response);
            }).RequireAuthorization(BuildingBlocks.Keycloak.KeycloakPolicies.RequireAdmin)
                .WithName("Delete Product")
                .Produces<DeleteProductResponse>(StatusCodes.Status200OK)
                .ProducesProblem(StatusCodes.Status400BadRequest)
                .WithSummary("Delete Product")
                .WithDescription("Delete Product");
        }
    }
}
