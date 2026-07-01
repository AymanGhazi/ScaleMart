namespace Management.API.Infrastructure.Ordering;

public sealed class OrderingRegistrationOptions
{
    /// <summary>Optional shared secret; must match Ordering <c>Registration:InternalApiKey</c> when set.</summary>
    public string? InternalApiKey { get; set; }

    /// <summary>
    /// Override base URL when not running under Aspire service discovery (e.g. local IIS).
    /// Otherwise uses <c>https+http://ordering-api</c>.
    /// </summary>
    public string? BaseUrl { get; set; }
}
