
namespace Basket.API.Basket.GetBasket
{
    public record GetBasketQuery(string UserName) : IQuery<GetBasketResult>;
    public record GetBasketResult(ShoppingCart Cart);

    public class GetBasketQueryHandler(
        IBasketRepository repository,
        BasketDiscountPricingService discountPricing)
        : IQueryHandler<GetBasketQuery, GetBasketResult>
    {
        public async Task<GetBasketResult> Handle(GetBasketQuery query, CancellationToken cancellationToken)
        {
            var basket = await repository.GetBasket(query.UserName, cancellationToken);
            basket ??= new ShoppingCart(query.UserName);

            var changed = await discountPricing.NormalizeAndApplyDiscountsAsync(basket, cancellationToken)
                .ConfigureAwait(false);

            if (changed)
                await repository.StoreBasket(basket, cancellationToken).ConfigureAwait(false);

            return new GetBasketResult(basket);
        }
    }
}
