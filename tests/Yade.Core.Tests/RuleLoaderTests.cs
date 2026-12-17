namespace Yade.Core.Tests;

public class RuleLoaderTests
{
    // Synthetic rule; line 1 is ---, so the front matter fields are on lines 2 to 9.
    private const string Fields = """
        id: API-001
        title: Sample rule
        enabled: true
        level: L2
        severity: major
        tags: [api]
        sources: [https://docs.example.local/x]
        model: gpt-4.1-mini
        """;

    private static string RuleText(string fields = Fields, string title = "Sample rule", params string[] skip)
    {
        var sections = string.Concat(
            new[] { "Objective", "Instructions", "Pass when", "Fail when", "Finding" }
                .Where(s => !skip.Contains(s))
                .Select(s => $"## {s}\n\nText for {s}.\n\n"));
        return $"---\n{fields}\n---\n\n# {title}\n\n{sections}";
    }

    private static string Errors(RuleSet result) => string.Join('\n', result.Errors);

    [Fact]
    public void Valid_rule_is_loaded_with_id_and_category()
    {
        using var root = new TempRoot().With("rules/code/no-silent-catch.md", RuleText());

        var result = RuleLoader.Load(root.Root);

        Assert.Empty(result.Errors);
        var rule = Assert.Single(result.Rules);
        Assert.Equal("API-001", rule.Id);
        Assert.Equal("code", rule.Category);
        Assert.Equal("rules/code/no-silent-catch.md", rule.RelativePath);
        Assert.Equal(Severity.Major, rule.Severity);
        Assert.Equal("gpt-4.1-mini", rule.Model);
        Assert.Empty(rule.AppliesTo);
        Assert.Empty(rule.Sets);
    }

