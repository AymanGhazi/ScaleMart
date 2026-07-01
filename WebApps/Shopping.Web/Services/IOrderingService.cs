using Shopping.Web.Models.Ordering;

namespace Shopping.Web.Services
{
    public interface IOrderingService
    {

        [Get("/ordering-service/orders")]
        Task<GetOrdersResponse> GetOrders([Query] int pageIndex = 0, [Query] int pageSize = 50);
      
        [Get("/ordering-service/orders/{orderName}")]
        Task<GetOrdersByNameResponse> GetProduct(string orderName);
        
        [Get("/ordering-service/orders/customer/{customerId}")]
        Task<GetOrdersByCustomerResponse> GetOrdersByCustomer(Guid customerId);

        [Put("/ordering-service/orders")]
        Task<UpdateOrderApiResponse> UpdateOrderAsync([Body] OrderingUpdateOrderRequest request);
    }
}
