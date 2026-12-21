using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BidByBits.Components;

/// <summary>
/// &lt;bbb-button variant="primary" size="md" href="/items"&gt;Текст&lt;/bbb-button&gt;
/// Renders an &lt;a&gt; when href is set, otherwise a &lt;button&gt; (submit by default).
/// Variants: primary | secondary | ghost | buy | danger | cta (docs/DESIGN.md §4).
/// </summary>
[HtmlTargetElement("bbb-button")]
public class BbbButtonTagHelper : TagHelper
{
    public string Variant { get; set; } = "primary";
    public string Size { get; set; } = "md";
    public string? Href { get; set; }
    public string? Type { get; set; }
    public bool Loading { get; set; }
    public string? AriaLabel { get; set; }

    private const string BaseClasses =
        "inline-flex cursor-pointer items-center justify-center gap-2 rounded-lg font-semibold " +
        "transition-all duration-200 select-none " +
        "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand " +
        "active:scale-[.98] disabled:pointer-events-none disabled:opacity-50 " +
        "motion-reduce:transition-none motion-reduce:active:scale-100";

    private static string VariantClasses(string variant) => variant switch
    {
        "secondary" => "border border-edge bg-surface text-ink hover:border-brand hover:text-brand",
        "ghost" => "text-ink hover:bg-brand-soft hover:text-brand",
        "buy" => "bg-buy text-on-buy hover:opacity-90",
        "danger" => "bg-out text-on-out hover:opacity-90",
        "cta" => "bg-ink text-canvas hover:opacity-90",
        // brand-fill keeps white labels >= 4.5:1 in both themes (DESIGN.md §3).
        _ => "bg-brand-fill text-on-brand hover:bg-brand-fill-hover shadow-sm",
    };

    private static string SizeClasses(string size) => size switch
    {
        "sm" => "px-3.5 py-2 text-[13px]",
        "lg" => "px-6 py-3 text-[15px]",
        _ => "px-5 py-2.5 text-sm",
    };

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = Href is null ? "button" : "a";

        var classes = string.Join(' ',
            BaseClasses, VariantClasses(Variant), SizeClasses(Size), context.CallerClass());
        output.Attributes.SetAttribute("class", classes);

        if (Href is not null)
            output.Attributes.SetAttribute("href", Href);
        else
            output.Attributes.SetAttribute("type", Type ?? "submit");

        if (AriaLabel is not null)
            output.Attributes.SetAttribute("aria-label", AriaLabel);

        if (Loading)
        {
            output.Attributes.SetAttribute("disabled", "disabled");
            output.Attributes.SetAttribute("aria-busy", "true");
            output.PreContent.SetHtmlContent(
                """<svg class="h-4 w-4 shrink-0 animate-spin" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M21 12a9 9 0 1 1-6.219-8.56"/></svg>""");
        }

        // Preserve caller-supplied attributes (id, name, value, data-*, disabled…).
        foreach (var attr in context.AllAttributes)
        {
            if (attr.NameEquals("variant") || attr.NameEquals("size") || attr.NameEquals("href")
                || attr.NameEquals("type") || attr.NameEquals("loading") || attr.NameEquals("aria-label"))
                continue;
            if (!output.Attributes.ContainsName(attr.Name))
                output.Attributes.SetAttribute(attr.Name, attr.Value);
        }
    }
}