

namespace catalog.API.Products.update
{
    public record UpdateProductRequest(Guid Id, string Name, List<string> Category, string Description, string ImageFile, decimal Price);
    public record UpdateProductResponse(bool isSuccess);
    public class UpdateProductEndPoint : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapPut("/products", async (UpdateProductRequest request, ISender sender) =>
            {
                var command = request.Adapt<UpdateProductCommand>();
                UpdateProductResult? res = await sender.Send(command);
                var result = res.Adapt<UpdateProductResponse>();
                return Results.Ok(result);
            }).RequireAuthorization(BuildingBlocks.Keycloak.KeycloakPolicies.RequireAdmin)
                .WithName("Update Product")
                .Produces<UpdateProductResponse>(StatusCodes.Status200OK)
                .ProducesProblem(StatusCodes.Status400BadRequest)
                .WithSummary("Update Product")
                .WithDescription("Update Product");
        }
    }
}
