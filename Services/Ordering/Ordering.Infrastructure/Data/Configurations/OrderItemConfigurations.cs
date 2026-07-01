

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ordering.Domain.ValueObjects;

namespace Ordering.Infrastructure.Data.Configurations
{
    public class OrderItemConfigurations : IEntityTypeConfiguration<OrderItem>
    {
        public void Configure(EntityTypeBuilder<OrderItem> builder)
        {
            builder.HasKey(oi => oi.Id);
            builder.Property(OrderItemId => OrderItemId.Id)
                   .HasConversion(OrderItemId => OrderItemId.Value,
                                dbId => OrderItemId.Of(dbId));

            builder.Property(oi => oi.OrderId)
                .HasConversion(id => id.value, value => OrderId.Of(value));

            builder.Property(oi => oi.ProductId)
                .HasConversion(id => id.Value, value => ProductId.Of(value));

           builder.Property(oi => oi.Quantity).IsRequired();

           builder.Property(oi => oi.Price).IsRequired();

           builder.HasIndex(oi => oi.ProductId);

        }
    }
}
