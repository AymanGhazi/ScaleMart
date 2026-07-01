namespace Shopping.Web.Services
{
    public interface ICatalogService
    {
        [Get("/catalog-service/products?pageNumber={pageNumber}&pageSize={pageSize}")]
        Task<GetProductResponse> GetProducts(int? pageNumber = 1, int? pageSize = 10);
        [Get("/catalog-service/products/{id}")]
        Task<GetProductByIdResponse> GetProduct(Guid id);
        [Get("/catalog-service/products/category/{category}")]
        Task<GetProductByCategoryResponse> GetProductBycategory(string category);

        [Get("/catalog-service/products/support/{query}")]
        Task<GetSupportProductResponse> GetSupportProduct(string query);

        [Get("/catalog-service/products/Search/{query}")]
        Task<SearchProductsByQueryResponse> SearchProductsByQuery(string query);

        [Post("/catalog-service/products")]
        Task<CreateProductResponse> CreateProduct([Body] CreateProductRequest request);

        [Put("/catalog-service/products")]
        Task<UpdateProductResponse> UpdateProduct([Body] UpdateProductRequest request);
    }
}
