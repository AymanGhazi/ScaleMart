

namespace catalog.API.Products.Create;

public record CreatProductCommand(string Name, List<string> Category, string Description, string ImageFile, decimal Price) : ICommand<CreateProductResult>;
public record CreateProductResult(Guid Id);

public class CreateProductCommandValidator : AbstractValidator<CreatProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage(" name is Required");
        RuleFor(x => x.Category).NotEmpty().WithMessage(" Category is Required");
        RuleFor(x => x.Description).NotEmpty().WithMessage(" Description is Required");
        RuleFor(x => x.ImageFile).NotEmpty().WithMessage(" ImageFile is Required");
        RuleFor(x => x.Price).GreaterThan(0).WithMessage(" Price must be greater than 0");

    }
}
internal class CreateProductCommandHandler(IDocumentSession session)
     : ICommandHandler<CreatProductCommand, CreateProductResult>
{
    public async Task<CreateProductResult> Handle(CreatProductCommand command, CancellationToken cancellationToken)
    {

        var product = new Product
        {
            Name = command.Name,
            Category = command.Category,
            Description = command.Description,
            ImageFile = command.ImageFile,
            Price = command.Price
        };
        session.Store(product);
        await session.SaveChangesAsync(cancellationToken);

        return new CreateProductResult(product.Id);
    }
}
