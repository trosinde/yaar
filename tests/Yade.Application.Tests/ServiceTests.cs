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
    public void Gym_models_are_offered_cheapest_first_with_the_configured_ones_ticked()
    {
        var prices = new Dictionary<string, Yade.Core.Models.ModelPrice>(StringComparer.Ordinal)
        {
            ["model-strong"] = new(3m, 15m),
            ["model-cheap"] = new(0.1m, 0.4m),
        };

        var options = GymModelChoice.Options(["model-strong", "copilot/model-x", "model-cheap", "model-new"], prices, ["model-strong"]);

        Assert.Equal(new[] { "model-cheap", "model-strong", "copilot/model-x", "model-new" }, options.Select(o => o.Model));
        Assert.Equal("0.1 / 0.4 USD", options[0].Price);
        Assert.Equal("Copilot plan", options[2].Price);
        Assert.Equal("no price", options[3].Price);
        Assert.Equal(new[] { false, true, false, false }, options.Select(o => o.Chosen));

        GymModelChoice.Save(_temp, ["model-cheap", "model-strong"]);
        Assert.Equal(new[] { "model-cheap", "model-strong" }, GymModelChoice.Configured(_temp));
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

    [Fact]
    public void Examples_are_written_once_and_missing_cases_are_named()
    {
        var root = CopyDemo();

        var first = RuleDocsService.WriteExamples(root, null);
        var second = RuleDocsService.WriteExamples(root, "DEMO-001");

        Assert.Equal(ExamplesOutcome.Written, first.Single(r => r.RuleId == "DEMO-001").Outcome);
        Assert.Equal(ExamplesOutcome.Unchanged, second.Single().Outcome);
        Assert.Contains("## Examples", File.ReadAllText(Path.Join(root, "rules", "code", "no-silent-catch.md")), StringComparison.Ordinal);
        Assert.DoesNotContain(first, r => r.RuleId == "DEMO-005");
    }

    [Fact]
    public void Wiki_pages_are_written_kept_and_removed_with_their_rule()
    {
        var root = CopyDemo();

        var first = RuleDocsService.WriteWiki(root);
        var second = RuleDocsService.WriteWiki(root);
        File.Delete(Path.Join(root, "rules", "code", "no-silent-catch.md"));
        var third = RuleDocsService.WriteWiki(root);

        Assert.Contains("README.md", first.Written);
        Assert.Contains("code/DEMO-001.md", first.Written);
        Assert.Empty(second.Written);
        Assert.Equal(first.Written.Count, second.Unchanged);
        Assert.Equal(new[] { "code/DEMO-001.md" }, third.Removed);
        Assert.False(File.Exists(Path.Join(root, "wiki", "code", "DEMO-001.md")));
    }

    [Fact]
    public void Wiki_never_overwrites_a_page_it_did_not_write()
    {
        var root = CopyDemo();
        Directory.CreateDirectory(Path.Join(root, "wiki"));
        File.WriteAllText(Path.Join(root, "wiki", "README.md"), "# Our own start page\n");

        var error = Assert.Throws<InvalidOperationException>(() => RuleDocsService.WriteWiki(root));

        Assert.Contains("was not generated by yade", error.Message, StringComparison.Ordinal);
    }

    private string CopyDemo()
    {
        var demo = Demo();
        var root = Path.Join(_temp, "rules-repo");
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(demo, file);
            if (relative.StartsWith("invalid", StringComparison.Ordinal) || relative.StartsWith(Path.Join("evaluation", "results"), StringComparison.Ordinal))
            {
                continue;
            }

            var copy = Path.Join(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        return root;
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
