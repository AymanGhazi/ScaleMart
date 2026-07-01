using catalog.API.Products.Get;
using System.Linq;

namespace catalog.API.Products.GetByCategory
{
    public record GetProductByCategory(string category) : IQuery<GetProductsByCategoryResult>;
    public class GetProductByCategoryValidator : AbstractValidator<GetProductByCategory>
    {
        public GetProductByCategoryValidator()
        {
            RuleFor(x => x.category).NotEmpty().WithMessage(" category is Required");
        }
    }
    public record GetProductsByCategoryResult(IEnumerable<Product> Products);

    public class GetProductByCategoryHandler(IDocumentSession session)
        : IQueryHandler<GetProductByCategory, GetProductsByCategoryResult>
    {
        public async Task<GetProductsByCategoryResult> Handle(GetProductByCategory request, CancellationToken cancellationToken)
        {
            var res = await session.Query<Product>()
                               .Where(x => x.Category.Contains(request.category))
                               .ToListAsync();
            return new GetProductsByCategoryResult(res);

        }
    }
}
