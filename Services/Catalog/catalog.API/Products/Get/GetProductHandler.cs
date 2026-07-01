using Marten.Pagination;

namespace catalog.API.Products.Get;
public record GetProductsQuery(int? PageNumber = 1, int? PageSize = 10) : IQuery<GetProductsResult>;

public record GetProductsResult(
    IEnumerable<Product> Products,
    int PageNumber,
    int PageSize,
    long TotalItemCount,
    int PageCount);

public class GetProductQueryHandler(IDocumentSession session)
    : IQueryHandler<GetProductsQuery, GetProductsResult>
{
    public async Task<GetProductsResult> Handle(GetProductsQuery query, CancellationToken cancellationToken)
    {
        var pageNumber = query.PageNumber ?? 1;
        var pageSize = query.PageSize ?? 10;

        IPagedList<Product> paged = await session.Query<Product>()
            .OrderBy(p => p.Name)
            .ToPagedListAsync(pageNumber, pageSize, cancellationToken);

        var pageCount = paged.PageCount > 0 ? (int)paged.PageCount : 1;

        return new GetProductsResult(
            paged.ToList(),
            (int)paged.PageNumber,
            (int)paged.PageSize,
            paged.TotalItemCount,
            pageCount);
    }
}
