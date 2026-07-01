

namespace Ordering.Application.Orders.Commands.UpdateOrder
{
    public record UpdateOrderCommand(OrderDto order) : ICommand<UpdateOrderResult>;
    public record UpdateOrderResult(bool IsSuccess);

    public class UpdateOrderCommandValidator  :AbstractValidator<UpdateOrderCommand>
    {
        public UpdateOrderCommandValidator()
        {
            RuleFor(x => x.order.Id).NotNull().WithMessage("Id is Required");
            RuleFor(x => x.order.OrderName).NotNull().WithMessage("Name is Required");
            RuleFor(x => x.order.CustomerId).NotNull().WithMessage("CustomerId is Required");

        }
    }
  
}
