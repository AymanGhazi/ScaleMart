

namespace Ordering.Application.Extensions
{
    public static class OrderExtensions
    {
        public static List<OrderDto> ToOrderDtoList(this IEnumerable<Order> orders)
        {
            var orderDtos = orders.Select(o => new OrderDto
            (
                Id: o.Id.value,
                CustomerId: o.CustomerId.Value,
                OrderName: o.OrderName.Value,
                ShippingAddress: new AddressDto
                (
                    o.ShippingAddress.FirstName,
                    o.ShippingAddress.LastName,
                    o.ShippingAddress.EmailAddress,
                    o.ShippingAddress.AddressLine,
                    o.ShippingAddress.Country,
                    o.ShippingAddress.State,
                    o.ShippingAddress.ZipCode
                ),
                BillingAddress: new AddressDto
               (
                    o.BillingAddress.FirstName,
                    o.BillingAddress.LastName,
                    o.BillingAddress.EmailAddress,
                    o.BillingAddress.AddressLine,
                    o.BillingAddress.Country,
                    o.BillingAddress.State,
                    o.BillingAddress.ZipCode
                ),
                Payment: new PaymentDto
               (
                    o.Payment.CardName,
                    o.Payment.CardNumber,
                    o.Payment.Expiration,
                o.Payment.CVV,
                    o.Payment.PaymentMethod
                ),
                o.Status,
                o.TotalPrice,
                OrderItems: o.OrderItems.Select(oi => new OrderItemDto
                    (
                     o.Id.value,
                     oi.ProductId.Value,
                            oi.Quantity,
                            oi.Price
                    )).ToList()
            )).ToList();
            return orderDtos;
        }

        public static OrderDto ToOrderDto(this Order order)
        {
            return DtoFromOrder(order);
        }
        public static OrderDto DtoFromOrder(Order order)
        {
            return new OrderDto
            (
                Id: order.Id.value,
                CustomerId: order.CustomerId.Value,
                OrderName: order.OrderName.Value,
                ShippingAddress: new AddressDto
                (
                    order.ShippingAddress.FirstName,
                    order.ShippingAddress.LastName,
                    order.ShippingAddress.EmailAddress,
                    order.ShippingAddress.AddressLine,
                    order.ShippingAddress.Country,
                    order.ShippingAddress.State,
                    order.ShippingAddress.ZipCode
                ),
                BillingAddress: new AddressDto
               (
                    order.BillingAddress.FirstName,
                    order.BillingAddress.LastName,
                    order.BillingAddress.EmailAddress,
                    order.BillingAddress.AddressLine,
                    order.BillingAddress.Country,
                    order.BillingAddress.State,
                    order.BillingAddress.ZipCode
                ),
                Payment: new PaymentDto
               (
                    order.Payment.CardName,
                    order.Payment.CardNumber,
                    order.Payment.Expiration,
                order.Payment.CVV,
                    order.Payment.PaymentMethod
                ),
                Status: order.Status,
                TotalPrice: order.TotalPrice,
                OrderItems: order.OrderItems.Select(oi => new OrderItemDto
                    (
                     order.Id.value,
                     oi.ProductId.Value,
                            oi.Quantity,
                            oi.Price
                    )).ToList()
            );
        }

       
    }
}
