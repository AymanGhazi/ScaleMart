namespace Shopping.Web.Models.Ordering
{
    public record OrderModel(Guid Id,
      Guid CustomerId,
      string OrderName,
      AddressModel ShippingAddress,
      AddressModel BillingAddress,
      PaymentModel Payment,
      OrderStatus Status,
      decimal TotalPrice,
      List<OrderItemDto> OrderItems
  );
    public record OrderItemDto(Guid OrderId, Guid ProductId, int Quantity, decimal Price);
    public record AddressModel(string FirstName, string LastName, string? EmailAddress, string? AddressLine, string? Country, string? State, string? ZipCode);
    public record PaymentModel(string CardName, string CardNumber, string Expiration, string Cvv, int PaymentMethod);
    public enum OrderStatus
    {
        Draft = 1,
        Pending = 2,
        Completed = 3,
        Cancelled = 4
    }
    //Wrapper classes
    public record GetOrdersResponse(PaginatedResult<OrderModel> Orders);
    public record GetOrdersByNameResponse(IEnumerable<OrderModel> Orders);
    public record GetOrdersByCustomerResponse(IEnumerable<OrderModel> Orders);

    /// <summary>PUT /ordering-service/orders — matches Ordering.API <c>updateOrderRequest</c>.</summary>
    public sealed record OrderingUpdateOrderRequest(OrderModel Order);

    public sealed record UpdateOrderApiResponse(bool IsSuccess);
}
