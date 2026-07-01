
namespace catalog.API.Products.GetById
{
    public record GetProductResponse(Product Product);
    public class GetProductByIdEndPoint : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapGet("/products/{id}",async (Guid id,ISender sender) =>
            {
                var product = await sender.Send(new GetProductByIdQuery(id));
                var res = product.Adapt<GetProductResponse>();
                return Results.Ok(res);
            }).WithName("Get Product By Id")
                .Produces<GetProductResponse>(StatusCodes.Status200OK)
                .ProducesProblem(StatusCodes.Status400BadRequest)
                .WithSummary("Get Product By Id")
                .WithDescription("Get Product By Id");
        }
    }
}
