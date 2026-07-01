namespace Management.API.Infrastructure.Ordering;

public interface IOrderingCustomerRegistrationClient
{
    /// <summary>
    /// Mirrors the customer into Ordering.API. Returns false on transport or non-success HTTP without throwing.
    /// </summary>
    Task<bool> TryCreateCustomerAsync(Guid customerId, string name, string email, CancellationToken cancellationToken);
}
