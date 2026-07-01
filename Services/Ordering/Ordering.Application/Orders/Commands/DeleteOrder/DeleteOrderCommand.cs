
namespace Ordering.Application.Orders.Commands.DeleteOrder
{
    public record DeleteOrderCommand (Guid OrderId):ICommand<DeleteOrderResult>;
    public record DeleteOrderResult(bool IsSuccess);

    public class CreateOrderCommandValidator :AbstractValidator<DeleteOrderCommand>
    {
        public CreateOrderCommandValidator()
        {
               RuleFor(x => x.OrderId).NotEmpty().WithMessage("OrderId is Required");
        }
    }
}
