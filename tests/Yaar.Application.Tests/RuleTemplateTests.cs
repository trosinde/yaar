using System.Globalization;
using Yaar.Core;
using Yaar.Core.Docs;

namespace Yaar.Application.Tests;

/// <summary>Rule template and category instructions in <c>templates/</c> (change add-rule-templates) over a copy of the
/// demo rules.</summary>
public sealed class RuleTemplateTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _rules;

    public RuleTemplateTests()
    {
        _rules = Path.Join(_temp, "rules");
        var demo = Path.Join(RepositoryRoot(), "demo");
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Join(_rules, Path.GetRelativePath(demo, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private string Template => Path.Join(_rules, "templates", "rule.md");

    private string Categories => Path.Join(_rules, "templates", "categories.md");

    [Fact]
    public void First_update_writes_the_template_and_a_section_per_category_and_rules_still_load()
    {
        var before = RuleLoader.Load(_rules).Rules.Count;
        var categories = RuleLoader.Load(_rules).Rules.Select(r => r.Category).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

        var plan = RuleTemplateService.Plan(_rules);
        Assert.True(plan.RuleChanged);
        Assert.Equal(categories, plan.CategoriesAdded);
        Assert.False(File.Exists(Template));

        var result = RuleTemplateService.Write(_rules);
        Assert.Equal("templates/rule.md", result.RuleFile);
        Assert.StartsWith(RuleTemplates.Marker, File.ReadAllText(Template), StringComparison.Ordinal);
        Assert.Contains("status: draft", File.ReadAllText(Template), StringComparison.Ordinal);
        Assert.Contains("## Fail when", File.ReadAllText(Template), StringComparison.Ordinal);
        Assert.Contains("## Context", File.ReadAllText(Template), StringComparison.Ordinal);
        Assert.Contains("read_file", File.ReadAllText(Template), StringComparison.Ordinal);
        Assert.Contains("list_folder", File.ReadAllText(Template), StringComparison.Ordinal);
        var sections = RuleTemplates.Categories(File.ReadAllText(Categories));
        Assert.Equal(categories, sections.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("- ID prefix: DEMO", sections[categories[0]], StringComparison.Ordinal);
        Assert.Equal(categories, result.WithoutInstructions);
        Assert.Equal(before, RuleLoader.Load(_rules).Rules.Count);

        var again = RuleTemplateService.Write(_rules);
        Assert.False(again.Changed);
    }

    [Fact]
    public void Own_text_stays_on_every_update()
    {
        RuleTemplateService.Write(_rules);
        var text = File.ReadAllText(Template).Replace(RuleTemplates.OwnStart + "\n", RuleTemplates.OwnStart + "\nTeam note: name the guideline chapter.\n", StringComparison.Ordinal);
        File.WriteAllText(Template, text.Replace("## Objective", "## Goal", StringComparison.Ordinal));

        var result = RuleTemplateService.Write(_rules);

        Assert.True(result.RuleChanged);
        Assert.True(result.OwnKept);
        Assert.Null(result.Backup);
        var updated = File.ReadAllText(Template);
        Assert.Contains("## Objective", updated, StringComparison.Ordinal);
        Assert.Contains("Team note: name the guideline chapter.", updated, StringComparison.Ordinal);
    }

    [Fact]
    public void A_hand_written_template_keeps_its_name_and_is_kept_as_a_copy()
    {
        var folder = Directory.CreateDirectory(Path.Join(_rules, "templates")).FullName;
        File.WriteAllText(Path.Join(folder, "our-rule.md"), "# Our old template\n");

        var result = RuleTemplateService.Write(_rules);

        Assert.Equal("templates/our-rule.md", result.RuleFile);
        Assert.Equal("templates/our-rule.previous.md", result.Backup);
        Assert.Equal("# Our old template\n", File.ReadAllText(Path.Join(folder, "our-rule.previous.md")));
        Assert.StartsWith(RuleTemplates.Marker, File.ReadAllText(Path.Join(folder, "our-rule.md")), StringComparison.Ordinal);
        Assert.False(File.Exists(Template));
    }

    [Fact]
    public void A_category_with_instructions_no_longer_counts_as_missing()
    {
        RuleTemplateService.Write(_rules);
        var category = RuleTemplateService.WithoutInstructions(_rules)[0];
        var text = File.ReadAllText(Categories).Replace(
            "## " + category + "\n\n- ID prefix: DEMO\n- Belongs here:",
            "## " + category + "\n\n- ID prefix: DEMO\n- Belongs here: error handling in C#", StringComparison.Ordinal);
        File.WriteAllText(Categories, text);

        Assert.DoesNotContain(category, RuleTemplateService.WithoutInstructions(_rules));
        Assert.False(RuleTemplateService.Plan(_rules).Changed);
    }

    [Fact]
    public void Prefix_and_instructions()
    {
        Assert.Equal("API", RuleTemplates.Prefix(["API-001", "API-002", "X-1"]));
        Assert.Null(RuleTemplates.Prefix([]));
        Assert.False(RuleTemplates.HasInstructions("- ID prefix: API\n- Belongs here:\n- Examples:"));
        Assert.True(RuleTemplates.HasInstructions("- ID prefix: API\n- Belongs here: public endpoints"));
        Assert.True(RuleTemplates.HasInstructions("Everything about the REST API."));
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }
}
