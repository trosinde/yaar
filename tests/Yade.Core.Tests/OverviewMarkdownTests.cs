using Yade.Core.Review;

namespace Yade.Core.Tests;

/// <summary>The overview as Markdown for every client (change change-review-pages-to-design).</summary>
public sealed class OverviewMarkdownTests
{
    [Fact]
    public void Tables_have_headers_and_escaped_cells_and_notes_follow()
    {
        var view = new OverviewView("Review overview · 2 pull requests", "status",
            [new OverviewTable("api", ["PR", "API-001"], [["#1", "🔴 1"], ["#2", "a|b"]], "note")], ["Rules without a hit: API-002"], "legend");

        var markdown = OverviewMarkdown.Render(view);

        Assert.StartsWith("**Review overview · 2 pull requests**\n\nstatus\n\n### api\n\n| PR | API-001 |\n|---|---|\n| #1 | 🔴 1 |\n| #2 | a\\|b |\n", markdown, StringComparison.Ordinal);
        Assert.EndsWith("note\n\nRules without a hit: API-002\n\nlegend\n", markdown, StringComparison.Ordinal);
    }
}
