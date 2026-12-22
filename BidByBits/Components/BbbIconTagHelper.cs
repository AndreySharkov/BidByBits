using System.Diagnostics;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BidByBits.Components;

/// <summary>
/// &lt;bbb-icon name="gavel" class="h-5 w-5" /&gt; — inline SVG from the central
/// registry (docs/DESIGN.md §7). Decorative by default (aria-hidden); pass
/// aria-label + role="img" for icon-only buttons. Unknown names fall back to
/// "info" and log in Debug so mistakes surface without breaking the page.
/// </summary>
[HtmlTargetElement("bbb-icon", Attributes = "name")]
public class BbbIconTagHelper : TagHelper
{
    public string Name { get; set; } = string.Empty;

    /// <summary>Binds to the class attribute; defaults to h-5 w-5 shrink-0.</summary>
    public string? Class { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!Icons.TryGet(Name, out var svg))
        {
            Debug.WriteLine($"[bbb-icon] Unknown icon '{Name}' — falling back to 'info'.");
            svg = Icons.Get(Name);
        }

        output.TagName = "svg";
        // StartTagAndEndTag (not SelfClosing) — a self-closing output drops the
        // child Content set below, leaving an empty <svg />.
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("viewBox", "0 0 24 24");
        output.Attributes.SetAttribute("fill", "none");
        output.Attributes.SetAttribute("stroke", "currentColor");
        output.Attributes.SetAttribute("stroke-width", "2");
        output.Attributes.SetAttribute("stroke-linecap", "round");
        output.Attributes.SetAttribute("stroke-linejoin", "round");
        output.Attributes.SetAttribute("class", Class ?? "h-5 w-5 shrink-0");
        output.Attributes.SetAttribute("aria-hidden", "true");
        output.Content.SetHtmlContent(svg);

        // Preserve caller-supplied attributes (id, data-*, style, aria-label…).
        foreach (var attr in context.AllAttributes)
        {
            if (attr.NameEquals("name") || attr.NameEquals("class")) continue;
            if (!output.Attributes.ContainsName(attr.Name))
                output.Attributes.SetAttribute(attr.Name, attr.Value);
        }
    }
}