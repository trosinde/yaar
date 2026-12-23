using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Yaar.Web.Tests;

/// <summary>Night Ops in the browser (decision 65, guideline section 7 "YAAR Web"): colours only from the tokens, font
/// sizes and radii from the scales, every page listed.</summary>
public sealed partial class WebDesignTests
{
    private static readonly string _root = FindRoot();
    private static readonly string _web = Path.Join(_root, "src", "Yaar.Web");
    private static readonly string _tokensCss = File.ReadAllText(Path.Join(_web, "wwwroot", "tokens.css"));
    private static readonly string _appCss = File.ReadAllText(Path.Join(_web, "wwwroot", "app.css"));

    [Fact]
    public void Every_colour_of_the_tokens_is_in_the_style_sheet_with_its_value()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Join(_root, "docs", "design", "tokens.json")));
        var problems = new List<string>();
        foreach (var color in document.RootElement.GetProperty("colors").EnumerateObject())
        {
            var value = color.Value.GetString()!;
            var expected = value.Length == 9 ? "#" + value[3..] + value[1..3] : value;
            var match = Regex.Match(_tokensCss, $@"--{Regex.Escape(color.Name)}:\s*(#[0-9A-Fa-f]+);");
            if (!match.Success || !string.Equals(match.Groups[1].Value, expected, StringComparison.OrdinalIgnoreCase))
            {
                problems.Add($"{color.Name}: expected {expected}, found {(match.Success ? match.Groups[1].Value : "nothing")}");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Style_sheet_and_pages_hold_no_colour_literal()
    {
        var files = Directory.EnumerateFiles(_web, "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Append(Path.Join(_web, "wwwroot", "app.css"));
        var problems = files
            .SelectMany(f => File.ReadLines(f).Select((text, i) => (File: Path.GetFileName(f), Line: i + 1, Text: text)))
            .Where(l => ColourLiteral().IsMatch(l.Text))
            .Select(l => string.Create(CultureInfo.InvariantCulture, $"{l.File} line {l.Line}: {l.Text.Trim()}"))
            .ToList();

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Font_sizes_and_radii_come_from_the_scales()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Join(_root, "docs", "design", "tokens.json")));
        var sizes = document.RootElement.GetProperty("fontSizes").EnumerateArray().Select(e => e.GetInt32()).ToHashSet();
        var radii = document.RootElement.GetProperty("radii").EnumerateArray().Select(e => e.GetInt32()).ToHashSet();

        var badSizes = FontSize().Matches(_appCss).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Where(v => !sizes.Contains(v)).ToList();
        var badRadii = Radius().Matches(_appCss).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Where(v => !radii.Contains(v)).ToList();

        Assert.Empty(badSizes);
        Assert.Empty(badRadii);
    }

    [Fact]
    public void Every_page_is_listed_in_the_guideline()
    {
        var guideline = File.ReadAllText(Path.Join(_root, "docs", "design", "ui-guideline.md"));
        var missing = Directory.EnumerateFiles(Path.Join(_web, "Components", "Pages"), "*.razor", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_web, f).Replace('\\', '/'))
            .Where(f => !guideline.Contains($"`{f}`", StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0, "Not in docs/design/ui-guideline.md section 7: " + string.Join(", ", missing));
    }

    /// <summary>Change add-reference-links, D7 stage 1: a page shows the id of a rule or the number of a pull request only with
    /// <c>RuleLink</c> and <c>PullRequestLink</c>. Stage 2 looks at the rendered pages in the end-to-end tests.</summary>
    [Fact]
    public void Ids_of_rules_and_pull_requests_are_shown_by_the_link_components_only()
    {
        var allowed = Regex.Matches(File.ReadAllText(Path.Join(_root, "docs", "design", "ui-guideline.md")), "^- Plain reference `([^`]+)` – .+$", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        var problems = Directory.EnumerateFiles(Path.Join(_web, "Components"), "*.razor", SearchOption.AllDirectories)
            .Where(f => Path.GetFileName(f) is not ("RuleLink.razor" or "PullRequestLink.razor"))
            .SelectMany(f => PlainIds(File.ReadAllText(f), allowed).Select(p => Path.GetRelativePath(_web, f) + ":" + p))
            .ToList();

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Theory]
    [InlineData("""<td class="mono">@row.RuleId</td>""", 1)]
    [InlineData("""<td>@($"#{pr.PullRequest}")</td>""", 1)]
    [InlineData("""<span class="mono subtle">#@row.PullRequest.Id</span>""", 1)]
    [InlineData("""<td>@(candidate.CoveredBy ?? "–")</td>""", 1)]
    [InlineData("""<h1 data-plain="title">#@review.PullRequest</h1>""", 0)]
    [InlineData("""<h1 data-plain="because">#@review.PullRequest</h1>""", 1)]
    [InlineData("""<RuleLink RuleId="@row.RuleId" Text="@row.Label" />""", 0)]
    [InlineData("""<button value="@($"release:{rule.RuleId}")">Release</button>""", 0)]
    [InlineData("""<td>@(c.TrendOf(rule.RuleId) ?? "–")</td>""", 0)]
    [InlineData("""<td>@row.PullRequest.Author</td>""", 0)]
    [InlineData("""<td>@rule.Cost.ReviewedPullRequests</td>""", 0)]
    [InlineData("""@foreach (var rule in rules.Where(r => r.RuleId != "")) { <p>text</p> }""", 0)]
    public void The_check_of_the_links_finds_a_plain_id(string markup, int found) => Assert.Equal(found, PlainIds(markup, ["title"]).Count);

    private static List<string> PlainIds(string razor, HashSet<string> allowed)
    {
        var end = razor.IndexOf("@code {", StringComparison.Ordinal);
        var lines = (end < 0 ? razor : razor[..end]).Split('\n');
        var problems = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            var plain = Regex.Match(lines[i], "data-plain=\"([^\"]+)\"");
            // What goes into a method (TrendOf(rule.RuleId)) is not shown.
            if (ShownId().IsMatch(Regex.Replace(WithoutTags(lines[i]), @"\w+\([^()]*\)", "x")) && !(plain.Success && allowed.Contains(plain.Groups[1].Value)))
            {
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{i + 1}: {lines[i].Trim()}"));
            }
        }

        return problems;
    }

    /// <summary>The line without its tags and their attributes; an attribute may hold quotes inside <c>@(…)</c>.</summary>
    private static string WithoutTags(string line)
    {
        var text = new System.Text.StringBuilder();
        var (inTag, quoted, depth) = (false, false, 0);
        for (var i = 0; i < line.Length; i++)
        {
            if (!inTag)
            {
                inTag = line[i] == '<' && i + 1 < line.Length && (char.IsLetter(line[i + 1]) || line[i + 1] == '/');
                text.Append(inTag ? ' ' : line[i]);
            }
            else if (line[i] == '"' && depth == 0)
            {
                quoted = !quoted;
            }
            else if (quoted && line[i] == '(' && (depth > 0 || line[i - 1] == '@'))
            {
                depth++;
            }
            else if (quoted && line[i] == ')' && depth > 0)
            {
                depth--;
            }
            else if (!quoted && line[i] == '>')
            {
                inTag = false;
            }
        }

        return text.ToString();
    }

    /// <summary>An expression that writes an id: <c>@row.RuleId</c> or <c>@(…RuleId…)</c>, not the condition of a statement.</summary>
    [GeneratedRegex(@"@(?!(?:if|else|foreach|for|while|switch|using)\b)(?:[\w.?!]*\b(?:RuleId|CoveredBy|PullRequest(?:\.Id)?)(?![\w.(])|\([^@]*\b(?:RuleId|CoveredBy|PullRequest(?:\.Id)?)(?![\w.(]))")]
    private static partial Regex ShownId();

    [GeneratedRegex(@"#[0-9A-Fa-f]{3,8}\b(?![\w-])|\brgba?\(|\bhsla?\(")]
    private static partial Regex ColourLiteral();

    [GeneratedRegex(@"font-size:\s*(\d+)px")]
    private static partial Regex FontSize();

    [GeneratedRegex(@"border-radius:\s*(\d+)px")]
    private static partial Regex Radius();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
