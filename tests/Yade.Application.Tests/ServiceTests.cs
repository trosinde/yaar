using System.Globalization;
using System.Text.Json.Nodes;

namespace Yade.Application.Tests;

/// <summary>The workflows of the application layer without a client (change refactor-application-layer).</summary>
public sealed class ServiceTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly YadeEnvironment _environment = new(_ => null);

    public ServiceTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    [Fact]
    public void Rule_config_changes_only_its_keys()
    {
        File.WriteAllText(Path.Join(_temp, "yade.json"), """{ "defaultModel": "model-a", "stats": { "minReviews": 7 } }""");

        RuleConfigFile.WriteGymModels(_temp, ["model-b", "model-c"]);
        RuleConfigFile.WriteDefaultModel(_temp, "model-b");

        var json = JsonNode.Parse(File.ReadAllText(RuleConfigFile.PathOf(_temp)))!.AsObject();
        Assert.Equal("model-b", (string?)json["defaultModel"]);
        Assert.Equal(7, (int?)json["stats"]!["minReviews"]);
        Assert.Equal(new[] { "model-b", "model-c" }, json["gym"]!["models"]!.AsArray().Select(n => (string)n!));
    }

    [Fact]
    public void Model_source_copilot_keeps_the_endpoint_switched_off()
    {
        var file = Path.Join(_temp, "models.json");
        Assert.Equal(1, SetupService.CurrentModelSource(file).Choice);

        SetupService.SetEndpoint(file, "https://llm.example.local");
        SetupService.SetModelSource(file, 2);
        var copilot = SetupService.CurrentModelSource(file);
        Assert.Equal(2, copilot.Choice);
        var json = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        Assert.StartsWith("https://llm.example.local", (string?)json["baseUrl"], StringComparison.Ordinal);
        Assert.False((bool?)json["endpoint"]!["enabled"]);

        SetupService.SetModelSource(file, 3);
        Assert.Equal(3, SetupService.CurrentModelSource(file).Choice);
        SetupService.SetModelSource(file, 1);
        Assert.Equal(1, SetupService.CurrentModelSource(file).Choice);
    }

    [Fact]
    public void Endpoint_with_credentials_is_refused()
    {
        var file = Path.Join(_temp, "models.json");
        Assert.Throws<ArgumentException>(() => SetupService.SetEndpoint(file, "https://user:secret@llm.example.local"));
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void Copilot_switch_needs_a_settings_file()
    {
        var file = Path.Join(_temp, "models.json");
        Assert.False(ModelService.SetCopilot(file, on: true));

        SetupService.SetEndpoint(file, "https://llm.example.local");
        Assert.True(ModelService.SetCopilot(file, on: true));
        Assert.True(ModelService.CopilotEnabled(file));
        Assert.True(ModelService.SetCopilot(file, on: false));
        Assert.False(ModelService.CopilotEnabled(file));
    }

    [Fact]
    public void Measuring_stops_before_any_model_call_when_the_folder_or_rule_is_missing()
    {
        var gym = new GymService(_environment);

        var missing = gym.Prepare(new GymMeasureRequest(Path.Join(_temp, "nowhere"), "DEMO-001"));
        Assert.Null(missing.Measurement);
        Assert.StartsWith("folder not found: ", missing.Error, StringComparison.Ordinal);

        var unknown = gym.Prepare(new GymMeasureRequest(Demo(), "DEMO-999"));
        Assert.Null(unknown.Measurement);
        Assert.Equal("rule 'DEMO-999' not found or invalid", unknown.Error);
    }

    [Fact]
    public void Rule_overview_lists_every_demo_rule_sorted_by_category()
    {
        var overview = ProjectService.Overview(Demo(), activeOnly: false);

        Assert.True(overview.IsValid, string.Join(Environment.NewLine, overview.Errors));
        Assert.NotEmpty(overview.Rows);
        Assert.Equal(overview.Rows.Select(r => r.Category).Order(StringComparer.Ordinal), overview.Rows.Select(r => r.Category));
        Assert.Contains(overview.Rows, r => r.Id == "DEMO-005" && r.Next == "retired");
    }

    [Fact]
    public void Gym_status_is_empty_without_measurements()
    {
        Assert.Empty(new GymService(_environment).Status(null, Path.Join(_temp, "runs")));
    }

    private static string Demo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yade.slnx")))
        {
            dir = dir.Parent;
        }

        return Path.Join(dir?.FullName ?? throw new InvalidOperationException("Yade.slnx not found"), "demo");
    }
}
