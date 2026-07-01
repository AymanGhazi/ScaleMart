using System.Globalization;

namespace Shopping.Web;

/// <summary>
/// All displayed prices are Egyptian pounds (<b>EGP</b>). Uses <c>en-EG</c> / <c>ar-EG</c> so amounts follow
/// Egypt’s currency formatting while respecting UI language—without letting a generic Arabic locale apply
/// non-EGP currency patterns.
/// </summary>
public static class CurrencyDisplay
{
    private static CultureInfo EgyptianMoneyCulture =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar", StringComparison.OrdinalIgnoreCase)
            ? CultureInfo.GetCultureInfo("ar-EG")
            : CultureInfo.GetCultureInfo("en-EG");

    public static string Format(decimal amount) =>
        decimal.Round(amount, 2, MidpointRounding.AwayFromZero).ToString("C", EgyptianMoneyCulture);

    public static string FormatWhole(decimal amount) =>
        decimal.Round(amount, 0, MidpointRounding.AwayFromZero).ToString("C0", EgyptianMoneyCulture);
}
