namespace Shopping.Web.Services;

public static class BasketServiceExtensions
{
    public static async Task<ShoppingCartModel> LoadUserBasket(this IBasketService basketService, string userName)
    {
        if (string.IsNullOrWhiteSpace(userName))
            throw new ArgumentException("Username is required.", nameof(userName));

        ShoppingCartModel basket;
        try
        {
            var getBasketResponse = await basketService.GetBasket(userName);
            basket = getBasketResponse.Cart;
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            basket = new ShoppingCartModel
            {
                UserName = userName,
                Items = []
            };
        }

        return basket;
    }
}
