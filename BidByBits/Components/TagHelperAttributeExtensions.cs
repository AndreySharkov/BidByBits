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

    /// <summary>
    /// Returns the caller-supplied class attribute (empty when absent) so a
    /// component can merge it with its base classes instead of discarding it.
    /// </summary>
    public static string CallerClass(this TagHelperContext context)
    {
        foreach (var attr in context.AllAttributes)
        {
            if (attr.NameEquals("class"))
                return attr.Value?.ToString() ?? string.Empty;
        }
        return string.Empty;
    }
}
