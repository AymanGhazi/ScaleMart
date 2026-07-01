
namespace Ordering.Application.Orders.EventHandlers
{
    public class OrderCreatedEventHandler(ILogger<OrderCreatedEventHandler> logger) : INotificationHandler<OrderCreatedEvent>
    {
        public Task Handle(OrderCreatedEvent notification, CancellationToken cancellationToken)
        {

            logger.LogInformation("OrderCreatedEventHandler > Domain Event handled : {DomainEvent}.", notification.GetType().Name);
            return Task.CompletedTask;
        }
    }
}
