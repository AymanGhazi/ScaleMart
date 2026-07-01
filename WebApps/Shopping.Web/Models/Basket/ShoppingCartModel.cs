namespace Shopping.Web.Models.Basket
{
    public class ShoppingCartModel
    {
        public string UserName { get; set; } = default!;
        /// <summary>Cart-level promotion key validated by Basket.API via Discount.Grpc CartPromotions.</summary>
        public string? PromotionCode { get; set; }
        public List<ShoppingCartItemModel> Items { get; set; } = new();
        public decimal TotalPrice => Items.Sum(x => x.Price * x.Quantity);

    }
    public class ShoppingCartItemModel
    {
        public int Quantity { get; set; } = default!;
        public string Color { get; set; } = default!;
        /// <summary>Catalog list unit price; Basket.API uses this for consistent discount math.</summary>
        public decimal CatalogUnitPrice { get; set; }
        public decimal Price { get; set; } = default!;
        public Guid ProductId { get; set; } = default!;
        public string ProductName { get; set; } = default!;
    }
    //Wrapper classes
    public record GetBasketResponse(ShoppingCartModel Cart);
    public record StoreBasketRequest(ShoppingCartModel Cart);
    public record StoreBasketResponse(string userName);
    public record DeleteBasketResponse(bool userName);

}
