
using catalog.API.Products.Create;

namespace catalog.API.Products.update
{
    public record UpdateProductCommand(Guid Id, string Name, List<string> Category, string Description, string ImageFile, decimal Price)
        : ICommand<UpdateProductResult>;
    public class CUpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
    {
        public CUpdateProductCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage(" name is Required");
            RuleFor(x => x.Category).NotEmpty().WithMessage(" Category is Required");
            RuleFor(x => x.Description).NotEmpty().WithMessage(" Description is Required");
            RuleFor(x => x.ImageFile).NotEmpty().WithMessage(" ImageFile is Required");
            RuleFor(x => x.Price).GreaterThan(0).WithMessage(" Price must be greater than 0");

        }
    }
    public record UpdateProductResult(bool isSuccess);
    public class UpdateProductHandler(IDocumentSession session) : ICommandHandler<UpdateProductCommand, UpdateProductResult>
    {
        public async Task<UpdateProductResult> Handle(UpdateProductCommand command, CancellationToken cancellationToken)
        {
            var product = await session.LoadAsync<Product>(command.Id, cancellationToken);
            if (product is null)
                throw new ProductNotFoundException(command.Id);
            product.Name = command.Name;
            product.Category = command.Category;
            product.Description = command.Description;
            product.ImageFile = command.ImageFile;
            product.Price = command.Price;
            session.Update(product);
            await session.SaveChangesAsync(cancellationToken);
            return new UpdateProductResult(true);
        }
    }
}
