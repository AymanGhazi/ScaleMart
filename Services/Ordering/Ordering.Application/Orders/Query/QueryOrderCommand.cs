
namespace Ordering.Application.Orders.Query
{
    public record QueryOrderCommand(Guid OrderId) : IQuery<OrderQueryResult>;

    public record OrderQueryResult(OrderDto Order);

    public class OrderQueryResultValidation : AbstractValidator<OrderQueryResult>
    {
        public OrderQueryResultValidation() 
        { 
            RuleFor(x => x.Order).NotNull().WithMessage("Order cannot be null");
            RuleFor(x => x.Order.CustomerId).NotEmpty().WithMessage("CustomerId is required");
            RuleFor(x => x.Order.OrderName).NotEmpty().WithMessage("OrderName is required");
            RuleFor(x => x.Order.OrderItems)
                .NotEmpty().WithMessage("Order must have at least one OrderItem")
                .Must(items => items != null && items.Count > 0).WithMessage("Order must have at least one OrderItem");
        }
        
    }

}
