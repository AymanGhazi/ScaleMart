namespace Discount.Grpc.Models;

/// <summary>
/// Redeemable basket-level promotion code (may be standalone seed or linked to a <see cref="Coupon"/>).
/// <see cref="Code"/> is stored normalized (uppercase invariant).
/// </summary>
public sealed class CartPromotion
{
    public int Id { get; set; }

    public string Code { get; set; } = default!;

    /// <summary>Extra percent off applied by Basket.API after product-line gRPC discounts.</summary>
    public int PercentOff { get; set; }

    public int? CouponId { get; set; }

    public Coupon? Coupon { get; set; }
}
