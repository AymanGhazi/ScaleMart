
using catalog.API.Products.Get;

namespace catalog.API.Products.Delete
{
    public record class DeleteProductCommand(Guid Id) : ICommand<DeleteProductResult>;
    public class DeleteProductCommandValidator : AbstractValidator<DeleteProductCommand>
    {
        public DeleteProductCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage(" ID is Required");
        }
    }
    public record class DeleteProductResult(bool isSuccess);
    public class DeleteProductHandler(IDocumentSession session ) : ICommandHandler<DeleteProductCommand, DeleteProductResult>
    {
        public async Task<DeleteProductResult> Handle(DeleteProductCommand request, CancellationToken cancellationToken)
        {
            var product = await session.LoadAsync<Product>(request.Id, cancellationToken);
            if (product is null)
            {
                throw new ProductNotFoundException(request.Id);
            }
                session.Delete(product);
            await session.SaveChangesAsync(cancellationToken);
            return new DeleteProductResult(true);

        }
    }
}
