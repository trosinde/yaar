namespace Yaar.Application.Tests;

/// <summary>The limits of the Markdown in comments, the same for every client (change change-finding-decision-area, D7).</summary>
public class CommentMarkdownTests
{
    [Fact]
    public void Https_link_list_bold_and_code_are_rendered()
    {
        var html = CommentMarkdown.Html("See [the guideline](https://dev.example.local/wiki/logging):\n\n- **one**\n- `two`");

        Assert.Contains("<a href=\"https://dev.example.local/wiki/logging\" rel=\"noopener noreferrer\">the guideline</a>", html, StringComparison.Ordinal);
        Assert.Contains("<li><strong>one</strong></li>", html, StringComparison.Ordinal);
        Assert.Contains("<code>two</code>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[here](file:///c:/tools/run.exe)", "file:")]
    [InlineData("[x](javascript:alert(1))", "javascript:")]
    [InlineData("<javascript:alert(1)>", "href")]
    public void Other_addresses_are_no_links(string markdown, string absent)
    {
        var html = CommentMarkdown.Html(markdown);

        Assert.DoesNotContain("<a ", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"" + absent, html, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_of_a_refused_link_stays_once() =>
        Assert.Equal("<p>see here</p>\n", CommentMarkdown.Html("see [here](file:///c:/tools/run.exe)"));

    [Fact]
    public void Html_is_shown_as_text()
    {
        var html = CommentMarkdown.Html("[x](javascript:alert(1)) <b>y</b>\n\n<script>alert(1)</script>");

        Assert.Contains("&lt;b&gt;y&lt;/b&gt;", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Picture_is_not_loaded_but_a_link()
    {
        var html = CommentMarkdown.Html("![diagram](https://dev.example.local/a.png) ![local](file:///c:/a.png)");

        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"https://dev.example.local/a.png\" rel=\"noopener noreferrer\">[picture: diagram]</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("file:", html, StringComparison.Ordinal);
        Assert.EndsWith(" local</p>\n", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("The caller logs it.", false)]
    [InlineData("The caller logs it.\nSecond line.", false)]
    [InlineData("- one\n- two", true)]
    [InlineData("See [x](https://dev.example.local).", true)]
    [InlineData("It is **wrong**.", true)]
    [InlineData("Call `Run`.", true)]
    [InlineData("", false)]
    public void Formatting_is_recognised(string markdown, bool expected) => Assert.Equal(expected, CommentMarkdown.HasFormatting(markdown));

    [Fact]
    public void Plain_text_is_one_line_and_links_are_listed_once()
    {
        const string text = "See [a](https://dev.example.local/a)\nand https://dev.example.local/b,\n[a again](https://dev.example.local/a) [no](file:///x)";

        Assert.Equal("See [a](https://dev.example.local/a) and https://dev.example.local/b, [a again](https://dev.example.local/a) [no](file:///x)", CommentMarkdown.Plain(text));
        Assert.Equal(["https://dev.example.local/a", "https://dev.example.local/b"], CommentMarkdown.Links(text));
    }
}
