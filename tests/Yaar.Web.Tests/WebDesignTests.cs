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
