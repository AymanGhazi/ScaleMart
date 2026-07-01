using System.Globalization;
using catalog.API.Configuration;
using catalog.API.Exceptions;
using catalog.API.Models;
using Discount.Grpc;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.VectorData;

namespace catalog.API.Products.Services;

public record GetSupportProductQuery(string query) : IQuery<GetSupportProductResult>;
public class GetSupportProductQueryValidator : AbstractValidator<GetSupportProductQuery>
{
    public GetSupportProductQueryValidator()
    {
        RuleFor(x => x.query).NotEmpty().WithMessage(" query is Required");
    }
}
public record GetSupportProductResult(string Response) : IQuery<GetSupportProductQuery>;


public class GetSupportProductHandler(
    IDocumentSession session,
    IChatClient chatClient,
    IOptions<StorefrontOptions> storefrontOptions,
    ILogger<GetSupportProductHandler> logger,
    IServiceProvider services) : IQueryHandler<GetSupportProductQuery, GetSupportProductResult>
{
    public async Task<GetSupportProductResult> Handle(GetSupportProductQuery request, CancellationToken cancellationToken)
    {
        try
        {
            var products = await session.Query<Product>()
                          .Select(p => new { p.Id, p.Name, p.Price })
                          .ToListAsync(cancellationToken);

            var baseUrl = (storefrontOptions.Value.PublicBaseUrl ?? "").Trim().TrimEnd('/');

            // Best-effort enrichment with discount + cart promotion data; never block the chat answer
            // if Discount.Grpc is unavailable or not configured.
            var (couponByName, advertisedPromos) = await TryFetchDiscountsAsync(
                products.Select(p => p.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList(),
                cancellationToken);

            var egp = CultureInfo.GetCultureInfo("ar-EG");
            string productCatalog = products.Count == 0
                ? "- (No products available)"
                : string.Join("\n", products.Select(p =>
                {
                    var line = $"- Id:{p.Id} Name:\"{p.Name}\" Price:{p.Price.ToString("N2", egp)} EGP";
                    if (couponByName.TryGetValue(p.Name, out var c) && c.Amount > 0)
                    {
                        line += $" Discount:{c.Amount}% off";
                        if (!string.IsNullOrWhiteSpace(c.PromoCode))
                            line += $" PromoCode:{c.PromoCode}";
                        if (!string.IsNullOrWhiteSpace(c.Description))
                            line += $" CouponNote:\"{c.Description}\"";
                    }
                    return line;
                }));

            var promotionsSection = advertisedPromos.Count == 0
                ? "- (No active cart promotion codes)"
                : string.Join("\n", advertisedPromos.Select(p => $"- Code:{p.Code} PercentOff:{p.PercentOff}"));

            var linkInstructions = string.IsNullOrEmpty(baseUrl)
                ? """
             Product link format: use a relative URL on its own line so shoppers can open the product page on the storefront:
               Link: /product/<Id>
             Use the exact Guid Id from the catalog line for <Id>. Example:
               Link: /product/3fa85f64-5717-4562-b3fc-2c963f66afa6
             """
                : $"""
             Product link format: use the storefront base URL below (no trailing slash) plus /product/ followed by the catalog product Id on its own line:
               Link: {baseUrl}/product/<use the Guid Id from the catalog>
             Use the exact Guid Id from the catalog. Example:
               Link: {baseUrl}/product/3fa85f64-5717-4562-b3fc-2c963f66afa6
             """;

            var systemPrompt = $"""
             You are a friendly sales and shopping assistant for this eCommerce storefront.

             Rules:
             1. Only help with shopping and this store: product questions, comparisons, sizing or fit hints only when inferable from the catalog, general checkout questions (high level), and how to choose an item from our catalog. Do not give legal, medical, or financial advice. If the user asks something unrelated to shopping or our products, say exactly: "I only help with questions about our store and products."
             2. Be concise, professional, and easy to skim. A little light humor is fine when it fits.
             3. All prices are in Egyptian pounds (EGP). When you mention a price, say EGP or Egyptian pounds so shoppers are not confused.
             4. You only know what is in the product catalog below—no live inventory, no real order or payment status. If you lack information, say exactly: "I don't know that."
             5. Do not pretend to remember earlier messages; treat each reply as standalone.
             6. Discounts and promotions:
                - A product line that includes "Discount:<N>% off" is currently on sale; you may mention the percent off and (if listed) the PromoCode.
                - "PromoCode" on a product line is a product-tied basket code; "Active Cart Promotions" lists store-wide basket codes (apply at cart).
                - Never invent or alter discount percentages or promo codes. If the shopper asks about deals and there are none in the data below, say exactly: "I don't know that."
             7. When it makes sense (most product or “what should I buy?” questions), end with ONE relevant product from the catalog below.
                - Prefer a discounted item when the shopper is hunting for deals; otherwise pick the best match for intent.
                - Use exactly two trailing lines in this order:
                  Recommendation: <Product Name> - <Price> EGP
             {linkInstructions}
             8. Never invent products, prices, discounts, Ids, or links that are not listed in the catalog.

             Product Catalog:
             {productCatalog}

             Active Cart Promotions:
             {promotionsSection}
             """;

            var chatHistory = new List<ChatMessage>
             {
                 new(ChatRole.System, systemPrompt),
                 new(ChatRole.User, request.query)
             };

            var response = await chatClient.GetResponseAsync(chatHistory, cancellationToken: cancellationToken);

            return new GetSupportProductResult(response.Text ?? "No description available.");
        }
        catch (ProductSupportException ex)
        {

            return new GetSupportProductResult($"Error: {ex.Message}");

        }

    }

    private async Task<(Dictionary<string, CouponInfo> CouponByName, List<AdvertisedCartPromotion> Advertised)>
        TryFetchDiscountsAsync(List<string> productNames, CancellationToken cancellationToken)
    {
        var couponByName = new Dictionary<string, CouponInfo>(StringComparer.OrdinalIgnoreCase);
        var advertised = new List<AdvertisedCartPromotion>();

        var grpc = services.GetService<DiscountProtoService.DiscountProtoServiceClient>();
        if (grpc is null)
            return (couponByName, advertised);

        try
        {
            if (productNames.Count > 0)
            {
                var req = new GetAllDiscountsRequest();
                req.ProductNames.AddRange(productNames);
                var resp = await grpc.GetAllDiscountsAsync(req, cancellationToken: cancellationToken);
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
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Support AI: failed to fetch product discounts; continuing without them.");
        }

        try
        {
            var advResp = await grpc.ListAdvertisedCartPromotionsAsync(
                new ListAdvertisedCartPromotionsRequest(), cancellationToken: cancellationToken);
            advertised.AddRange(advResp.Promotions);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Support AI: failed to fetch advertised cart promotions; continuing without them.");
        }

        return (couponByName, advertised);
    }

    private sealed record CouponInfo(int Amount, string Description, string? PromoCode);
}
