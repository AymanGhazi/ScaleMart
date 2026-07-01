
using Microsoft.FeatureManagement;

namespace Ordering.Application.Orders.EventHandlers.Domain
{
    public class OrderCreatedEventHandler(IPublishEndpoint publisherEndpoint, IFeatureManager featureManager, ILogger<OrderCreatedEventHandler> logger)
         : INotificationHandler<OrderCreatedEvent>
    {
        public async Task Handle(OrderCreatedEvent domainEvent, CancellationToken cancellationToken)
        {

            logger.LogInformation("OrderCreatedEventHandler > Domain Event handled : {DomainEvent}.", domainEvent.GetType().Name);
            var OrderFullfillment = await featureManager.IsEnabledAsync("OrderFullfilment");
            if (OrderFullfillment)
            {
                var orderCreatedIntegrationEvent = domainEvent.order.ToOrderDto();

                await publisherEndpoint.Publish(orderCreatedIntegrationEvent, cancellationToken);

            }

        }
    }
}
