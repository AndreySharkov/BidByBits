using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BidByBits.Components;

/// <summary>
/// &lt;bbb-badge variant="urgent" live&gt;Изтича за 1 ч&lt;/bbb-badge&gt;
/// Variants: neutral | ghost | brand | buy | urgent | win | out (docs/DESIGN.md §4).
/// live adds a pulsing dot — color never carries meaning alone, the text does.
/// </summary>
[HtmlTargetElement("bbb-badge", Attributes = "variant")]
public class BbbBadgeTagHelper : TagHelper
{
    public string Variant { get; set; } = "neutral";

    /// <summary>Presence of the attribute enables the live pulse dot.</summary>
    [HtmlAttributeName("live")]
    public bool Live { get; set; }

    private static string VariantClasses(string variant) => variant switch
    {
        "ghost" => "bg-transparent text-muted ring-1 ring-edge",
        "brand" => "bg-brand-soft text-brand",
        "buy" => "bg-buy text-on-buy",
        "urgent" => "bg-urgent text-on-urgent",
        "win" => "bg-win text-on-win",
        "out" => "bg-out text-on-out",
        _ => "bg-surface2 text-muted ring-1 ring-edge",
    };

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.Attributes.SetAttribute(
            "class",
            string.Join(' ',
                "inline-flex items-center gap-1.5 rounded-md px-2 py-0.5 text-[11px] font-bold",
                VariantClasses(Variant),
                context.CallerClass()));

        if (Live)
        {
            output.PreContent.SetHtmlContent(
                """<span class="h-1.5 w-1.5 shrink-0 animate-pulse-dot rounded-full bg-current"></span>""");
        }

        foreach (var attr in context.AllAttributes)
        {
            if (attr.NameEquals("variant") || attr.NameEquals("live")) continue;
            if (!output.Attributes.ContainsName(attr.Name))
                output.Attributes.SetAttribute(attr.Name, attr.Value);
        }
    }
}