
namespace catalog.API.Products.GetByCategory
{
    public record GetProductsByCategory(IEnumerable<Product> Products);

    public class GetProductByCategoryEndPoint() : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapGet("/products/category/{category}", async (string category , ISender sender) =>
            {
                var res = await sender.Send(new GetProductByCategory(category));
                var response = res.Adapt<GetProductsByCategory>();
                return Results.Ok(response);
            }).WithName("Get Product By Category")
                .Produces<GetProductsByCategory>(StatusCodes.Status200OK)
                .ProducesProblem(StatusCodes.Status400BadRequest)
                .WithSummary("Get Product By Category")
                .WithDescription("Get Product By Category");
        }
    }
}
