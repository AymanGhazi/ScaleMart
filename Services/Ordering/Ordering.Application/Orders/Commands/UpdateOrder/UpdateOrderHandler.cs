
namespace Ordering.Application.Orders.Commands.UpdateOrder
{
    public class UpdateOrderHandler(IApplicationDbContext dbContext) : ICommandHandler<UpdateOrderCommand, UpdateOrderResult>
    {
        public async Task<UpdateOrderResult> Handle(UpdateOrderCommand command, CancellationToken cancellationToken)
        {
            var orderId = OrderId.Of(command.order.Id);
            Order? order = await dbContext.Order
                 .FindAsync([orderId], cancellationToken);
            //save Order
            if (order is null)
            {
                throw new OrderNotFoundException(command.order.Id);
            }

            updateOrderWithNewValues(order, command.order);

            dbContext.Order.Update(order);

            await dbContext.SaveChangesAsync(cancellationToken);

            return new UpdateOrderResult(true);
        }
        public void updateOrderWithNewValues(Order order, OrderDto orderDto)
        {
            var shippingAddress = Address.Of(orderDto.ShippingAddress.FirstName, orderDto.ShippingAddress.LastName, orderDto.ShippingAddress.EmailAddress, orderDto.ShippingAddress.AddressLine, orderDto.ShippingAddress.Country, orderDto.ShippingAddress.State, orderDto.ShippingAddress.ZipCode);
            var billingAddress = Address.Of(orderDto.BillingAddress.FirstName, orderDto.BillingAddress.LastName, orderDto.BillingAddress.EmailAddress, orderDto.BillingAddress.AddressLine, orderDto.BillingAddress.Country, orderDto.BillingAddress.State, orderDto.BillingAddress.ZipCode);
            var payment = Payment.Of(orderDto.Payment.CardName, orderDto.Payment.CardNumber, orderDto.Payment.Expiration, orderDto.Payment.Cvv, orderDto.Payment.PaymentMethod);
           
            order.Update(
                OrderName.Of(orderDto.OrderName),
                shippingAddress,
                billingAddress,
                payment,
                orderDto.Status
            );
        }
    }
}
