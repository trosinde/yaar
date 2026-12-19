using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MdBlock = Markdig.Syntax.Block;
using MdInline = Markdig.Syntax.Inlines.Inline;
using MdCell = Markdig.Extensions.Tables.TableCell;
using MdRow = Markdig.Extensions.Tables.TableRow;
using MdTable = Markdig.Extensions.Tables.Table;
using WpfBlock = System.Windows.Documents.Block;
using WpfInline = System.Windows.Documents.Inline;
using WpfTable = System.Windows.Documents.Table;

namespace Yade.Manager.Views;

/// <summary>Shows Markdown as formatted text: headings, paragraphs, bold and italic, inline code, links, lists, quotes,
/// tables and code blocks with syntax colours (<see cref="CodeView"/>). The content comes from the core unchanged; only
/// the display is the manager's (owner test 19.12.2026: Markdown was shown as raw text). Links open in the browser,
/// http and https only.</summary>
public sealed class MarkdownView : FlowDocumentScrollViewer
{
    public static readonly DependencyProperty MarkdownProperty = DependencyProperty.Register(
        nameof(Markdown), typeof(string), typeof(MarkdownView), new PropertyMetadata("", (d, _) => ((MarkdownView)d).Render()));

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables().UseEmphasisExtras().UseAutoLinks().UseYamlFrontMatter().Build();

    public MarkdownView()
    {
        // The page scrolls; the view takes the height of its content.
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        IsToolBarVisible = false;
        Focusable = false;
        Render();
    }

    public string Markdown
    {
        get => (string)GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    private void Render()
    {
        var document = new FlowDocument
        {
            PagePadding = new Thickness(0),
            FontFamily = (FontFamily)FindResourceOrDefault("UiFont", new FontFamily("Segoe UI")),
            FontSize = 14,
            TextAlignment = TextAlignment.Left,
        };
        document.SetResourceReference(FlowDocument.ForegroundProperty, "TextBrush");
        var parsed = Markdig.Markdown.Parse(Markdown ?? "", Pipeline);
        foreach (var block in parsed)
        {
            if (Convert(block) is { } converted)
            {
                document.Blocks.Add(converted);
            }
        }

        Document = document;
    }

    private object FindResourceOrDefault(string key, object fallback) => TryFindResource(key) ?? fallback;

    private WpfBlock? Convert(MdBlock block)
    {
        switch (block)
        {
            case HeadingBlock heading:
                var title = new Paragraph { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) };
                title.FontSize = heading.Level switch { 1 => 22, 2 => 18, 3 => 16, _ => 14 };
                AddInlines(title.Inlines, heading.Inline);
                return title;
            case ParagraphBlock paragraph:
                var text = new Paragraph { Margin = new Thickness(0, 0, 0, 8) };
                AddInlines(text.Inlines, paragraph.Inline);
                return text;
            case ListBlock list:
                var result = new List { MarkerStyle = list.IsOrdered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(20, 0, 0, 0) };
                foreach (var item in list.OfType<ListItemBlock>())
                {
                    var listItem = new ListItem();
                    foreach (var inner in item)
                    {
                        if (Convert(inner) is { } converted)
                        {
                            if (converted is Paragraph p)
                            {
                                p.Margin = new Thickness(0, 0, 0, 2);
                            }

                            listItem.Blocks.Add(converted);
                        }
                    }

                    result.ListItems.Add(listItem);
                }

                return result;
            case QuoteBlock quote:
                var section = new Section { Padding = new Thickness(10, 0, 0, 0), BorderThickness = new Thickness(3, 0, 0, 0), Margin = new Thickness(0, 0, 0, 8) };
                section.SetResourceReference(Section.BorderBrushProperty, "CardBorderBrush");
                foreach (var inner in quote)
                {
                    if (Convert(inner) is { } converted)
                    {
                        section.Blocks.Add(converted);
                    }
                }

                return section;
            case FencedCodeBlock fenced:
                return Code(fenced.Lines.ToString(), fenced.Info);
            case CodeBlock code:
                return Code(code.Lines.ToString(), null);
            case MdTable table:
                return Table(table);
            case ThematicBreakBlock:
                var line = new Paragraph { BorderThickness = new Thickness(0, 0, 0, 1), Margin = new Thickness(0, 4, 0, 8) };
                line.SetResourceReference(Paragraph.BorderBrushProperty, "CardBorderBrush");
                return line;
            case HtmlBlock html when html.Lines.ToString().TrimStart().StartsWith("<!--", StringComparison.Ordinal):
                return null; // comments such as the generator marker of a wiki page
            case HtmlBlock html:
                // No HTML is rendered; it is shown as text so nothing is executed or hidden.
                return new Paragraph(new Run(html.Lines.ToString())) { Margin = new Thickness(0, 0, 0, 8) };
            default:
                return null;
        }
    }

