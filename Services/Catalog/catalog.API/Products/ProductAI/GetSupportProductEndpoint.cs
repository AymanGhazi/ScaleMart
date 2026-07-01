
using catalog.API.Products.Services;

namespace catalog.API.Products.GetById
{
    public record GetSupportProductResponse(string Response);
    public class GetSupportProductEndpoint : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapGet("/products/support/{query}",async (string query, ISender sender) =>
            {
                GetSupportProductResult? product = await sender.Send(new GetSupportProductQuery(query));
                var res = product.Adapt<GetSupportProductResponse>();
                return Results.Ok(res);
            }).WithName("Get Product Support ")
                .Produces<GetSupportProductResponse>(StatusCodes.Status200OK)
                .ProducesProblem(StatusCodes.Status400BadRequest)
                .WithSummary("Get Product Support")
                .WithDescription("Get Product Support");
        }
    }
}
