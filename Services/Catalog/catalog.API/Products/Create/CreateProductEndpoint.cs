namespace catalog.API.Products.Create;

public record CreateProductRequest(string Name, List<string> Category, string Description, string ImageFile, decimal Price);
public record CreateProductResponse(Guid Id);

public class CreateProductEndpoint : ICarterModule
{

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/Products", async (CreateProductRequest request, ISender sender) =>
        {
            var command = request.Adapt<CreatProductCommand>();

            var result = await sender.Send(command);

            var response = result.Adapt<CreateProductResponse>();

            return Results.Created($"/Products/{response.Id}", response);

        })
        .RequireAuthorization(BuildingBlocks.Keycloak.KeycloakPolicies.RequireAdmin)
        .WithName("CreateProduct")
        .Produces<CreateProductResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .WithSummary("Create product")
        .WithDescription("Create a new product in the catalog");

    }
}
