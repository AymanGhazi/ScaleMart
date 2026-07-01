namespace Ordering.Application.Customers.Commands.CreateCustomer;

internal sealed class CreateCustomerHandler(IApplicationDbContext dbContext)
    : ICommandHandler<CreateCustomerCommand, CreateCustomerResult>
{
    public async Task<CreateCustomerResult> Handle(CreateCustomerCommand command, CancellationToken cancellationToken)
    {
        var id = CustomerId.Of(command.CustomerId);

        var existingById = await dbContext.Customer
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (existingById is not null)
            return new CreateCustomerResult(existingById.Id.Value, Created: false);

        // Compare CustomerId to CustomerId — EF translates via HasConversion on Id.
        // Do not use c.Id.Value here; that member access is not translatable to SQL.
        var emailTaken = await dbContext.Customer
            .AsNoTracking()
            .AnyAsync(c => c.Email == command.Email && c.Id != id, cancellationToken);

        if (emailTaken)
            throw new ArgumentException($"Email '{command.Email}' is already registered.");

        var customer = Customer.Create(id, command.Name, command.Email);
        dbContext.Customer.Add(customer);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new CreateCustomerResult(customer.Id.Value, Created: true);
    }
}