    private static BlockUIContainer Code(string text, string? language) =>
        new(new CodeView { Code = text.TrimEnd('\n', '\r'), CodeLanguage = language ?? "", Margin = new Thickness(0, 0, 0, 8) });

    private WpfTable Table(MdTable table)
    {
        var result = new WpfTable { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 10), BorderThickness = new Thickness(1) };
        result.SetResourceReference(WpfTable.BorderBrushProperty, "CardBorderBrush");
        var columns = table.OfType<MdRow>().Select(r => r.Count).DefaultIfEmpty(0).Max();
        for (var i = 0; i < columns; i++)
        {
            result.Columns.Add(new TableColumn { Width = GridLength.Auto });
        }

        var group = new TableRowGroup();
        foreach (var row in table.OfType<MdRow>())
        {
            var tableRow = new System.Windows.Documents.TableRow();
            if (row.IsHeader)
            {
                tableRow.FontWeight = FontWeights.SemiBold;
                tableRow.SetResourceReference(System.Windows.Documents.TableRow.BackgroundProperty, "ButtonBgBrush");
            }

            foreach (var cell in row.OfType<MdCell>())
            {
                var paragraph = new Paragraph { Margin = new Thickness(0) };
                foreach (var inner in cell.OfType<ParagraphBlock>())
                {
                    AddInlines(paragraph.Inlines, inner.Inline);
                }

                var tableCell = new System.Windows.Documents.TableCell(paragraph) { Padding = new Thickness(8, 4, 8, 4), BorderThickness = new Thickness(0, 0, 1, 1) };
                tableCell.SetResourceReference(System.Windows.Documents.TableCell.BorderBrushProperty, "RowBorderBrush");
                tableRow.Cells.Add(tableCell);
            }

            group.Rows.Add(tableRow);
        }

        result.RowGroups.Add(group);
        return result;
    }

    private void AddInlines(InlineCollection target, ContainerInline? container)
    {
        if (container is null)
        {
            return;
        }

        foreach (var inline in container)
        {
            if (Convert(inline) is { } converted)
            {
                target.Add(converted);
            }
        }
    }

    private WpfInline? Convert(MdInline inline)
    {
        switch (inline)
        {
            case LiteralInline literal:
                return new Run(literal.Content.ToString());
            case CodeInline code:
                var run = new Run(code.Content) { FontFamily = new FontFamily("Cascadia Mono, Consolas") };
                run.SetResourceReference(TextElement.BackgroundProperty, "CodeBgBrush");
                return run;
            case LineBreakInline lineBreak:
                return lineBreak.IsHard ? new LineBreak() : new Run(" ");
            case AutolinkInline auto:
                return Link(auto.Url, [new Run(auto.Url)]);
            case LinkInline link when !link.IsImage:
                var children = new List<WpfInline>();
                foreach (var child in link)
                {
                    if (Convert(child) is { } converted)
                    {
                        children.Add(converted);
                    }
                }

                return Link(link.Url ?? "", children.Count > 0 ? children : [new Run(link.Url ?? "")]);
            case LinkInline image:
                return new Run("[" + (image.Title ?? image.Url) + "]");
            case EmphasisInline emphasis:
                Span span = emphasis.DelimiterChar is '~' ? new Span() : emphasis.DelimiterCount >= 2 ? new Bold() : new Italic();
                if (emphasis.DelimiterChar is '~')
                {
                    span.TextDecorations = TextDecorations.Strikethrough;
                }

                AddInlines(span.Inlines, emphasis);
                return span;
            case HtmlInline html when html.Tag.StartsWith("<!--", StringComparison.Ordinal):
                return null;
            case HtmlInline html:
                return new Run(html.Tag);
            case ContainerInline container:
                var wrapper = new Span();
                AddInlines(wrapper.Inlines, container);
                return wrapper;
            default:
                return null;
        }
    }

    private static Hyperlink Link(string url, IEnumerable<WpfInline> children)
    {
        var link = new Hyperlink();
        foreach (var child in children)
        {
            link.Inlines.Add(child);
        }

        link.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            link.NavigateUri = uri;
            link.ToolTip = uri.AbsoluteUri;
            link.RequestNavigate += (_, e) =>
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
                e.Handled = true;
            };
        }

        return link;
    }
}
