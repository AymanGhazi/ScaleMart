using System.Text.Json.Serialization;
using Basket.API.Models;
using Discount.Grpc;

namespace Basket.API.Discount;

/// <summary>
/// Applies product discounts from Discount.Grpc (<see cref="CouponModel.Amount"/> is <b>percentage off</b>, 0–100),
/// then optional cart-level percentage resolved from Discount.Grpc <c>CartPromotions</c>.
/// Uses <see cref="ShoppingCartItem.CatalogUnitPrice"/> as the authoritative list unit price when present so
/// repeated basket saves cannot compound erroneous flat subtractions.
/// </summary>
public sealed class BasketDiscountPricingService(
    DiscountProtoService.DiscountProtoServiceClient grpc,
    IHttpClientFactory httpClientFactory,
    ILogger<BasketDiscountPricingService> logger)
{
    public const string CatalogPricingHttpClientName = "catalog-pricing";

    /// <returns><c>true</c> when any cart line or promotion metadata was updated.</returns>
    public async Task<bool> NormalizeAndApplyDiscountsAsync(ShoppingCart cart, CancellationToken cancellationToken)
    {
        var (cartPromoPct, metaChanged) = await ResolveBasketCartPromoPercentAsync(cart, cancellationToken)
            .ConfigureAwait(false);
        var changed = metaChanged;

        foreach (var item in cart.Items.ToList())
        {
            var pct = await ResolvePercentOffAsync(item.ProductName, cancellationToken).ConfigureAwait(false);

            var (baseline, usedFallback) = await ResolveBaselineAsync(item, cancellationToken).ConfigureAwait(false);
            if (usedFallback)
                changed = true;

            if (baseline <= 0)
            {
                logger.LogWarning(
                    "Removing basket line with no valid list price for product '{Product}', productId={ProductId}",
                    item.ProductName, item.ProductId);
                cart.Items.Remove(item);
                changed = true;
                continue;
            }

            if (item.CatalogUnitPrice <= 0 || Math.Abs(item.CatalogUnitPrice - baseline) > 0.0001m)
            {
                item.CatalogUnitPrice = baseline;
                changed = true;
            }

            var afterProduct = ApplyPercentOff(item.CatalogUnitPrice, pct);
            var final = ApplyPercentOff(afterProduct, cartPromoPct);
            if (item.Price != final)
            {
                item.Price = final;
                changed = true;
            }
        }

        return changed;
    }

    private async Task<(int pct, bool changed)> ResolveBasketCartPromoPercentAsync(
        ShoppingCart cart,
        CancellationToken cancellationToken)
    {
        var raw = cart.PromotionCode;

        if (string.IsNullOrWhiteSpace(raw))
        {
            if (raw is not null)
            {
                cart.PromotionCode = null;
                return (0, true);
            }

            return (0, false);
        }

        var trimmed = raw.Trim();
        var resolved = await grpc.ResolveCartPromotionAsync(
                new ResolveCartPromotionRequest { Code = trimmed },
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (!resolved.Found || resolved.PercentOff <= 0)
        {
            logger.LogInformation("Unknown or zero-value basket promotion code, clearing.");
            cart.PromotionCode = null;
            return (0, true);
        }

        var pct = Math.Clamp(resolved.PercentOff, 0, 100);

        var normalized = string.IsNullOrWhiteSpace(resolved.NormalizedCode)
            ? trimmed.ToUpperInvariant()
            : resolved.NormalizedCode.Trim();

        if (!string.Equals(cart.PromotionCode, normalized, StringComparison.Ordinal))
        {
            cart.PromotionCode = normalized;
            return (pct, true);
        }

        return (pct, false);
    }

    private async Task<(decimal Baseline, bool UsedFallback)> ResolveBaselineAsync(
        ShoppingCartItem item,
        CancellationToken cancellationToken)
    {
        if (item.CatalogUnitPrice > 0)
            return (item.CatalogUnitPrice, false);

        if (item.Price > 0)
            return (item.Price, false);

        var fetched = await FetchCatalogPriceAsync(item.ProductId, cancellationToken).ConfigureAwait(false);
        return fetched is > 0 ? (fetched.Value, true) : (0, false);
    }

    private async Task<int> ResolvePercentOffAsync(string? productName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return 0;

        var coupon = await grpc
            .GetDiscountAsync(new GetDiscountRequest { ProductName = productName.Trim() }, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (coupon is null)
            return 0;

        if (string.Equals(coupon.ProductName?.Trim(), "No Discount", StringComparison.OrdinalIgnoreCase))
            return 0;

        if (!string.Equals(coupon.ProductName?.Trim(), productName.Trim(), StringComparison.OrdinalIgnoreCase))
            return 0;

        return Math.Clamp(coupon.Amount, 0, 100);
    }

    private async Task<decimal?> FetchCatalogPriceAsync(Guid productId, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(CatalogPricingHttpClientName);
        try
        {
            var dto = await client
                .GetFromJsonAsync<CatalogProductEnvelope>($"products/{productId:D}", cancellationToken)
                .ConfigureAwait(false);
            return dto?.Product?.Price;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Catalog price fallback failed for productId={ProductId}", productId);
            return null;
        }
    }

    private sealed record CatalogProductEnvelope(
        [property: JsonPropertyName("product")] CatalogProductDto? Product);

    private sealed record CatalogProductDto(
        [property: JsonPropertyName("price")] decimal Price);

    private static decimal ApplyPercentOff(decimal listPrice, int percentOff)
    {
        if (listPrice <= 0 || percentOff <= 0)
            return decimal.Round(Math.Max(listPrice, 0), 2, MidpointRounding.AwayFromZero);

        var factor = (100m - percentOff) / 100m;
        if (factor < 0)
            factor = 0;
        var result = listPrice * factor;
        return decimal.Round(Math.Max(result, 0), 2, MidpointRounding.AwayFromZero);
    }
}
