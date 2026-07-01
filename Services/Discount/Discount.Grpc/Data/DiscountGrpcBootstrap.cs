using Discount.Grpc.Models;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Data;

internal static class DiscountGrpcBootstrap
{
    /// <summary>
    /// Creates basket-level promo codes for the built-in seeded product coupons once (IPH-X60, SAM-S50),
    /// so catalog seed rows participate in checkout promos without a manual admin save.
    /// </summary>
    internal static async Task EnsureSeedProductCartPromotionsAsync(DiscountContext db, CancellationToken cancellationToken)
    {
        var tuples = new (string ProductName, string Code)[]
        {
            ("IPhone X", "IPH-X60"),
            ("Samsung S20", "SAM-S50"),
        };

        foreach (var (productName, code) in tuples)
        {
            var coupon = await db.Coupons.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ProductName == productName, cancellationToken).ConfigureAwait(false);
            if (coupon is null) continue;

            var alreadyLinked = await db.CartPromotions.AsNoTracking()
                .AnyAsync(x => x.CouponId == coupon.Id, cancellationToken).ConfigureAwait(false);
            if (alreadyLinked)
                continue;

            var normalized = NormalizeCode(code);
            var pct = Math.Clamp(coupon.Amount, 0, 100);
            if (pct <= 0 || normalized is null) continue;

            if (await db.CartPromotions.AsNoTracking().AnyAsync(x => x.Code == normalized, cancellationToken)
                    .ConfigureAwait(false))
                continue;

            db.CartPromotions.Add(new CartPromotion
            {
                Code = normalized,
                CouponId = coupon.Id,
                PercentOff = pct,
            });
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string? NormalizeCode(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? null : raw.Trim().ToUpperInvariant();
}
