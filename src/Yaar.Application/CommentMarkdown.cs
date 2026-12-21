using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Yaar.Application;

/// <summary>The Markdown of a comment on a finding – the comment on a decision and the comment on a missed problem –
/// with the same limits for every client (change change-finding-decision-area, D7): links only to <c>http://</c> and
/// <c>https://</c>, HTML shown as text, pictures not loaded but shown as a link.</summary>
public static partial class CommentMarkdown
{
    /// <summary>The longest text the preview of YAAR Web renders.</summary>
    public const int MaxPreviewLength = 20_000;

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseEmphasisExtras().UseAutoLinks().UseReferralLinks("noopener", "noreferrer").DisableHtml().Build();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Space();

    /// <summary>Whether <paramref name="url"/> may be a link: an absolute <c>http</c> or <c>https</c> address.</summary>
    public static bool IsAllowedLink(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    /// <summary>The comment as HTML: HTML in it is encoded text, a link to another address is its text, a picture is a
    /// link to it.</summary>
    public static string Html(string? markdown)
    {
        var document = Markdown.Parse(Normalized(markdown), Pipeline);
        foreach (var link in document.Descendants<LinkInline>().ToList())
        {
            if (link.IsImage)
            {
                var text = link.FirstChild is null ? link.Url ?? "" : Text(link);
                var replacement = IsAllowedLink(link.Url)
                    ? new LinkInline(link.Url!, "") { IsImage = false }
                    : null;
                if (replacement is not null)
                {
                    replacement.AppendChild(new LiteralInline("[picture: " + text + "]"));
                    link.ReplaceBy(replacement, copyChildren: false);
                }
                else
                {
                    link.ReplaceBy(new LiteralInline(text), copyChildren: false);
                }
            }
            else if (!IsAllowedLink(link.Url))
            {
                link.ReplaceBy(new LiteralInline(Text(link)), copyChildren: false);
            }
        }

        foreach (var auto in document.Descendants<AutolinkInline>().ToList())
        {
            if (auto.IsEmail || !IsAllowedLink(auto.Url))
            {
                auto.ReplaceBy(new LiteralInline(auto.Url));
            }
        }

        using var writer = new StringWriter();
        var renderer = new Markdig.Renderers.HtmlRenderer(writer);
        Pipeline.Setup(renderer);
        renderer.Render(document);
        writer.Flush();
        return writer.ToString();
    }

    /// <summary>Whether the comment has formatting – a link, a list, bold, code, a heading, a quote: then a preview shows
    /// how it will look. Plain sentences have none.</summary>
    public static bool HasFormatting(string? markdown)
    {
        var document = Markdown.Parse(Normalized(markdown), Pipeline);
        return document.Descendants<Block>().Any(b => b is not ParagraphBlock)
            || document.Descendants<Inline>().Any(i => i is not (LiteralInline or LineBreakInline or ContainerInline) || i is EmphasisInline or LinkInline);
    }

    /// <summary>The comment on one line for tables, tooltips and the log: the lines joined by spaces, the Markdown kept.</summary>
    public static string Plain(string? text) => Space().Replace(text ?? "", " ").Trim();

    /// <summary>The <c>http</c> and <c>https</c> addresses the comment links, in their order, each once.</summary>
    public static IReadOnlyList<string> Links(string? markdown)
    {
        var document = Markdown.Parse(Normalized(markdown), Pipeline);
        return [.. document.Descendants<Inline>()
            .Select(i => i switch { LinkInline link => link.Url, AutolinkInline auto when !auto.IsEmail => auto.Url, _ => null })
            .Where(IsAllowedLink).Select(u => u!).Distinct(StringComparer.Ordinal)];
    }

    private static string Normalized(string? markdown) => (markdown ?? "").Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string Text(ContainerInline container) => string.Concat(container.Descendants<LiteralInline>().Select(l => l.Content.ToString())
        .Concat(container.Descendants<CodeInline>().Select(c => c.Content)));
}
