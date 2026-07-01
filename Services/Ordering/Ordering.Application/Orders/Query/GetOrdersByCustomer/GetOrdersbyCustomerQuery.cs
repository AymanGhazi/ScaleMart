
namespace Ordering.Application.Orders.Query.GetOrdersByCustomer
{
    public record GetOrdersbyCustomerQuery(Guid CustomerId) : IQuery<GetOrdersbyCustomerResult>;
    public record GetOrdersbyCustomerResult(IEnumerable<OrderDto> Orders);

}