    [Fact]
    public void Missing_front_matter_is_reported_and_returns_no_rule()
    {
        using var root = new TempRoot().With("rules/code/x.md", "# Sample rule\n\n## Objective\n");

        var result = RuleLoader.Load(root.Root);

        Assert.Empty(result.Rules);
        var error = Assert.Single(result.Errors);
        Assert.Equal("rules/code/x.md", error.File);
        Assert.Contains("missing front matter", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Files_outside_rules_are_not_read()
    {
        using var root = new TempRoot()
            .With("rules/code/a.md", RuleText())
            .With("templates/rule.md", "not a rule")
            .With("evaluation/expected-findings.md", "not a rule either");

        var result = RuleLoader.Load(root.Root);

        Assert.Empty(result.Errors);
        Assert.Single(result.Rules);
    }

    [Fact]
    public void Unknown_severity_is_reported_with_file_and_line()
    {
        using var root = new TempRoot().With("rules/api/a.md", RuleText(Fields.Replace("severity: major", "severity: high", StringComparison.Ordinal)));

        var result = RuleLoader.Load(root.Root);

        Assert.Empty(result.Rules);
        Assert.Equal("rules/api/a.md:6 severity: unknown value 'high' (expected critical, major, minor)", Errors(result));
    }

    [Fact]
    public void Duplicate_id_is_reported_with_both_paths()
    {
        using var root = new TempRoot()
            .With("rules/api/a.md", RuleText())
            .With("rules/api/b.md", RuleText());

        var result = RuleLoader.Load(root.Root);

        Assert.Empty(result.Rules);
        Assert.Equal(2, result.Errors.Count);
        Assert.All(result.Errors, e => Assert.Contains("duplicate 'API-001' in rules/api/a.md, rules/api/b.md", e.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void Level_must_be_one_of_the_configured_levels()
    {
        using var root = new TempRoot()
            .With("yade.json", """{ "levels": [ { "id": "A", "label": "First" }, { "id": "B" } ] }""")
            .With("rules/api/a.md", RuleText());

        var result = RuleLoader.Load(root.Root);

        Assert.Equal("rules/api/a.md:5 level: unknown value 'L2' (expected A, B)", Errors(result));
    }

    [Fact]
    public void Missing_section_is_reported()
    {
        using var root = new TempRoot().With("rules/api/a.md", RuleText(Fields, "Sample rule", "Fail when"));

        var result = RuleLoader.Load(root.Root);

        Assert.Equal("rules/api/a.md missing section 'Fail when'", Errors(result));
    }

    [Fact]
    public void Heading_must_equal_title()
    {
        using var root = new TempRoot().With("rules/api/a.md", RuleText(title: "Other title"));

        var result = RuleLoader.Load(root.Root);

        Assert.Contains("differs from title 'Sample rule'", Errors(result), StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_required_field_is_reported()
    {
        using var root = new TempRoot().With("rules/api/a.md", RuleText(Fields.Replace("tags: [api]\n", "", StringComparison.Ordinal)));

        var result = RuleLoader.Load(root.Root);

        Assert.Equal("rules/api/a.md:1 tags: missing", Errors(result));
    }

    [Fact]
    public void Id_must_match_the_pattern()
    {
        using var root = new TempRoot().With("rules/api/a.md", RuleText(Fields.Replace("API-001", "api-1", StringComparison.Ordinal)));

        var result = RuleLoader.Load(root.Root);

        Assert.StartsWith("rules/api/a.md:2 id: 'api-1' does not match", Errors(result), StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_without_status_is_draft()
    {
        using var root = new TempRoot().With("rules/api/a.md", RuleText());

        var rule = Assert.Single(RuleLoader.Load(root.Root).Rules);

        Assert.True(rule.Enabled);
        Assert.Equal(RuleStatus.Draft, rule.Status);
    }

    [Fact]
    public void Disabled_and_released_is_a_contradiction()
    {
        var fields = Fields.Replace("enabled: true", "enabled: false", StringComparison.Ordinal) + "\nstatus: released";
        using var root = new TempRoot().With("rules/api/a.md", RuleText(fields));

        var result = RuleLoader.Load(root.Root);

        Assert.Empty(result.Rules);
        Assert.StartsWith("rules/api/a.md:10 enabled: false contradicts status: released", Errors(result), StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_status_is_reported()
    {
        using var root = new TempRoot().With("rules/api/a.md", RuleText(Fields + "\nstatus: sharp"));

        var result = RuleLoader.Load(root.Root);

        Assert.Equal("rules/api/a.md:10 status: unknown value 'sharp' (expected draft, observe, released, deprecated)", Errors(result));
    }

    [Fact]
    public void Missing_model_uses_default_model()
    {
        using var root = new TempRoot()
            .With("yade.json", """{ "defaultModel": "model-b" }""")
            .With("rules/api/a.md", RuleText(Fields.Replace("model: gpt-4.1-mini", "", StringComparison.Ordinal)));

        var rule = Assert.Single(RuleLoader.Load(root.Root).Rules);

        Assert.Equal("model-b", rule.Model);
    }

    [Fact]
    public void Missing_model_without_default_model_is_an_error()
    {
        using var root = new TempRoot().With("rules/api/a.md", RuleText(Fields.Replace("model: gpt-4.1-mini", "", StringComparison.Ordinal)));

        var result = RuleLoader.Load(root.Root);

        Assert.Equal("rules/api/a.md:1 model: missing, and yade.json has no defaultModel", Errors(result));
    }

    [Fact]
    public void Unknown_fields_and_sections_are_ignored_and_kept()
    {
        var text = RuleText(Fields + "\nowner: team-x\napplies_to: [\"**/*.cs\"]\nsets: [demo]") + "## Notes\n\nMore text.\n";
        using var root = new TempRoot().With("rules/api/a.md", text);

        var result = RuleLoader.Load(root.Root);

        Assert.Empty(result.Errors);
        var rule = Assert.Single(result.Rules);
        Assert.Equal(new[] { "**/*.cs" }, rule.AppliesTo);
        Assert.Equal(new[] { "demo" }, rule.Sets);
        Assert.Equal("More text.", rule.Sections["Notes"]);
        Assert.Equal("Text for Objective.", rule.Sections["Objective"]);
    }

    [Fact]
    public void All_errors_of_all_rules_are_reported_in_one_run()
    {
        using var root = new TempRoot()
            .With("rules/api/a.md", RuleText(Fields.Replace("severity: major", "severity: high", StringComparison.Ordinal)))
            .With("rules/api/b.md", RuleText(Fields.Replace("API-001", "API-002", StringComparison.Ordinal) + "\nstatus: sharp"));

        var result = RuleLoader.Load(root.Root);

        Assert.Empty(result.Rules);
        Assert.Equal(2, result.Errors.Count);
        Assert.Equal(new[] { "rules/api/a.md", "rules/api/b.md" }, result.Errors.Select(e => e.File));
    }

    [Fact]
    public void Invalid_yaml_is_reported_with_line()
    {
        using var root = new TempRoot().With("rules/api/a.md", RuleText(Fields + "\ntags: [unclosed"));

        var result = RuleLoader.Load(root.Root);

        Assert.Empty(result.Rules);
        Assert.Contains("invalid YAML", Errors(result), StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_outside_a_category_folder_is_reported()
    {
        using var root = new TempRoot().With("rules/a.md", RuleText());

        var result = RuleLoader.Load(root.Root);

        Assert.Contains("must be in a category folder", Errors(result), StringComparison.Ordinal);
    }

    [Fact]
    public void Demo_rules_load_without_errors()
    {
        var result = RuleLoader.Load(Repo.Demo());

        Assert.Empty(result.Errors);
        Assert.Equal(new[] { "DEMO-001", "DEMO-002", "DEMO-003", "DEMO-004", "DEMO-005" }, result.Rules.Select(r => r.Id).Order(StringComparer.Ordinal));
        Assert.Equal("gpt-4.1-mini", result.Rules.Single(r => r.Id == "DEMO-002").Model);
        Assert.Equal(RuleStatus.Observe, result.Rules.Single(r => r.Id == "DEMO-003").Status);
    }

    [Fact]
    public void Every_invalid_demo_rule_is_reported()
    {
        var result = RuleLoader.Load(Repo.Demo("invalid"));

        Assert.Empty(result.Rules);
        var files = Directory.EnumerateFiles(Repo.Demo("invalid", "rules"), "*.md", SearchOption.AllDirectories)
            .Select(f => "rules/bad/" + Path.GetFileName(f));
        Assert.All(files, f => Assert.Contains(result.Errors, e => e.File == f));
    }
}
