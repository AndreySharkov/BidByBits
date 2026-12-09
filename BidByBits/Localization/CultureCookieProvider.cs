using System.Globalization;
using Microsoft.AspNetCore.Localization;

namespace BidByBits.Localization;

/// <summary>
/// Reads the UI culture from the BidByBits.Culture cookie so the selected
/// language persists across requests.
///
/// The data/working culture is deliberately returned as invariant so that model
/// binding, decimal parsing and JSON serialization keep using "." as the decimal
/// separator regardless of the display language. (In bg-BG the decimal separator
/// is ",", which would otherwise break numeric form inputs like "49.99".)
/// </summary>
public class CultureCookieProvider : RequestCultureProvider
{
    public const string CookieName = "BidByBits.Culture";

    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        if (httpContext.Request.Cookies.TryGetValue(CookieName, out var culture) &&
            !string.IsNullOrEmpty(culture))
        {
            // Data culture stays invariant; only the UI (display) culture changes.
            return Task.FromResult(new ProviderCultureResult(
                culture: CultureInfo.InvariantCulture.Name,
                uiCulture: culture));
        }

        return Task.FromResult<ProviderCultureResult?>(null);
    }
}