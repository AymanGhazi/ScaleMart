using catalog.API.Products.Delete;

namespace catalog.API.Products.Get;

public class DeleteProductMappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<DeleteProductResult, DeleteProductResponse>()
            .Map(dest => dest.isSuccess, src => src.isSuccess);
    }
} 