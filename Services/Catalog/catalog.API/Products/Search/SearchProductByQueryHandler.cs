using System.Text;
using Discount.Grpc;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.VectorData;

namespace catalog.API.Products.Search
{
    public record SearchProductByQuery(string query) : IQuery<SearchProductByQueryResult>;
    public class SearchProductByQueryValidator : AbstractValidator<SearchProductByQuery>
    {
        public SearchProductByQueryValidator()
        {
            RuleFor(x => x.query).NotEmpty().WithMessage(" query is Required");
        }
    }
    public record SearchProductByQueryResult(List<Product> products) : IQuery<SearchProductByQuery>;


    public class SearchProductByQueryHandler(
        IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
        VectorStoreCollection<Guid, ProductVector> productVectorCollection,
        IDocumentSession session,
        IServiceProvider services,
        ILogger<SearchProductByQueryHandler> logger) :
        IQueryHandler<SearchProductByQuery, SearchProductByQueryResult>
    {
        public async Task<SearchProductByQueryResult> Handle(SearchProductByQuery request, CancellationToken cancellationToken)
        {
            if (!await productVectorCollection.CollectionExistsAsync())
            {
                await InitEmbeddingAsync(cancellationToken);
            }

            var sanitizedQuery = SanitizeSearchQuery(request.query);
            if (string.IsNullOrEmpty(sanitizedQuery))
            {
                return new SearchProductByQueryResult([]);
            }

            var queryEmbedding = await embeddingGenerator.GenerateVectorAsync(sanitizedQuery);

            var results = productVectorCollection.SearchAsync(queryEmbedding, 10);

            List<Product> products = [];
            await foreach (var resultItem in results)
            {
                products.Add(new Product
                {
                    Id = resultItem.Record.Id,
                    Name = resultItem.Record.Name,
                    Description = resultItem.Record.Description,
                    Price = (decimal)resultItem.Record.Price,
                    ImageFile = resultItem.Record.ImageFile
                });
            }

            return new SearchProductByQueryResult(products);
        }

        private async Task InitEmbeddingAsync(CancellationToken cancellationToken)
        {
            await productVectorCollection.EnsureCollectionExistsAsync();

            var products = await session.Query<Product>().ToListAsync(cancellationToken);

            var (couponByName, advertisedCodes) = await TryFetchDiscountSnapshotAsync(cancellationToken);

            var promoSummary = advertisedCodes.Count > 0
                ? $" Active store promo codes (basket-level deals, sale, offers): {string.Join(", ", advertisedCodes)}."
                : string.Empty;

            foreach (var product in products)
            {
                var discountText = string.Empty;
                if (couponByName.TryGetValue(product.Name, out var c) && c.Amount > 0)
                {
                    // Repeat "sale / discount / deal / promo / offer" wording so semantic search
                    // surfaces this product for shopper queries like "what's on sale" or "any deals".
                    discountText = $" On sale: {c.Amount}% discount, deal, promo, offer.";
                    if (!string.IsNullOrWhiteSpace(c.Description))
                        discountText += $" Coupon note: {c.Description}.";
                    if (!string.IsNullOrWhiteSpace(c.PromoCode))
                        discountText += $" Promo code: {c.PromoCode}.";
                }

                var productInfo =
                    $"[{product.Name}] is a product that costs [{product.Price}] and is described as [{product.Description}].{discountText}{promoSummary}";

                var productVector = new ProductVector
                {
                    Id = product.Id,
                    Name = product.Name,
                    Description = product.Description,
                    Price = (double)product.Price,
                    ImageFile = product.ImageFile,
                    Vector = await embeddingGenerator.GenerateVectorAsync(productInfo)
                };

                await productVectorCollection.UpsertAsync(productVector);
            }
        }

        /// <summary>
        /// Strips control / escape-style characters and all whitespace before embedding to reduce injection and odd inputs.
        /// </summary>
        private static string SanitizeSearchQuery(string query)
        {
            if (string.IsNullOrEmpty(query))
                return string.Empty;

            var sb = new StringBuilder(query.Length);
            foreach (var rune in query.EnumerateRunes())
            {
                if (Rune.IsControl(rune))
                    continue;
                if (Rune.IsWhiteSpace(rune))
                    continue;
                sb.Append(rune.ToString());
            }

            return sb.ToString();
        }

        /// <summary>
        /// Best-effort snapshot from Discount.Grpc: all per-product coupons keyed by product name,
        /// plus advertised cart-level promotion codes. Returns empty results if the gRPC client is
        /// not registered or the call fails — embedding indexing must still proceed.
        /// </summary>
        private async Task<(Dictionary<string, CouponInfo> CouponByName, List<string> AdvertisedCodes)>
            TryFetchDiscountSnapshotAsync(CancellationToken cancellationToken)
        {
            var couponByName = new Dictionary<string, CouponInfo>(StringComparer.OrdinalIgnoreCase);
            var advertisedCodes = new List<string>();

            var grpc = services.GetService<DiscountProtoService.DiscountProtoServiceClient>();
            if (grpc is null)
                return (couponByName, advertisedCodes);

            try
            {
                var resp = await grpc.GetAllDiscountsAsync(new GetAllDiscountsRequest(), cancellationToken: cancellationToken);
                foreach (var c in resp.Coupons)
                {
                    if (string.IsNullOrWhiteSpace(c.ProductName) || c.Amount <= 0)
                        continue;
                    couponByName[c.ProductName] = new CouponInfo(
                        c.Amount,
                        c.Description ?? string.Empty,
                        string.IsNullOrWhiteSpace(c.BasketPromotionCode) ? null : c.BasketPromotionCode);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Search indexing: failed to fetch product discounts; embeddings will omit discount keys.");
            }

            try
            {
                var advResp = await grpc.ListAdvertisedCartPromotionsAsync(
                    new ListAdvertisedCartPromotionsRequest(), cancellationToken: cancellationToken);
                advertisedCodes.AddRange(advResp.Promotions
                    .Where(p => !string.IsNullOrWhiteSpace(p.Code))
                    .Select(p => p.Code));
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Search indexing: failed to fetch advertised cart promotions; embeddings will omit promo codes.");
            }

            return (couponByName, advertisedCodes);
        }

        private sealed record CouponInfo(int Amount, string Description, string? PromoCode);
    }
}
