
namespace Ordering.Application.Orders.Query.GetOrdersByCustomer
{
    public class GetOrdersbyCustomerHandler(IApplicationDbContext dbContext) : IQueryHandler<GetOrdersbyCustomerQuery, GetOrdersbyCustomerResult>
    {
        public async Task<GetOrdersbyCustomerResult> Handle(GetOrdersbyCustomerQuery query, CancellationToken cancellationToken)
        {
           var result = await dbContext.Order
                                  .Include(o => o.OrderItems)
                                  .Where(o => o.CustomerId == CustomerId.Of(query.CustomerId))
                                  .OrderBy(o => o.OrderName.Value)
                                  .AsNoTracking()
                                  .ToListAsync(cancellationToken);

            return new GetOrdersbyCustomerResult(result.ToOrderDtoList());  

        }
    }
}
