
namespace Ordering.Application.Orders.Query.GetOrderByNameQuery
{
    public class GetOrderByNameHandler(IApplicationDbContext dbContext) : IQueryHandler<GetOrderByNameQuery, GetOrderByNameResult>
    {
        public async Task<GetOrderByNameResult> Handle(GetOrderByNameQuery query, CancellationToken cancellationToken)
        {
            var result = await dbContext.Order
                                  .Include(o => o.OrderItems)
                                  .AsNoTracking()
                                  .Where(o => o.OrderName.Value.Contains(query.Name))
                                  .OrderBy(o => o.OrderName.Value)
                                  .ToListAsync(cancellationToken);

            return new GetOrderByNameResult(result.ToOrderDtoList());

        }

    }
}
