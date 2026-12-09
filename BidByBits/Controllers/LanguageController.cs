using BidByBits.Localization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace BidByBits.Controllers;

/// <summary>
/// Lets the user switch the UI language. Persists the choice in a cookie
/// (BidByBits.Culture) and returns them to the page they came from.
/// </summary>
public class LanguageController : Controller
{
    private static readonly HashSet<string> SupportedCultures = new(StringComparer.OrdinalIgnoreCase)
    {
        "bg-BG",
        "en-US"
    };

    // GET: /Language/Set?culture=en-US&returnUrl=/Items/Browse
    [HttpGet]
    public IActionResult Set(string culture, string? returnUrl)
    {
        if (!string.IsNullOrEmpty(culture) && SupportedCultures.Contains(culture))
        {
            Response.Cookies.Append(
                CultureCookieProvider.CookieName,
                culture,
                new CookieOptions
                {
                    HttpOnly = false, // readable by client-side code if ever needed
                    IsEssential = true,
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    SameSite = SameSiteMode.Lax
                });
        }

        // Only allow local return URLs to avoid open redirects.
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }
}