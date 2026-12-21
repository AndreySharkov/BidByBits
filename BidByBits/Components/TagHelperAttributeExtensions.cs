using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BidByBits.Components;

/// <summary>
/// Case-insensitive name comparison for <see cref="TagHelperAttribute"/>,
/// used by the &lt;bbb-*&gt; helpers to filter their own attribute surface.
/// </summary>
internal static class TagHelperAttributeExtensions
{
    public static bool NameEquals(this TagHelperAttribute attr, string name) =>
        string.Equals(attr.Name, name, StringComparison.OrdinalIgnoreCase);
}
