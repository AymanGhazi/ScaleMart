

namespace catalog.API.Products.GetById 
{
    public record GetProductByIdQuery(Guid? Id = null) : IQuery<GetProductByIdResult>;
    public class GetProductByIdQueryValidator : AbstractValidator<GetProductByIdQuery>
    {
        public GetProductByIdQueryValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage(" Id is Required");
        }
    }
    public record GetProductByIdResult(Product Product) : IQuery<GetProductByIdResult>;


    public class GetProductByIdHandler(IDocumentSession session) :
        IQueryHandler<GetProductByIdQuery, GetProductByIdResult>
    {
        public async Task<GetProductByIdResult> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
        {
            var res = await session.LoadAsync<Product>(request.Id);
            if (res is null)
            {
                throw new ProductNotFoundException(request.Id.Value);
            }else
                return new GetProductByIdResult(res);
        }
    }
}
