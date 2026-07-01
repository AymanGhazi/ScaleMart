
namespace Basket.API.Basket.StoreBasket
{
    public record StoreBasketCommand(ShoppingCart Cart) : ICommand<StoreBasketResult>;
    public record StoreBasketResult(string UserName);

    class StoreBasketCommandValidator : AbstractValidator<StoreBasketCommand>
    {
        public StoreBasketCommandValidator()
        {
            RuleFor(x => x.Cart).NotNull().WithMessage("Cart Can not be Null");
            RuleFor(x => x.Cart.UserName).NotEmpty().WithMessage("UserName is Required");
            RuleFor(x => x.Cart.PromotionCode).MaximumLength(64).When(x => x.Cart.PromotionCode is not null);
        }
    }

    public class StoreBasketCommandHandler(
        IBasketRepository repository,
        BasketDiscountPricingService discountPricing)
        : ICommandHandler<StoreBasketCommand, StoreBasketResult>
    {
        public async Task<StoreBasketResult> Handle(StoreBasketCommand command, CancellationToken cancellationToken)
        {
            await discountPricing.NormalizeAndApplyDiscountsAsync(command.Cart, cancellationToken);

            var basket = await repository.StoreBasket(command.Cart, cancellationToken);
            return new StoreBasketResult(basket.UserName);
        }
    }

}
