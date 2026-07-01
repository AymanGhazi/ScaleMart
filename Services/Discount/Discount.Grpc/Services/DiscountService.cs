using Discount.Grpc.Data;
using Discount.Grpc.Models;
using Grpc.Core;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Services
{
    public class DiscountService(DiscountContext dbContext, ILogger<DiscountService> logger) : DiscountProtoService.DiscountProtoServiceBase
    {
        public override async Task<ResolveCartPromotionResponse> ResolveCartPromotion(
            ResolveCartPromotionRequest request,
            ServerCallContext context)
        {
            var code = NormalizePromotionCode(request.Code);
            if (string.IsNullOrEmpty(code))
                return new ResolveCartPromotionResponse { Found = false };

            var row = await dbContext.CartPromotions
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Code == code, context.CancellationToken)
                .ConfigureAwait(false);

            if (row is null || row.PercentOff <= 0)
                return new ResolveCartPromotionResponse { Found = false };

            return new ResolveCartPromotionResponse
            {
                Found = true,
                PercentOff = row.PercentOff,
                NormalizedCode = row.Code,
            };
        }

        /// <inheritdoc />
        public override async Task<ListAdvertisedCartPromotionsResponse> ListAdvertisedCartPromotions(
            ListAdvertisedCartPromotionsRequest request,
            ServerCallContext context)
        {
            var rows = await dbContext.CartPromotions
                .AsNoTracking()
                .Where(x => x.CouponId == null && x.PercentOff > 0)
                .OrderBy(x => x.Code)
                .ToListAsync(context.CancellationToken)
                .ConfigureAwait(false);

            var response = new ListAdvertisedCartPromotionsResponse();
            foreach (var x in rows)
            {
                response.Promotions.Add(new AdvertisedCartPromotion
                {
                    Code = x.Code,
                    PercentOff = x.PercentOff,
                });
            }

            return response;
        }

        public override async Task<CouponModel> GetDiscount(GetDiscountRequest request, ServerCallContext context)
        {
            var coupon = await dbContext.Coupons.FirstOrDefaultAsync(c => c.ProductName == request.ProductName);
            if (coupon == null)
            {
                coupon = new Coupon
                {
                    ProductName = "No Discount",
                    Description = "No Discount Desc",
                    Amount = 0
                };
            }
            logger.LogInformation("Discount is retrieved for ProductName : {ProductName} , Amount : {Amount}", coupon.ProductName, coupon.Amount);

            var linked = coupon.Id > 0
                ? await dbContext.CartPromotions.AsNoTracking().FirstOrDefaultAsync(x => x.CouponId == coupon.Id, context.CancellationToken)
                    .ConfigureAwait(false)
                : null;

            var couponModel = coupon.Adapt<CouponModel>();
            couponModel.BasketPromotionCode = linked?.Code ?? string.Empty;
            return couponModel;
        }

        /// <inheritdoc />
        public override async Task<GetAllDiscountsResponse> GetAllDiscounts(
            GetAllDiscountsRequest request, ServerCallContext context)
        {
            IQueryable<Coupon> query = dbContext.Coupons.AsNoTracking();

            if (request.ProductNames is { Count: > 0 })
            {
                var filter = request.ProductNames
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Select(n => n.Trim())
                    .ToHashSet(StringComparer.Ordinal);
                query = query.Where(c => filter.Contains(c.ProductName));
            }

            var coupons = await query.ToListAsync(context.CancellationToken).ConfigureAwait(false);

            logger.LogInformation(
                "GetAllDiscounts returned {Count} coupon(s) (filter={FilterCount}).",
                coupons.Count, request.ProductNames?.Count ?? 0);

            var ids = coupons.Select(c => c.Id).ToList();
            var promoByCouponId = ids.Count == 0
                ? new Dictionary<int, string>()
                : await dbContext.CartPromotions.AsNoTracking()
                    .Where(p => p.CouponId != null && ids.Contains(p.CouponId.Value))
                    .ToDictionaryAsync(p => p.CouponId!.Value, p => p.Code, context.CancellationToken)
                    .ConfigureAwait(false);

            var response = new GetAllDiscountsResponse();
            foreach (var c in coupons)
            {
                var m = c.Adapt<CouponModel>();
                if (promoByCouponId.TryGetValue(c.Id, out var code))
                    m.BasketPromotionCode = code;
                response.Coupons.Add(m);
            }

            return response;
        }

        public override async Task<CouponModel> CreateDiscount(CreateDiscountRequest request, ServerCallContext context)
        {
            var Coupon = request.Coupon.Adapt<Coupon>();
            if (Coupon == null)
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Coupon data is null."));

            await dbContext.Coupons.AddAsync(Coupon).ConfigureAwait(false);
            await dbContext.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);

            await SynchronizeCartPromotionAsync(Coupon, context.CancellationToken).ConfigureAwait(false);
            await dbContext.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);

            logger.LogInformation("Discount is successfully created. ProductName : {ProductName}", Coupon.ProductName);

            var couponModel = await ToCouponModelWithBasketCodeAsync(Coupon, context.CancellationToken).ConfigureAwait(false);
            return couponModel;
        }

        public override Task<DeleteDiscountResponse> DeleteDiscount(DeleteDiscountRequest request, ServerCallContext context)
        {
            var coupon = dbContext.Coupons.FirstOrDefault(c => c.ProductName == request.ProductName);
            if (coupon == null)
            {
                return Task.FromResult(new DeleteDiscountResponse { Success = false });
            }
            dbContext.Coupons.Remove(coupon);
            var deleted = dbContext.SaveChanges() > 0;
            return Task.FromResult(new DeleteDiscountResponse { Success = deleted });
        }

        public override async Task<CouponModel> UpdateDiscount(UpdateDiscountRequest request, ServerCallContext context)
        {
            if (request.Coupon == null)
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Coupon data is null."));

            var couponModel = request.Coupon;

            var existingCoupon = await dbContext.Coupons.FirstOrDefaultAsync(c => c.Id == couponModel.Id).ConfigureAwait(false);
            if (existingCoupon == null)
                throw new RpcException(new Status(StatusCode.NotFound, $"Coupon with ID {couponModel.Id} not found."));

            couponModel.Adapt(existingCoupon);

            dbContext.Coupons.Update(existingCoupon);
            await dbContext.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);

            await SynchronizeCartPromotionAsync(existingCoupon, context.CancellationToken).ConfigureAwait(false);
            await dbContext.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);

            logger.LogInformation("Discount is successfully updated. ProductName : {ProductName}", existingCoupon.ProductName);
            var result = await ToCouponModelWithBasketCodeAsync(existingCoupon, context.CancellationToken).ConfigureAwait(false);
            return result;
        }

        /// <inheritdoc />
        public override async Task<BulkUpsertDiscountsResponse> BulkUpsertDiscounts(
            BulkUpsertDiscountsRequest request, ServerCallContext context)
        {
            if (request.Coupons is null || request.Coupons.Count == 0)
                return new BulkUpsertDiscountsResponse();

            var desired = request.Coupons
                .Where(c => !string.IsNullOrWhiteSpace(c.ProductName))
                .GroupBy(c => c.ProductName.Trim(), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);

            if (desired.Count == 0)
                return new BulkUpsertDiscountsResponse();

            var productNames = desired.Keys.ToList();
            var existingByName = await dbContext.Coupons
                .Where(c => productNames.Contains(c.ProductName))
                .ToDictionaryAsync(c => c.ProductName, StringComparer.Ordinal, context.CancellationToken)
                .ConfigureAwait(false);

            var saved = new List<Coupon>(desired.Count);
            int createdCount = 0, updatedCount = 0;

            foreach (var (name, model) in desired)
            {
                if (existingByName.TryGetValue(name, out var existing))
                {
                    existing.Description = model.Description ?? string.Empty;
                    existing.Amount = model.Amount;
                    dbContext.Coupons.Update(existing);
                    saved.Add(existing);
                    updatedCount++;
                }
                else
                {
                    var newCoupon = new Coupon
                    {
                        ProductName = name,
                        Description = model.Description ?? string.Empty,
                        Amount = model.Amount,
                    };
                    await dbContext.Coupons.AddAsync(newCoupon, context.CancellationToken).ConfigureAwait(false);
                    saved.Add(newCoupon);
                    createdCount++;
                }
            }

            await dbContext.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);

            foreach (var c in saved)
            {
                await SynchronizeCartPromotionAsync(c, context.CancellationToken).ConfigureAwait(false);
            }

            await dbContext.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);

            logger.LogInformation(
                "BulkUpsertDiscounts: created={Created}, updated={Updated}, total={Total}.",
                createdCount, updatedCount, saved.Count);

            var response = new BulkUpsertDiscountsResponse
            {
                CreatedCount = createdCount,
                UpdatedCount = updatedCount,
            };

            foreach (var c in saved)
            {
                response.Coupons.Add(await ToCouponModelWithBasketCodeAsync(c, context.CancellationToken).ConfigureAwait(false));
            }

            return response;
        }

        /// <remarks>Deletes linked cart promotions when Amount is zero; generates a stable code row when Amount &gt; 0.</remarks>
        private async Task SynchronizeCartPromotionAsync(Coupon coupon, CancellationToken cancellationToken)
        {
            if (coupon.Id <= 0)
                return;

            var existing = await dbContext.CartPromotions.FirstOrDefaultAsync(x => x.CouponId == coupon.Id, cancellationToken)
                .ConfigureAwait(false);

            var pct = Math.Clamp(coupon.Amount, 0, 100);

            if (pct <= 0)
            {
                if (existing is not null)
                    dbContext.CartPromotions.Remove(existing);

                logger.LogInformation("Removed basket promo link for coupon id={CouponId} (percent is zero).", coupon.Id);
                return;
            }

            if (existing is null)
            {
                dbContext.CartPromotions.Add(new CartPromotion
                {
                    CouponId = coupon.Id,
                    Code = await GenerateUniqueBasketPromotionCodeAsync(cancellationToken).ConfigureAwait(false),
                    PercentOff = pct,
                });
                logger.LogInformation("Created basket promo for coupon id={CouponId}", coupon.Id);
            }
            else
            {
                existing.PercentOff = pct;
                dbContext.CartPromotions.Update(existing);
                logger.LogInformation("Updated basket promo percent for coupon id={CouponId}", coupon.Id);
            }
        }

        private async Task<string> GenerateUniqueBasketPromotionCodeAsync(CancellationToken cancellationToken)
        {
            for (var attempt = 0; attempt < 80; attempt++)
            {
                var code = $"CMP-{Guid.NewGuid().ToString("N")[..9].ToUpperInvariant()}";

                var taken = await dbContext.CartPromotions.AsNoTracking()
                    .AnyAsync(x => x.Code == code, cancellationToken).ConfigureAwait(false);
                if (!taken)
                    return code;
            }

            throw new InvalidOperationException("Could not allocate a unique basket promotion code.");
        }

        private static string? NormalizePromotionCode(string? raw) =>
            string.IsNullOrWhiteSpace(raw) ? null : raw.Trim().ToUpperInvariant();

        private async Task<CouponModel> ToCouponModelWithBasketCodeAsync(Coupon coupon, CancellationToken cancellationToken)
        {
            var m = coupon.Adapt<CouponModel>();
            if (coupon.Id > 0)
            {
                var link = await dbContext.CartPromotions.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.CouponId == coupon.Id, cancellationToken)
                    .ConfigureAwait(false);
                m.BasketPromotionCode = link?.Code ?? string.Empty;
            }

            return m;
        }
    }
}
