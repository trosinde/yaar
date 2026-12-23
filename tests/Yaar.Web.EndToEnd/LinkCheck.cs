using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Yaar.Web.EndToEnd;

/// <summary>Opens every page of YAAR Web and looks at the text on it: what is or starts with the id of a rule or the number of a pull request
/// has to be a link (change add-reference-links, D7 stage 2). The pages come from the <c>@page</c> lines of the source, so a new page is
/// checked without a change here. <c>data-plain</c> marks what is text on purpose; its keys stand in the UI guideline.</summary>
internal static partial class LinkCheck
{
    /// <summary>What a page needs in its address to show something.</summary>
    private static readonly Dictionary<string, string> _addresses = new(StringComparer.Ordinal)
    {
        ["/review/findings"] = "/review/findings?repo=0&pr=42",
        ["/train/rule"] = "/train/rule?id=DEMO-001",
        ["/reporting"] = "/reporting?open=1&scope=observe",
        ["/reporting/quality"] = "/reporting/quality?open=1&scope=observe",
    };

    /// <summary>Pages that must show at least one link here, so an empty page does not pass as a good one.</summary>
    private static readonly string[] _notEmpty = ["/review", "/review/last", "/review/findings", "/train", "/reporting/quality", "/reporting/costs", "/jobs"];

    public static async Task EveryPageAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var problems = new List<string>();
        foreach (var route in Routes())
        {
            await page.GotoAsync(_addresses.GetValueOrDefault(route, route));
            var plain = await page.EvaluateAsync<string[]>("""
                () => {
                    const found = [];
                    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
                    while (walker.nextNode()) {
                        const text = walker.currentNode.textContent.trim();
                        const element = walker.currentNode.parentElement;
                        if (/^(#\d+|DEMO-\d+)\b/.test(text) && element.checkVisibility()
                            && !element.closest('a, button, option, textarea, pre, script, style, [data-plain], [data-reference]')) {
                            found.push(text);
                        }
                    }
                    return found;
                }
                """);
            problems.AddRange(plain.Distinct(StringComparer.Ordinal).Select(t => $"{route}: \"{t}\" is not a link"));
            if (_notEmpty.Contains(route) && await page.Locator("a[data-reference]").CountAsync() == 0)
            {
                problems.Add($"{route}: shows no link to a rule or a pull request; the check needs demo data there");
            }
        }

        Assert.True(problems.Count == 0, "Use RuleLink or PullRequestLink (ui-guideline section 6): " + string.Join("; ", problems));
    }

    private static List<string> Routes()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var routes = Directory.EnumerateFiles(Path.Join(dir.FullName, "src", "Yaar.Web", "Components", "Pages"), "*.razor", SearchOption.AllDirectories)
            .SelectMany(f => PageLine().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .Where(r => !r.Contains('{', StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        Assert.NotEmpty(routes);
        return routes;
    }

    [GeneratedRegex("^@page \"([^\"]+)\"", RegexOptions.Multiline)]
    private static partial Regex PageLine();
}
