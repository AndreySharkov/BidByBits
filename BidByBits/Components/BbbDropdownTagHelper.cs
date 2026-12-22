using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BidByBits.Components;

/// <summary>
/// &lt;bbb-dropdown&gt;&lt;summary&gt;…&lt;/summary&gt;&lt;div class="bbb-dropdown-menu"&gt;…&lt;/div&gt;&lt;/bbb-dropdown&gt;
/// Custom menu dropdown widget (docs/DESIGN.md §4). Renders a &lt;details&gt;
/// so the menu degrades to a native disclosure without JS; dropdown.js adds
/// aria-expanded sync, arrow-key navigation and outside-click/Escape
/// dismissal. The caller writes the &lt;summary&gt; trigger (give its chevron
/// the `bbb-dropdown-chevron` class so it rotates on open) and a
/// &lt;div class="bbb-dropdown-menu"&gt; popup — the contract class carries the
/// positioning/chrome, not the view.
/// </summary>
[HtmlTargetElement("bbb-dropdown")]
public class BbbDropdownTagHelper : TagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "details";
        output.Attributes.SetAttribute(
            "class",
            string.Join(' ', "bbb-dropdown", context.CallerClass()));
        output.Attributes.SetAttribute("data-bbb-dropdown", "true");

        // Preserve caller-supplied attributes (id, data-*, …).
        foreach (var attr in context.AllAttributes)
        {
            if (attr.NameEquals("class")) continue;
            if (!output.Attributes.ContainsName(attr.Name))
                output.Attributes.SetAttribute(attr.Name, attr.Value);
        }
    }
}
