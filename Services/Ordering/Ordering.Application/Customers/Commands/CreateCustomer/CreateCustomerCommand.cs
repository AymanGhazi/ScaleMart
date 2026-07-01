namespace Ordering.Application.Customers.Commands.CreateCustomer;

public sealed record CreateCustomerCommand(Guid CustomerId, string Name, string Email) : ICommand<CreateCustomerResult>;

/// <param name="CustomerId">Logical id for the customer (aligned with Keycloak user id).</param>
/// <param name="Created">False when the row already existed (idempotent replay).</param>
public sealed record CreateCustomerResult(Guid CustomerId, bool Created);

public sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();

        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);

        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(255);
    }
}
