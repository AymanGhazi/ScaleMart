using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace Management.API.Infrastructure.Ordering;

public sealed class OrderingCustomerRegistrationClient(
    HttpClient httpClient,
    IOptions<OrderingRegistrationOptions> options,
    ILogger<OrderingCustomerRegistrationClient> logger) : IOrderingCustomerRegistrationClient
{
    public async Task<bool> TryCreateCustomerAsync(Guid customerId, string name, string email, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "customers");
            var key = options.Value.InternalApiKey;
            if (!string.IsNullOrEmpty(key))
                request.Headers.TryAddWithoutValidation("X-Registration-Key", key);

            request.Content = JsonContent.Create(new { customerId, name, email });

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning(
                    "Ordering customer mirror failed: status={Status} body={Body}",
                    (int)response.StatusCode,
                    body);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ordering customer mirror threw for customerId={CustomerId}.", customerId);
            return false;
        }
    }
}
