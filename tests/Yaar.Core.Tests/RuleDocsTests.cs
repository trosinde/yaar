using Yaar.Core.Docs;
using Yaar.Core.Gym;
using Yaar.Core.Review;

namespace Yaar.Core.Tests;

/// <summary>Examples in the rule file, wiki pages and the comment link (changes add-rule-examples, add-rule-wiki,
/// change-finding-comment).</summary>
public sealed class RuleDocsTests : IDisposable
{
    private readonly TempRoot _root = new();

    public RuleDocsTests() => GymTestData.CopyDemo(_root.Root);

    public void Dispose() => _root.Dispose();

    private string RulePath => Path.Join(_root.Root, "rules", "code", "no-silent-catch.md");

    private IReadOnlyList<TestCase> Cases => ExpectedFindings.Load(_root.Root).For("DEMO-001");

    [Fact]
    public void Examples_come_from_the_first_synthetic_bad_and_good_case()
    {
        var (bad, good) = RuleExamples.Pick(Cases);

        Assert.Equal("bad: exception swallowed", bad?.Name);
        Assert.Equal("good: exception logged", good?.Name);
        var body = RuleExamples.Render(bad!, good!);
        Assert.StartsWith("### Bad: exception swallowed\n\n`src/Demo/OrderWorker.cs` (line 11)\n\n```csharp\n", body, StringComparison.Ordinal);
        Assert.Contains("### Good: exception logged", body, StringComparison.Ordinal);
    }

    [Fact]
    public void Writing_examples_keeps_the_rule_valid_and_its_fingerprint()
    {
        var original = File.ReadAllText(RulePath);
        var (bad, good) = RuleExamples.Pick(Cases);

        var once = RuleExamples.Write(original, RuleExamples.Render(bad!, good!));
        var twice = RuleExamples.Write(once, RuleExamples.Render(bad!, good!));
        File.WriteAllText(RulePath, once);
        var rule = RuleLoader.Load(_root.Root).Rules.Single(r => r.Id == "DEMO-001");

        Assert.Equal(once, twice);
        Assert.True(RuleExamples.IsComplete(rule));
        Assert.Equal(GymResults.RuleFingerprint(original), GymResults.RuleFingerprint(once));
        Assert.NotEqual(GymResults.RuleFingerprint(original), GymResults.RuleFingerprint(once.Replace("neither logs nor rethrows", "ignores", StringComparison.Ordinal)));
        Assert.DoesNotContain("## Examples", GymMeasure.SystemPrompt(rule), StringComparison.Ordinal);
    }

    [Fact]
    public void Wiki_page_shows_level_label_sections_and_examples()
    {
        var original = File.ReadAllText(RulePath);
        var (bad, good) = RuleExamples.Pick(Cases);
        File.WriteAllText(RulePath, RuleExamples.Write(original, RuleExamples.Render(bad!, good!)));
        var rules = RuleLoader.Load(_root.Root);
        var rule = rules.Rules.Single(r => r.Id == "DEMO-001");

        var page = RuleWiki.Page(rule, rules.Config);

        Assert.StartsWith(RuleWiki.Marker, page, StringComparison.Ordinal);
        Assert.Contains("# DEMO-001 No silent catch", page, StringComparison.Ordinal);
        Assert.Contains("| Level | L2 Convention |", page, StringComparison.Ordinal);
        Assert.Contains("## Fails when", page, StringComparison.Ordinal);
        Assert.Contains("### Bad: exception swallowed", page, StringComparison.Ordinal);
        Assert.Equal("code/DEMO-001.md", RuleWiki.PathOf(rule));
        Assert.Contains("[DEMO-001](code/DEMO-001.md)", RuleWiki.Index(rules.Rules, rules.Config), StringComparison.Ordinal);
    }

    [Fact]
    public void Page_url_comes_from_the_template()
    {
        var rule = RuleLoader.Load(_root.Root).Rules.Single(r => r.Id == "DEMO-001");
        var wiki = new WikiSettings("wiki", "https://devops.example.local/tfs/Demo/_wiki/wikis/rules/?pagePath=/{category}/{id}");

        Assert.Equal("https://devops.example.local/tfs/Demo/_wiki/wikis/rules/?pagePath=/code/DEMO-001", wiki.UrlOf(rule));
        Assert.Null(WikiSettings.Default.UrlOf(rule));
    }

    [Fact]
    public void Wiki_settings_without_id_are_an_error()
    {
        File.WriteAllText(Path.Join(_root.Root, "yaar.json"), """{ "wiki": { "pageUrl": "https://devops.example.local/wiki" } }""");
        var errors = new List<RuleError>();

        var config = YaarConfig.Load(_root.Root, errors);

        Assert.Null(config.Wiki.PageUrl);
        Assert.Contains(errors, e => e.Message.StartsWith("wiki.pageUrl:", StringComparison.Ordinal));
    }

    [Fact]
    public void Comment_links_the_wiki_page_of_the_rule()
    {
        var finding = new ReviewFinding(1, "DEMO-001", "No silent catch", "L2", Severity.Major, RuleStatus.Released, "src/A.cs", 11,
            "Swallowed.", "Log it.", "https://wiki.example.local/code/DEMO-001");

        Assert.Equal(
            "🟠 **[major | L2] DEMO-001 No silent catch**\n\nSwallowed.\n\n**Fix:** Log it.\n\n[Rule DEMO-001 in the wiki](https://wiki.example.local/code/DEMO-001) · _YAAR · rules at 0123456789ab_",
            Core.Review.Reviewer.Comment(finding, "0123456789abcdef"));
    }
}
