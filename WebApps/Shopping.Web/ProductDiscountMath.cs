namespace Shopping.Web;

/// <summary> Computes storefront sale unit price from Discount.Grpc <see cref="ProductDiscount.Amount"/> (percent off, 0–100). </summary>
public static class ProductDiscountMath
{
    public static bool Applies(ProductDiscount discount) =>
        discount.Exists && discount.Amount > 0 && discount.Amount <= 100;

    /// <summary>Unit price after percentage discount (rounded).</summary>
    public static decimal SaleUnitPrice(decimal listPrice, ProductDiscount discount)
    {
        if (listPrice <= 0 || !Applies(discount))
            return listPrice;

        var factor = (100m - discount.Amount) / 100m;
        if (factor < 0)
            factor = 0;
        return decimal.Round(listPrice * factor, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Maps catalog product names to coupons; resolves with ordinal match first, then ordinal-ignore-case.</summary>
    public static ProductDiscount ResolveDiscount(
        IReadOnlyDictionary<string, ProductDiscount> couponsByProductName,
        string? productName)
    {
        if (couponsByProductName.Count == 0 || string.IsNullOrWhiteSpace(productName))
            return new ProductDiscount(false, 0, "", 0);

        var name = productName.Trim();
        if (couponsByProductName.TryGetValue(name, out var exact) && exact.Exists)
            return exact;

        foreach (var kv in couponsByProductName)
        {
            if (!kv.Value.Exists) continue;
            if (string.Equals(kv.Key.Trim(), name, StringComparison.OrdinalIgnoreCase))
                return kv.Value;
        }

        return new ProductDiscount(false, 0, "", 0);
    }

    /// <summary> Convenience for pages that bulk-load coupons for a set of product names.</summary>
    public static Task<IReadOnlyDictionary<string, ProductDiscount>> LoadMapForProductsAsync(
        DiscountGrpcCouponService discounts,
        IEnumerable<string>? productNames,
        CancellationToken cancellationToken = default)
    {
        var names = productNames?.Where(static n => !string.IsNullOrWhiteSpace(n))
            .Select(static n => n.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList() ?? [];
        return names.Count == 0
            ? Task.FromResult<IReadOnlyDictionary<string, ProductDiscount>>(new Dictionary<string, ProductDiscount>())
            : discounts.GetAllDiscountsAsync(names, cancellationToken);
    }
}
