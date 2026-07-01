using BuildingBlocks.Messaging.Events;
using MassTransit;
using Ordering.Application.Orders.Commands.CreateOrder;

namespace Ordering.Application.Orders.EventHandlers.Integration;
public class BasketCheckoutEventHandler
    (ISender sender, ILogger<BasketCheckoutEventHandler> logger)
    : IConsumer<BasketCheckoutEvent>
{
    public async Task Consume(ConsumeContext<BasketCheckoutEvent> context)
    {
        logger.LogInformation(
            "Consuming MassTransit message Type={MessageType} MessageId={MessageId} CorrelationId={CorrelationId} ConversationId={ConversationId} CustomerId={CustomerId}",
            nameof(BasketCheckoutEvent),
            context.MessageId,
            context.CorrelationId,
            context.ConversationId,
            context.Message.CustomerId);

        var command = MapToCreateOrderCommand(context.Message);

        await sender.Send(command);

    }

    private CreateOrderCommand MapToCreateOrderCommand(BasketCheckoutEvent message)
    {
        // Create full order with incoming event data
        var addressDto = new AddressDto(message.FirstName, message.LastName, message.EmailAddress, message.AddressLine, message.Country, message.State, message.ZipCode);
        var paymentDto = new PaymentDto(message.CardName, message.CardNumber, message.Expiration, message.CVV, message.PaymentMethod);
        var orderId = Guid.NewGuid();

        var orderItems = (message.OrderItems ?? [])
            .Select(i => new OrderItemDto(orderId, i.ProductId, i.Quantity, i.Price))
            .ToList();

        var orderDto = new OrderDto(
            Id: orderId,
            CustomerId: message.CustomerId,
            OrderName: message.UserName,
            ShippingAddress: addressDto,
            BillingAddress: addressDto,
            Payment: paymentDto,
            Status: OrderStatus.Pending,
            TotalPrice: message.TotalPrice,
            OrderItems: orderItems);

        return new CreateOrderCommand(orderDto);
    }
}
