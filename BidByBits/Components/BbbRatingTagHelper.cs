using System.Globalization;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BidByBits.Components;

/// <summary>
/// &lt;bbb-rating value="4.5" size="md" /&gt; — read-only star rating.
/// Renders an outline row with a filled row clipped to the exact percentage,
/// so halves and arbitrary averages (4.37) display correctly. role="img" with
/// a localized aria-label supplied by the caller.
/// </summary>
[HtmlTargetElement("bbb-rating", Attributes = "value")]
public class BbbRatingTagHelper : TagHelper
{
    public double Value { get; set; }
    public string Size { get; set; } = "sm";
    public string? AriaLabel { get; set; }
    public string? Class { get; set; }

    private const string StarPath =
        "M12 2l3.09 6.26L22 9.27l-5 4.87 1.18 6.88L12 17.77l-6.18 3.25L7 14.14 2 9.27l6.91-1.01z";

    private static string SizeClasses(string size) => size switch
    {
        "md" => "h-[18px] w-[18px]",
        "lg" => "h-6 w-6",
        _ => "h-3.5 w-3.5",
    };

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var clamped = Math.Clamp(Value, 0, 5);
        var percent = clamped / 5.0 * 100.0;
        var size = SizeClasses(Size);

        var outline = string.Concat(Enumerable.Repeat(
            $"""<svg class="{size} shrink-0 text-faint" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" aria-hidden="true"><path d="{StarPath}"/></svg>""", 5));

        var filled = string.Concat(Enumerable.Repeat(
            $"""<svg class="{size} shrink-0" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="{StarPath}"/></svg>""", 5));

        var label = AriaLabel ?? clamped.ToString("0.##", CultureInfo.InvariantCulture);

        output.TagName = "span";
        output.Attributes.SetAttribute("class", $"bbb-rating relative inline-flex items-center gap-0.5 {Class ?? string.Empty}".Trim());
        output.Attributes.SetAttribute("role", "img");
        output.Attributes.SetAttribute("aria-label", label);
        output.Content.SetHtmlContent($"""
            <span class="inline-flex items-center gap-0.5">{outline}</span>
            <span class="absolute inset-0 overflow-hidden" style="width:{percent.ToString("0.##", CultureInfo.InvariantCulture)}%">
                <span class="inline-flex w-max items-center gap-0.5 text-star">{filled}</span>
            </span>
            """);
    }
}