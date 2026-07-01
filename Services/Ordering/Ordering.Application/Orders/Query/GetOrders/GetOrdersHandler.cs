

namespace Ordering.Application.Orders.Query.GetOrders
{
    public class GetOrdersHandler(IApplicationDbContext dbContext) : IQueryHandler<GetOrdersQuery, GetOrdersResult>
    {
        public async Task<GetOrdersResult> Handle(GetOrdersQuery query, CancellationToken cancellationToken)
        {
            var pageIndex = query.PaginationRequest.PageIndex;
            var pageSize = query.PaginationRequest.PageSize;
            var totalCount = await dbContext.Order.LongCountAsync(cancellationToken);

            var result = await dbContext.Order
                                   .Include(o => o.OrderItems)
                                   .Skip(pageSize * pageIndex)
                                   .Take(pageSize)
                                   .OrderBy(o => o.OrderName.Value)
                                   .AsNoTracking().ToListAsync(cancellationToken);

            return new GetOrdersResult(new PaginationResult<OrderDto>(pageIndex, pageSize, totalCount, result.ToOrderDtoList()));
        }
    }
}
