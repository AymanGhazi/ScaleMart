
namespace Basket.API.Models
{
    public class ShoppingCart
    {
        public ShoppingCart()
        {

        }
        public ShoppingCart(string userName)
        {
            UserName = userName;
        }
        public string UserName { get; set; } = default!;
        public List<ShoppingCartItem> Items { get; set; } = new();
        /// <summary>Optional cart-level promo key; validated via Discount.Grpc <c>CartPromotions</c>.</summary>
        public string? PromotionCode { get; set; }
        public decimal TotalPrice => Items.Sum(x => x.Price * x.Quantity);


    }
}
