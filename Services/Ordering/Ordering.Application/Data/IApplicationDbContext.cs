

namespace Ordering.Application.Data
{
    public interface IApplicationDbContext
    {
        DbSet<Customer>  Customer { get; }
        DbSet<Product> Product { get; }
        DbSet<Order> Order { get; }
        DbSet<OrderItem> OrderItem { get; }

        Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    }
}
