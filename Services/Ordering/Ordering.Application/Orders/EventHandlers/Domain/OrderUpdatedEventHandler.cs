
using Microsoft.Extensions.Logging;

namespace Ordering.Application.Orders.EventHandlers.Domain
{
    public class OrderUpdatedEventHandler(ILogger<OrderUpdatedEventHandler> logger) : INotificationHandler<OrderUpdatedEvent>
    {
        public Task Handle(OrderUpdatedEvent notification, CancellationToken cancellationToken)
        {

            logger.LogInformation("OrderUpdatedEvent > Domain Event handled : {DomainEvent}.", notification.GetType().Name);
            return Task.CompletedTask;
        }
    }
}
