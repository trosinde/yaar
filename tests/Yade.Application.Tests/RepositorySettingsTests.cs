using System.Globalization;
using Yade.Core;

namespace Yade.Application.Tests;

/// <summary>Every setting of <c>yade.json</c> edited from the manager's project settings (change complete-settings).</summary>
public sealed class RepositorySettingsTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public RepositorySettingsTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    [Fact]
    public void Saved_settings_are_read_back_and_unknown_keys_stay()
    {
        File.WriteAllText(Path.Join(_temp, "yade.json"), """
            { "release": { "rules": { "DEMO-001": { "minPullRequests": 3, "minPrecision": 0.5 } } }, "custom": 1 }
            """);
        var settings = RuleConfigFile.Settings(_temp) with
        {
            DefaultModel = "model-b",
            GymModels = ["model-a", "model-b"],
            MinBadCases = 2,
            WikiFolder = "docs/wiki",
            WikiPageUrl = "https://wiki.example.local/{category}/{id}",
            MinPullRequests = 5,
            MinPrecision = 0.9,
            StatsEnabled = false,
        };
        settings = settings with
        {
            Levels = [.. settings.Levels.Select(l => l.Id == "L1" ? l with { Label = "Simple", Definition = "Checkable by reading one line.", Examples = "missing using\nwrong name" } : l)],
        };

        Assert.Null(RuleConfigFile.Save(_temp, settings));

        var config = RuleConfigFile.Load(_temp);
        Assert.Equal("model-b", config.DefaultModel);
        Assert.Equal(new[] { "model-a", "model-b" }, config.Gym.Models);
        Assert.Equal(2, config.Gym.MinBadCases);
        Assert.Equal("docs/wiki", config.Wiki.Folder);
        Assert.Equal("https://wiki.example.local/{category}/{id}", config.Wiki.PageUrl);
        Assert.Equal(new ReleaseThreshold(5, 0.9), config.Release.Global);
        Assert.Equal(new ReleaseThreshold(3, 0.5), config.Release.For("DEMO-001"));
        Assert.False(config.Stats.Enabled);
        Assert.Equal("Simple", config.Levels[0].Label);
        Assert.Equal(new[] { "missing using", "wrong name" }, config.Definitions.Levels["L1"].Examples);
        Assert.Contains("\"custom\"", File.ReadAllText(Path.Join(_temp, "yade.json")), StringComparison.Ordinal);
        Assert.Equal(settings.Severities.Select(s => s.Id), RuleConfigFile.Settings(_temp).Severities.Select(s => s.Id));
    }

    [Fact]
    public void A_wrong_value_is_not_saved_and_the_old_file_stays()
    {
        File.WriteAllText(Path.Join(_temp, "yade.json"), "{ \"defaultModel\": \"model-a\" }");
        var settings = RuleConfigFile.Settings(_temp) with { WikiPageUrl = "not a link" };

        var ex = Assert.Throws<InvalidOperationException>(() => RuleConfigFile.Save(_temp, settings));

        Assert.StartsWith("Not saved: ", ex.Message, StringComparison.Ordinal);
        Assert.Equal("{ \"defaultModel\": \"model-a\" }", File.ReadAllText(Path.Join(_temp, "yade.json")));
    }
}
