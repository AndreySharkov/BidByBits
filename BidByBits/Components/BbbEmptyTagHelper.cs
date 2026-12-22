using System.Net;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace BidByBits.Components;

/// <summary>
/// &lt;bbb-empty icon="package" title="Няма обяви" text="…"&gt;
///     &lt;bbb-button …&gt;Създай първата&lt;/bbb-button&gt;
/// &lt;/bbb-empty&gt;
/// Empty states are invitations to act, not apologies (DESIGN.md §8). The child
/// content is rendered as the call-to-action slot below the message.
/// </summary>
[HtmlTargetElement("bbb-empty")]
public class BbbEmptyTagHelper : TagHelper
{
    public string Icon { get; set; } = "package";
    public string Title { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "div";
        output.Attributes.SetAttribute(
            "class",
            string.Join(' ',
                "flex flex-col items-center justify-center rounded-lg border border-edge bg-surface px-6 py-14 text-center shadow-card",
                context.CallerClass()));

        var iconSvg = Icons.Get(Icon);
        var title = WebUtility.HtmlEncode(Title);
        var text = string.IsNullOrEmpty(Text)
            ? string.Empty
            : $"""<p class="mt-2 max-w-sm text-sm leading-relaxed text-muted">{WebUtility.HtmlEncode(Text)}</p>""";

        // PreContent renders inside the element, before the child content (the CTA slot).
        output.PreContent.SetHtmlContent($$"""
            <span class="mb-4 flex h-12 w-12 items-center justify-center rounded-md bg-brand-soft text-brand">
                <svg class="h-6 w-6" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">[[ICON]]</svg>
            </span>
            <h3 class="font-display font-bold tracking-tight text-xl text-ink">[[TITLE]]</h3>
            [[TEXT]]
            """.Replace("[[ICON]]", iconSvg).Replace("[[TITLE]]", title).Replace("[[TEXT]]", text));

        foreach (var attr in context.AllAttributes)
        {
            if (attr.NameEquals("icon") || attr.NameEquals("title") || attr.NameEquals("text")) continue;
            if (!output.Attributes.ContainsName(attr.Name))
                output.Attributes.SetAttribute(attr.Name, attr.Value);
        }
    }
}