

namespace Ordering.Application.Orders.Query.GetOrders
{
    public record GetOrdersQuery(PaginationRequest PaginationRequest):IQuery<GetOrdersResult>;
    public record GetOrdersResult(PaginationResult<OrderDto> Orders);

}
