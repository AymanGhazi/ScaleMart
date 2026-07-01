namespace Shopping.Web.Models.Catalog
{
    public class ProductModel
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = default!;
        public List<string> Category { get; set; } = new();
        public string Description { get; set; } = default!;
        public string ImageFile { get; set; } = default!;
        public decimal Price { get; set; } = default!;
    }
    //Wrapper classes
    public record GetProductResponse(
        IReadOnlyList<ProductModel> Products,
        int PageNumber,
        int PageSize,
        long TotalItemCount,
        int PageCount);
    public record GetProductByCategoryResponse(IEnumerable<ProductModel> Products);
    public record GetSupportProductResponse(string Response);

    public record GetProductByIdResponse(ProductModel Product);

    public record SearchProductsByQueryResponse(IReadOnlyList<ProductModel> Products);

    /// <summary>Body for <c>POST /catalog-service/products</c> (admin-only).</summary>
    public record CreateProductRequest(
        string Name,
        List<string> Category,
        string Description,
        string ImageFile,
        decimal Price);

    public record CreateProductResponse(Guid Id);

    /// <summary>Body for <c>PUT /catalog-service/products</c> (admin-only).</summary>
    public record UpdateProductRequest(
        Guid Id,
        string Name,
        List<string> Category,
        string Description,
        string ImageFile,
        decimal Price);

    public record UpdateProductResponse(bool IsSuccess);
}
