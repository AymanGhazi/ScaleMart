using Grpc.Core;

namespace Shopping.Web.Services;

/// <summary>Store-wide basket code from <c>ListAdvertisedCartPromotions</c> (e.g. home page).</summary>
public readonly record struct AdvertisedCartPromotionItem(string Code, int PercentOff);

/// <summary>Snapshot of a coupon row for a given product. <see cref="Exists"/> is <c>false</c>
/// when Discount.Grpc returned the "No Discount" sentinel (no row in DB).</summary>
public sealed record ProductDiscount(bool Exists, int Id, string Description, int Amount, string BasketPromotionCode = "");

/// <summary>
/// Calls Discount.Grpc (<see cref="DiscountProtoService.DiscountProtoServiceClient"/>).
/// Aspire injects <c>Services:discount-grpc:http:0</c>; otherwise set <c>GrpcSettings:DiscountUrl</c>.
/// </summary>
public sealed class DiscountGrpcCouponService(
    DiscountProtoService.DiscountProtoServiceClient client,
    ILogger<DiscountGrpcCouponService> logger)
{
    /// <summary>Reads the current discount for a product. Returns <c>Exists=false</c> when
    /// the gRPC service responds with its "No Discount" sentinel.</summary>
    public async Task<ProductDiscount> GetDiscountAsync(string productName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return new ProductDiscount(false, 0, "", 0, "");

        try
        {
            var coupon = await client.GetDiscountAsync(
                new GetDiscountRequest { ProductName = productName.Trim() },
                cancellationToken: cancellationToken);

            // Discount.Grpc returns a sentinel CouponModel with Id=0 / Amount=0 when no row exists.
            var exists = coupon.Id > 0;
            return new ProductDiscount(exists, coupon.Id, coupon.Description ?? "", coupon.Amount, coupon.BasketPromotionCode ?? "");
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "GetDiscount gRPC failed for {ProductName}", productName);
            return new ProductDiscount(false, 0, "", 0, "");
        }
    }

    /// <summary>Standalone cart promotion codes from Discount.Grpc (e.g. SAVE10) for marketing surfaces.</summary>
    public async Task<IReadOnlyList<AdvertisedCartPromotionItem>> GetAdvertisedCartPromotionsAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await client.ListAdvertisedCartPromotionsAsync(
                new ListAdvertisedCartPromotionsRequest(),
                cancellationToken: cancellationToken);

            List<AdvertisedCartPromotionItem> list = [];
            foreach (var p in response.Promotions)
            {
                if (string.IsNullOrWhiteSpace(p.Code)) continue;
                list.Add(new AdvertisedCartPromotionItem(p.Code.Trim(), p.PercentOff));
            }

            return list;
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "ListAdvertisedCartPromotions gRPC failed");
            return Array.Empty<AdvertisedCartPromotionItem>();
        }
    }

    /// <summary>
    /// Bulk-loads every discount in one round-trip (or only those whose product name is in
    /// <paramref name="productNames"/> when non-null). Result is a dictionary keyed by product
    /// name (ordinal) so the admin grid can pre-fill rows without N+1 gRPC calls.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, ProductDiscount>> GetAllDiscountsAsync(
        IEnumerable<string>? productNames = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new GetAllDiscountsRequest();
            if (productNames is not null)
            {
                foreach (var name in productNames)
                {
                    if (!string.IsNullOrWhiteSpace(name))
                        request.ProductNames.Add(name.Trim());
                }
            }

            var response = await client.GetAllDiscountsAsync(request, cancellationToken: cancellationToken);
            var map = new Dictionary<string, ProductDiscount>(response.Coupons.Count, StringComparer.Ordinal);
            foreach (var c in response.Coupons)
            {
                if (string.IsNullOrEmpty(c.ProductName)) continue;
                map[c.ProductName] = new ProductDiscount(c.Id > 0, c.Id, c.Description ?? "", c.Amount, c.BasketPromotionCode ?? "");
            }
            return map;
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "GetAllDiscounts gRPC failed");
            return new Dictionary<string, ProductDiscount>(StringComparer.Ordinal);
        }
    }

    /// <summary>
    /// Atomically creates / updates many discounts in one gRPC round-trip. Each entry is matched
    /// to an existing coupon by product name (server side). Returns a friendly result message.
    /// </summary>
    public async Task<(bool Ok, string Message, int Created, int Updated)> BulkUpsertDiscountsAsync(
        IEnumerable<(string ProductName, string? Description, int Amount)> rows,
        CancellationToken cancellationToken = default)
    {
        var request = new BulkUpsertDiscountsRequest();
        foreach (var (name, description, amount) in rows)
        {
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (amount < 0 || amount > 100)
                return (false, $"Amount must be between 0 and 100 (got {amount} for '{name}').", 0, 0);

            request.Coupons.Add(new CouponModel
            {
                Id = 0,
                ProductName = name.Trim(),
                Description = (description ?? string.Empty).Trim(),
                Amount = amount,
            });
        }

        if (request.Coupons.Count == 0)
            return (false, "Nothing to save.", 0, 0);

        try
        {
            var response = await client.BulkUpsertDiscountsAsync(request, cancellationToken: cancellationToken);
            return (true,
                $"Saved {response.Coupons.Count} discount(s): {response.CreatedCount} created, {response.UpdatedCount} updated.",
                response.CreatedCount,
                response.UpdatedCount);
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "BulkUpsertDiscounts gRPC failed");
            var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? ex.Message : ex.Status.Detail;
            return (false, detail, 0, 0);
        }
    }

    /// <summary>Creates or updates the discount for <paramref name="productName"/>.</summary>
    public async Task<(bool Ok, string Message)> UpsertDiscountAsync(
        string productName,
        string description,
        int amount,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return (false, "Product name is required.");
        if (amount < 0 || amount > 100)
            return (false, "Amount must be between 0 and 100.");

        try
        {
            var existing = await GetDiscountAsync(productName, cancellationToken).ConfigureAwait(false);
            var coupon = new CouponModel
            {
                Id = existing.Exists ? existing.Id : 0,
                ProductName = productName.Trim(),
                Description = (description ?? string.Empty).Trim(),
                Amount = amount,
            };

            if (existing.Exists)
            {
                await client.UpdateDiscountAsync(
                    new UpdateDiscountRequest { Coupon = coupon },
                    cancellationToken: cancellationToken);
                return (true, $"Discount updated for '{productName.Trim()}' ({amount}%).");
            }

            await client.CreateDiscountAsync(
                new CreateDiscountRequest { Coupon = coupon },
                cancellationToken: cancellationToken);
            return (true, $"Discount created for '{productName.Trim()}' ({amount}%).");
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "Upsert discount failed for {ProductName}", productName);
            var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? ex.Message : ex.Status.Detail;
            return (false, detail);
        }
    }

    /// <summary>Kept for backward-compatibility with callers that want a pure "create" (no upsert).</summary>
    public async Task<(bool Ok, string Message)> CreateDiscountAsync(
        string productName,
        string description,
        int amount,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return (false, "Product name is required.");

        try
        {
            var request = new CreateDiscountRequest
            {
                Coupon = new CouponModel
                {
                    Id = 0,
                    ProductName = productName.Trim(),
                    Description = (description ?? string.Empty).Trim(),
                    Amount = amount,
                },
            };

            await client.CreateDiscountAsync(request, cancellationToken: cancellationToken);
            return (true, $"Discount created for product '{productName.Trim()}'.");
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "CreateDiscount gRPC failed for {ProductName}", productName);
            var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? ex.Message : ex.Status.Detail;
            return (false, detail);
        }
    }
}
