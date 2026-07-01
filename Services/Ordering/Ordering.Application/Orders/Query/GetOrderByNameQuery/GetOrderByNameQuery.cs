
using FluentValidation;

namespace Ordering.Application.Orders.Query.GetOrderByNameQuery
{
    public record GetOrderByNameQuery(string Name) : IQuery<GetOrderByNameResult>;
    public record GetOrderByNameResult(IEnumerable<OrderDto> Orders);
    public class GetOrderByNameResultValidation: AbstractValidator<GetOrderByNameQuery>
    {
        public GetOrderByNameResultValidation()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("name is Required");
        }
    }

}
