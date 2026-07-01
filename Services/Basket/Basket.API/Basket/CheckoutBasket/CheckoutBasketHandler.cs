using System.Diagnostics;
using System.Text.Json;
using BuildingBlocks.Messaging.Events;
using BuildingBlocks.Messaging.Serialization;
using MassTransit;
using Microsoft.AspNetCore.Http;

namespace Basket.API.Basket.CheckoutBasket
{

    public record CheckoutBasketCommand(BacketCheckoutDto BasketCheckoutDto) : ICommand<CheckoutBasketResult>;

    public record CheckoutBasketResult(bool IsSuccess);

    public class ChckoutBasketCommandValidator : AbstractValidator<CheckoutBasketCommand>
    {
        public ChckoutBasketCommandValidator()
        {
            RuleFor(x => x.BasketCheckoutDto).NotNull();
            RuleFor(x => x.BasketCheckoutDto.UserName).NotEmpty();
            RuleFor(x => x.BasketCheckoutDto.EmailAddress).NotEmpty().EmailAddress();
            RuleFor(x => x.BasketCheckoutDto.CardName).Must(s => !string.IsNullOrWhiteSpace(s)).WithMessage("Card name is required.");
            RuleFor(x => x.BasketCheckoutDto.CardNumber).Must(s => !string.IsNullOrWhiteSpace(s)).WithMessage("Card number is required.");
            RuleFor(x => x.BasketCheckoutDto.Expiration).Must(s => !string.IsNullOrWhiteSpace(s)).WithMessage("Expiration is required.");
            RuleFor(x => x.BasketCheckoutDto.CVV).Must(s => !string.IsNullOrWhiteSpace(s)).WithMessage("CVV is required.");
        }
    }

    public class CheckoutBasketHandler(
        IBasketRepository repository,
        IPublishEndpoint publishEndpoint,
        BasketDiscountPricingService discountPricing,
        ILogger<CheckoutBasketHandler> logger,
        IHttpContextAccessor httpContextAccessor)
        : ICommandHandler<CheckoutBasketCommand, CheckoutBasketResult>
    {
        private static readonly string CorrelationHeader = "X-Correlation-Id";

        public async Task<CheckoutBasketResult> Handle(CheckoutBasketCommand command, CancellationToken cancellationToken)
        {
            var basket = await repository.GetBasket(command.BasketCheckoutDto.UserName, cancellationToken);
            if (basket == null)
            {
                return new CheckoutBasketResult(false);
            }

            basket.Items ??= [];
            if (basket.Items.Count > 0)
                await discountPricing.NormalizeAndApplyDiscountsAsync(basket, cancellationToken).ConfigureAwait(false);

            var eventMessage = command.BasketCheckoutDto.Adapt<BasketCheckoutEvent>()
                ?? throw new InvalidOperationException("BasketCheckoutEvent adaptation returned null.");

            var dto = command.BasketCheckoutDto;
            eventMessage.CardName = dto.CardName.Trim();
            eventMessage.CardNumber = dto.CardNumber.Trim();
            eventMessage.Expiration = dto.Expiration.Trim();
            eventMessage.CVV = dto.CVV.Trim();

            eventMessage.TotalPrice = basket.TotalPrice;
            eventMessage.OrderItems = basket.Items
                .Select(i => new BasketCheckoutItem
                {
                    ProductId = i.ProductId,
                    Quantity = i.Quantity,
                    Price = i.Price
                })
                .ToList();

            var correlationId = httpContextAccessor.HttpContext?.Request.Headers[CorrelationHeader].FirstOrDefault()
                ?? Activity.Current?.TraceId.ToString()
                ?? Guid.NewGuid().ToString("N");

            var payloadJson = JsonSerializer.Serialize(eventMessage, MessagingJson.ForDiagnostics);
            if (string.IsNullOrWhiteSpace(payloadJson))
                throw new InvalidOperationException("BasketCheckoutEvent serialized to an empty JSON payload; refusing to publish.");

            logger.LogInformation(
                "Publishing MassTransit message Type={MessageType} MessageId={SelfId} CorrelationId={CorrelationId} PayloadChars={PayloadChars} PayloadPreview={PayloadPreview}",
                nameof(BasketCheckoutEvent),
                eventMessage.Id,
                correlationId,
                payloadJson.Length,
                payloadJson.Length > 512 ? payloadJson[..512] + "…" : payloadJson);

            await publishEndpoint.Publish(eventMessage, ctx =>
            {
                if (Guid.TryParse(correlationId, out var cid))
                    ctx.CorrelationId = cid;
            }, cancellationToken);

            await repository.DeleteBasket(command.BasketCheckoutDto.UserName, cancellationToken);

            return new CheckoutBasketResult(true);
        }
    }
}
