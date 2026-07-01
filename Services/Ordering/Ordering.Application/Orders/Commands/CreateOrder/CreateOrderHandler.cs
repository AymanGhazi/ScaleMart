
namespace Ordering.Application.Orders.Commands.CreateOrder
{
    internal class CreateOrderHandler(IApplicationDbContext dbContext) : ICommandHandler<CreateOrderCommand, CreateOrderResult>
    {
        public async Task<CreateOrderResult> Handle(CreateOrderCommand command, CancellationToken cancellationToken)
        {
            await EnsureCustomerExistsAsync(command.Order, cancellationToken);

            var order = createNewOrder(command.Order);
            dbContext.Order.Add(order);

            await dbContext.SaveChangesAsync(cancellationToken);
            return new CreateOrderResult(order.Id.value);
        }

        /// <summary>
        /// Ensures <see cref="Order"/> FK <c>CustomerId</c> resolves: create-on-checkout mirrors registration API semantics.
        /// </summary>
        private async Task EnsureCustomerExistsAsync(OrderDto dto, CancellationToken cancellationToken)
        {
            var id = CustomerId.Of(dto.CustomerId);

            var exists = await dbContext.Customer
                .AsNoTracking()
                .AnyAsync(c => c.Id == id, cancellationToken);

            if (exists)
                return;

            var ship = dto.ShippingAddress;
            var name = $"{ship.FirstName} {ship.LastName}".Trim();
            if (string.IsNullOrWhiteSpace(name))
                name = dto.OrderName;

            var email = ship.EmailAddress?.Trim();
            if (string.IsNullOrWhiteSpace(email))
                email = $"{dto.CustomerId:N}@checkout.ordering.local";

            var emailTaken = await dbContext.Customer
                .AsNoTracking()
                .AnyAsync(c => c.Email == email && c.Id != id, cancellationToken);

            if (emailTaken)
                email = $"{dto.CustomerId:N}@checkout.ordering.local";

            var customer = Customer.Create(id, name, email);
            dbContext.Customer.Add(customer);
        }

        private Order createNewOrder(OrderDto OrderDto)
        {
            var shippingAddress = Address.Of(OrderDto.ShippingAddress.FirstName, OrderDto.ShippingAddress.LastName, OrderDto.ShippingAddress.EmailAddress, OrderDto.ShippingAddress.AddressLine, OrderDto.ShippingAddress.Country, OrderDto.ShippingAddress.State, OrderDto.ShippingAddress.ZipCode);
            var billingAddress = Address.Of(OrderDto.BillingAddress.FirstName, OrderDto.BillingAddress.LastName, OrderDto.BillingAddress.EmailAddress, OrderDto.BillingAddress.AddressLine, OrderDto.BillingAddress.Country, OrderDto.BillingAddress.State, OrderDto.BillingAddress.ZipCode);
            var payment = Payment.Of(OrderDto.Payment.CardName, OrderDto.Payment.CardNumber, OrderDto.Payment.Expiration, OrderDto.Payment.Cvv, OrderDto.Payment.PaymentMethod);

            var newOrder = Order.Create(
                orderId: OrderId.Of(OrderDto.Id),
                customerId: CustomerId.Of(OrderDto.CustomerId),
                orderName: OrderName.Of(OrderDto.OrderName),
                shippingAddress: shippingAddress,
                billingAddress: billingAddress,
                payment: payment
            );

            // Hydrate aggregate with the items from the DTO; without this every persisted order
            // had zero line items and Order.TotalPrice computed to 0.
            foreach (var item in OrderDto.OrderItems)
            {
                newOrder.Add(ProductId.Of(item.ProductId), item.Quantity, item.Price);
            }

            return newOrder;
        }
    }
    
}
