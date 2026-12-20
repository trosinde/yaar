namespace Yaar.Core.Tests;

public class YaarConfigTests
{
    [Fact]
    public void Missing_file_gives_the_default_levels_and_no_default_model()
    {
        using var root = new TempRoot();
        var errors = new List<RuleError>();

        var config = YaarConfig.Load(root.Root, errors);

        Assert.Empty(errors);
        Assert.Equal(new[] { "L1", "L2", "L3", "L4" }, config.Levels.Select(l => l.Id));
        Assert.Equal("Convention", config.Levels[1].Label);
        Assert.Null(config.DefaultModel);
    }

    [Fact]
    public void Levels_and_default_model_are_read()
    {
        using var root = new TempRoot().With("yaar.json", """
            {
              // comments are allowed
              "levels": [ { "id": "A", "label": "First" }, { "id": "B" } ],
              "defaultModel": "model-a",
              "unknown": true
            }
            """);
        var errors = new List<RuleError>();

        var config = YaarConfig.Load(root.Root, errors);

        Assert.Empty(errors);
        Assert.Equal(new[] { new RuleLevel("A", "First"), new RuleLevel("B", "") }, config.Levels);
        Assert.Equal("model-a", config.DefaultModel);
    }

    [Fact]
    public void Stats_settings_and_defaults()
    {
        using var defaults = new TempRoot().With("yaar.json", """{ "defaultModel": "model-a" }""");
        using var set = new TempRoot().With("yaar.json", """{ "stats": { "enabled": false, "minReviews": 5 } }""");
        using var wrong = new TempRoot().With("yaar.json", """{ "stats": { "enabled": "no", "minReviews": 0 } }""");
        var errors = new List<RuleError>();

        Assert.Equal(new StatsSettings(true, 20), YaarConfig.Load(defaults.Root, errors).Stats);
        Assert.Equal(new StatsSettings(false, 5), YaarConfig.Load(set.Root, errors).Stats);
        Assert.Empty(errors);
        Assert.Equal(StatsSettings.Default, YaarConfig.Load(wrong.Root, errors).Stats);
        Assert.Equal(new[] { "stats.enabled: expected true or false", "stats.minReviews: expected a whole number of at least 1" },
            errors.Select(e => e.Message));
    }

    [Fact]
    public void Missing_levels_keep_the_defaults()
    {
        using var root = new TempRoot().With("yaar.json", """{ "defaultModel": "model-a" }""");
        var errors = new List<RuleError>();

        var config = YaarConfig.Load(root.Root, errors);

        Assert.Empty(errors);
        Assert.Equal(4, config.Levels.Count);
    }

    [Theory]
    [InlineData("""{ "levels": [] }""", "levels: expected a list of at least one level")]
    [InlineData("""{ "levels": [ { "label": "No id" } ] }""", "levels: every level needs an id")]
    [InlineData("""{ "levels": [ { "id": "A" }, { "id": "A" } ] }""", "levels: duplicate id 'A'")]
    [InlineData("""{ "defaultModel": 42 }""", "defaultModel: expected a model name")]
    [InlineData("""[ 1 ]""", "expected an object")]
    [InlineData("""{ "levels": """, "invalid JSON")]
    public void Problems_are_reported_and_defaults_kept(string json, string message)
    {
        using var root = new TempRoot().With("yaar.json", json);
        var errors = new List<RuleError>();

        var config = YaarConfig.Load(root.Root, errors);

        var error = Assert.Single(errors);
        Assert.Equal("yaar.json", error.File);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.Equal(4, config.Levels.Count);
    }
    [Fact]
    public void Teams_are_read_and_a_file_belongs_to_the_longest_matching_path()
    {
        var settings = new ReportingSettings([new ReportTeam("Weighing", ["src/Weighing/"]), new ReportTeam("Tare", ["src/Weighing/Tare/"])]);

        Assert.Equal("Tare", settings.TeamOf("src/Weighing/Tare/Drift.cs"));
        Assert.Equal("Weighing", settings.TeamOf("src\\weighing\\Scale.cs"));
        Assert.Null(settings.TeamOf("src/Lims/Upload.cs"));
        Assert.Null(settings.TeamOf(null));
        Assert.Equal("src/A/", ReportTeam.Normalize(" /src/A "));

        using var set = new TempRoot().With("yaar.json", """{ "reporting": { "teams": [ { "name": "Weighing", "paths": [ "src\\Weighing" ] } ] } }""");
        using var wrong = new TempRoot().With("yaar.json", """{ "reporting": { "teams": { "Weighing": [ "src/" ] } } }""");
        var errors = new List<RuleError>();
        Assert.Equal("src/Weighing/", Assert.Single(YaarConfig.Load(set.Root, errors).Reporting.Teams).Paths.Single());
        Assert.Empty(errors);
        Assert.Empty(YaarConfig.Load(wrong.Root, errors).Reporting.Teams);
        Assert.StartsWith("reporting.teams: expected a list of", Assert.Single(errors).Message, StringComparison.Ordinal);
    }
}
