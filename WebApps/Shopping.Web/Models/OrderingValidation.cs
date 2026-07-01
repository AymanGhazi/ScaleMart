namespace Shopping.Web.Models;

/// <summary>
/// Mirrors Ordering.Infrastructure fluent limits (Order / Customer / catalog product name)
/// so Shopping.Web validation stays aligned with persisted shape.
/// </summary>
public static class OrderingValidation
{
    public const int OrderNameMaxLength = 100;

    public const int AddressFirstLastNameMaxLength = 50;
    public const int AddressEmailMaxLength = 50;
    public const int AddressLineMaxLength = 180;
    public const int AddressStateCountryMaxLength = 50;
    public const int AddressZipCodeMaxLength = 5;

    public const int PaymentCardNameMaxLength = 50;
    public const int PaymentCardNumberMaxLength = 24;
    /// <summary>MM/YY inclusive of slash (e.g. 12/30).</summary>
    public const int PaymentExpirationMaxLength = 5;
    public const int PaymentCvvMaxLength = 3;

    public const int CustomerDisplayNameMaxLength = 100;
    public const int CustomerEmailMaxLength = 255;

    public const int CatalogProductNameMaxLength = 100;
}
