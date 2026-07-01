namespace Basket.API.Models
{
    public class ShoppingCartItem
    {
        /// <summary>Parameterless ctor for JSON, Marten/Redis caches, and Mapster mapping.</summary>
        public ShoppingCartItem()
        {
        }

        public ShoppingCartItem(int quantity, string color, decimal price, Guid productId, string productName)
        {
            Quantity = quantity;
            Color = color;
            Price = price;
            ProductId = productId;
            ProductName = productName;
            CatalogUnitPrice = price;
        }

        public int Quantity { get; set; } = default!;
        public string Color { get; set; } = default!;
        /// <summary>List unit price from catalog before discount; used so discounts are applied idempotently.</summary>
        public decimal CatalogUnitPrice { get; set; }
        public decimal Price { get; set; } = default!;
        public Guid ProductId { get; set; } = default!;
        public string ProductName { get; set; } = default!;

    }
}
