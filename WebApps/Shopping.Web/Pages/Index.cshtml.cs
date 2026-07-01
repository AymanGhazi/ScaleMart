
namespace Shopping.Web.Pages
{
    public class IndexModel(ICatalogService catalogService,IBasketService basketService, ILogger<IndexModel> logger)
        : PageModel
    {
        public IEnumerable<ProductModel> ProductList { get; set; } = new List<ProductModel>();

        public async Task<IActionResult> OnGetAsync()
        {
            logger.LogInformation("page  index visited ");
            var result = await catalogService.GetProducts(2,3);
            ProductList = result.Products;
            return Page();
        }
        public async Task<IActionResult> OnPostAddToCart(Guid productId)
        {
            logger.LogInformation("add to cart clicked ");
            var productResponse = await catalogService.GetProduct(productId);
            var basket = await basketService.LoadUserBasket();

            basket.Items.Add(new ShoppingCartItemModel
            {
                ProductId = productId,
                ProductName = productResponse.Product.Name,
                Price = productResponse.Product.Price,
                Quantity = 1,
                Color = "Black"
            });

            await basketService.StoreBasket(new StoreBasketRequest(basket));
            return RedirectToPage("Cart");
        }

    }
}
