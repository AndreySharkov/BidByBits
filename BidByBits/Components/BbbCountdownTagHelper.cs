using System.Globalization;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BidByBits.Components;

/// <summary>
/// &lt;bbb-countdown end="2026-12-21T18:00:00Z" day-suffix="д" ended-text="Търгът приключи" /&gt;
/// Server seeds the remaining time; js/ui/countdown.js keeps it ticking, flips to
/// the urgent token under 1 hour and swaps in ended-text when the lot closes.
/// All numbers render in JetBrains Mono (DESIGN.md §2).
/// </summary>
[HtmlTargetElement("bbb-countdown", Attributes = "end")]
public class BbbCountdownTagHelper : TagHelper
{
    public DateTime End { get; set; }
    public string? DaySuffix { get; set; }
    public string? EndedText { get; set; }
    public string? Class { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.TagMode = TagMode.SelfClosing;
        output.Attributes.SetAttribute(
            "class",
            $"bbb-countdown font-mono font-semibold tabular-nums {Class ?? string.Empty}".Trim());
        output.Attributes.SetAttribute("data-bbb-countdown-end",
            End.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        if (DaySuffix is not null)
            output.Attributes.SetAttribute("data-day-suffix", DaySuffix);
        if (EndedText is not null)
            output.Attributes.SetAttribute("data-ended-text", EndedText);

        var remaining = End - DateTime.UtcNow;
        output.Content.SetHtmlContent(Format(remaining));

        foreach (var attr in context.AllAttributes)
        {
            if (attr.NameEquals("end") || attr.NameEquals("day-suffix")
                || attr.NameEquals("ended-text") || attr.NameEquals("class")) continue;
            if (!output.Attributes.ContainsName(attr.Name))
                output.Attributes.SetAttribute(attr.Name, attr.Value);
        }
    }

    private string Format(TimeSpan remaining)
    {
        if (remaining <= TimeSpan.Zero)
            return EndedText ?? "00:00:00";

        var ts = remaining.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        return remaining.TotalHours >= 24
            ? $"{remaining.Days}{DaySuffix ?? "d"} {ts}"
            : ts;
    }
}