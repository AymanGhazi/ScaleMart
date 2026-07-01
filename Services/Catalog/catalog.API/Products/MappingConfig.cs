using catalog.API.Products.Get;
using catalog.API.Products.update;

namespace catalog.API.Products;

public static class MappingConfig 
{
    public static void Register()
    {
        TypeAdapterConfig.GlobalSettings.NewConfig<GetProductsResult, GetProductsResponse>();

        TypeAdapterConfig.GlobalSettings.NewConfig<UpdateProductResult, UpdateProductResponse>()
          .Map(dest => dest.isSuccess, src => src.isSuccess).TwoWays();


    }
}