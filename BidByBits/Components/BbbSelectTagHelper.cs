using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BidByBits.Components;

/// <summary>
/// &lt;bbb-select required-message="…"&gt;&lt;select …&gt;…&lt;/select&gt;&lt;/bbb-select&gt;
/// Custom dropdown widget for form selects (docs/DESIGN.md §4).
/// The native &lt;select&gt; stays the source of truth (form binding,
/// validation, no-JS fallback); dropdown.js enhances it into an accessible
/// listbox (button trigger + popup) and hides the native control. The widget
/// copies the select's own field classes onto the trigger, so it always
/// matches the surrounding form styling. Optional `required-message`
/// (localized, passed by the view) feeds the empty-required error line.
/// </summary>
[HtmlTargetElement("bbb-select")]
public class BbbSelectTagHelper : TagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "div";
        output.Attributes.SetAttribute(
            "class",
            string.Join(' ', "bbb-select", context.CallerClass()));
        output.Attributes.SetAttribute("data-bbb-select", "true");

        // Preserve caller-supplied attributes (required-message, data-*, …).
        foreach (var attr in context.AllAttributes)
        {
            if (attr.NameEquals("class")) continue;
            if (!output.Attributes.ContainsName(attr.Name))
                output.Attributes.SetAttribute(attr.Name, attr.Value);
        }
    }
}
