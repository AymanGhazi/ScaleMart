namespace catalog.API.Configuration;

public class StorefrontOptions
{
    public const string SectionName = "Storefront";

    /// <summary>
    /// Public base URL of the shopping storefront (no trailing slash), e.g. https://shop.example.com.
    /// If empty, the assistant is told to use relative product links only (/product/{id}).
    /// </summary>
    public string PublicBaseUrl { get; set; } = "";
}
