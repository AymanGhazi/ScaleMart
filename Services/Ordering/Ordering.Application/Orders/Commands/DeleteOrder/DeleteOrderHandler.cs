
namespace Ordering.Application.Orders.Commands.DeleteOrder
{
    public class DeleteOrderHandler(IApplicationDbContext dbContext):ICommandHandler<DeleteOrderCommand, DeleteOrderResult>
    {
        public async Task<DeleteOrderResult> Handle(DeleteOrderCommand command, CancellationToken cancellationToken)
        {
            Order? order = await dbContext.Order.FindAsync([OrderId.Of(command.OrderId)], cancellationToken);
            //save Order
            if (order is null)
            {
                throw new OrderNotFoundException(command.OrderId);
            }
            dbContext.Order.Remove(order);
            await dbContext.SaveChangesAsync(cancellationToken);
            return new DeleteOrderResult(true);
        }
    }
}
