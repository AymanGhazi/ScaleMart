using catalog.API.Models;

namespace catalog.API.Products.Search
{
    public record SearchProductsByQueryResponse(IReadOnlyList<Product> Products);

    public class SearchProductByQueryEndPoint : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapGet("/products/Search/{query}", async (string query, ISender sender) =>
            {
                var result = await sender.Send(new SearchProductByQuery(query));
                return Results.Ok(new SearchProductsByQueryResponse(result.products));
            }).WithName("Search Product By Query")
                .Produces<SearchProductsByQueryResponse>(StatusCodes.Status200OK)
                .ProducesProblem(StatusCodes.Status400BadRequest)
                .WithSummary("Search Product By Query")
                .WithDescription("Search Product By Query");
        }
    }
}
