using System.Globalization;
using System.Net;
using System.Text.Json;
using Yaar.Core;
using Yaar.Core.Gym;

namespace Yaar.Application.Tests;

/// <summary>What the training pages of the manager need from the application layer (change add-manager-train).</summary>
public sealed class ManagerTrainTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public ManagerTrainTests() => Directory.CreateDirectory(_temp);

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_temp, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_temp, recursive: true);
    }

    private static string Demo() => Path.Join(RepositoryRoot(), "demo");

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }

    private static Rule Rule(RuleStatus status, bool enabled = true) => new(
        "DEMO-900", "Synthetic", "code", "rules/code/synthetic.md", enabled, "L2", Severity.Major, status, "model-a",
        [], [], [], [], new Dictionary<string, string>());

    [Theory]
    [InlineData(RuleStatus.Draft, true, 0, 1, false, false, RuleAction.AddCases)]
    [InlineData(RuleStatus.Draft, true, 1, 0, false, false, RuleAction.AddCases)]
    [InlineData(RuleStatus.Draft, true, 1, 1, false, false, RuleAction.Measure)]
    [InlineData(RuleStatus.Draft, true, 1, 1, true, false, RuleAction.Improve)]
    [InlineData(RuleStatus.Draft, true, 1, 1, true, true, RuleAction.ReleaseObserve)]
    [InlineData(RuleStatus.Draft, false, 1, 1, true, true, RuleAction.None)]
    [InlineData(RuleStatus.Observe, true, 1, 1, true, true, RuleAction.ReleaseReleased)]
    [InlineData(RuleStatus.Released, true, 1, 1, true, true, RuleAction.None)]
    [InlineData(RuleStatus.Deprecated, false, 1, 1, true, true, RuleAction.None)]
    public void Next_action_follows_status_cases_and_measurement(
        RuleStatus status, bool enabled, int bad, int good, bool measured, bool passed, RuleAction expected)
    {
        Assert.Equal(expected, ProjectService.ActionOf(Rule(status, enabled), bad, good, measured, passed));
    }

    [Fact]
    public void Overview_of_the_demo_carries_the_actions()
    {
        var rows = ProjectService.Overview(Demo(), activeOnly: false).Rows.ToDictionary(r => r.Id);

        Assert.Equal(RuleAction.Measure, rows["DEMO-001"].Action);
        Assert.Equal(RuleAction.AddCases, rows["DEMO-002"].Action);
        Assert.Equal(RuleAction.ReleaseReleased, rows["DEMO-003"].Action);
        Assert.Equal(RuleAction.None, rows["DEMO-004"].Action);
        Assert.Equal(RuleAction.None, rows["DEMO-005"].Action);
    }

    [Fact]
    public void Untested_rules_come_with_their_most_calls()
    {
        var loaded = RuleLoader.Load(Demo());
        var models = GymMeasure.SelectModels(loaded.Rules.Single(r => r.Id == "DEMO-001"), loaded.Config.Gym, null).Count;

        var untested = Assert.Single(TrainService.Untested(Demo()));

        Assert.Equal("DEMO-001", untested.RuleId);
        Assert.Equal(3 * models * GymMeasure.DefaultRuns, untested.Calls);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("\"promptVersion\":1,", true)]
    [InlineData("\"promptVersion\":2,", true)]
    [InlineData("\"promptVersion\":3,", false)]
    public void Rule_measured_with_an_older_prompt_is_offered_again(string version, bool again)
    {
        var root = Path.Join(_temp, "rules-" + version.Length + again);
        foreach (var file in Directory.EnumerateFiles(Demo(), "*", SearchOption.AllDirectories))
        {
            var copy = Path.Join(root, Path.GetRelativePath(Demo(), file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy, overwrite: true);
        }

        var results = Directory.CreateDirectory(Path.Join(root, "evaluation", "results", "DEMO-001")).FullName;
        File.WriteAllText(Path.Join(results, "20261201-080000.json"),
            "{\"rule\":\"DEMO-001\"," + version + "\"started\":\"2026-12-01T08:00:00Z\",\"runs\":5,\"requiredHits\":4,\"proposal\":\"model-a\",\"models\":[]}");

        var untested = TrainService.Untested(root);

        Assert.Equal(again, untested.Any(u => u is { RuleId: "DEMO-001", Again: true }));
        var row = ProjectService.Overview(root, activeOnly: false).Rows.Single(r => r.Id == "DEMO-001");
        Assert.Equal(again, row.Next.EndsWith(" · measure again (older prompt)", StringComparison.Ordinal));
    }

    [Fact]
    public void Detail_has_text_cases_row_and_levels()
    {
        var detail = TrainService.Detail(Demo(), "DEMO-001");

        Assert.Equal("No silent catch", detail.Rule.Title);
        Assert.Contains("id: DEMO-001", detail.Text, StringComparison.Ordinal);
        Assert.Equal(3, detail.Cases.Count);
        Assert.Equal(RuleAction.Measure, detail.Row.Action);
        Assert.NotEmpty(detail.Levels);
        Assert.Throws<InvalidOperationException>(() => TrainService.Detail(Demo(), "DEMO-999"));
    }

    [Fact]
    public void Opencode_starts_by_link_by_program_or_not_at_all()
    {
        var folder = Path.Join(_temp, "my rules");
        var bin = Directory.CreateDirectory(Path.Join(_temp, "bin")).FullName;
        File.WriteAllText(Path.Join(bin, "opencode.cmd"), "rem synthetic");

        var desktop = new AssistantService(() => ["OpenCode 1.2.3"], _ => null, _temp).StartIn(folder);
        var terminal = new AssistantService(() => [], name => name == "PATH" ? bin : null, _temp).StartIn(folder);
        var none = new AssistantService(() => [], _ => null, _temp).StartIn(folder);

        Assert.Equal("opencode://new-session?directory=" + Uri.EscapeDataString(folder), desktop.Url);
        Assert.Equal(Path.Join(bin, "opencode.cmd"), terminal.Program);
        Assert.False(none.Possible);
        Assert.Equal("Use the skill yaar-gym-improve for rule DEMO-005 in project demo.", AssistantService.ImprovePrompt("DEMO-005", "demo"));
    }

    [Fact]
    public void Opencode_is_opened_the_way_the_user_chose()
    {
        const string Folder = "C:/my rules";
        var bin = Directory.CreateDirectory(Path.Join(_temp, "bin")).FullName;
        File.WriteAllText(Path.Join(bin, "opencode.cmd"), "rem synthetic");
        var service = new AssistantService(() => ["OpenCode 2.1.0"], name => name == "PATH" ? bin : null, _temp);

        var automatic = service.StartIn(Folder, "Improve a & b");
        Assert.Equal("opencode://new-session?directory=C%3A%2Fmy%20rules&prompt=Improve%20a%20%26%20b", automatic.Url);
        Assert.True(automatic.HasPrompt);

        service.Way = OpenCodeWay.DesktopFolder;
        Assert.Equal(("opencode://open-project?directory=C%3A%2Fmy%20rules", false), (service.StartIn(Folder, "x").Url, service.StartIn(Folder, "x").HasPrompt));

        service.Way = OpenCodeWay.Program;
        Assert.Equal((null, Path.Join(bin, "opencode.cmd")), (service.StartIn(Folder, "x").Url, service.StartIn(Folder, "x").Program));

        // Windows does not take very long links: the prompt stays on the clipboard then.
        service.Way = OpenCodeWay.Desktop;
        var longPrompt = service.StartIn(Folder, new string('x', 5000));
        Assert.Equal(("opencode://new-session?directory=C%3A%2Fmy%20rules", false), (longPrompt.Url, longPrompt.HasPrompt));
    }

    [Theory]
    [InlineData("HTTPS_PROXY", "http://proxy.example.local:8080", null)]
    [InlineData("1ABC", "x", "letters, digits")]
    [InlineData("Path", "x", "belongs to Windows")]
    [InlineData("OPENCODE_PASSWORD", "x", "looks like a password or key")]
    [InlineData("ANTHROPIC_API_KEY", "x", "looks like a password or key")]
    [InlineData("OPENCODE_LOG_LEVEL", " ", "Enter a value")]
    public void Only_harmless_variables_are_set(string name, string value, string? problem)
    {
        var set = new Dictionary<string, string?>();
        var variables = new UserVariables(set.GetValueOrDefault, (n, v) => set[n] = v);
        if (problem is null)
        {
            Assert.Null(UserVariables.Problem(name, value));
            variables.Set(name, value);
            Assert.Equal(value, variables.Read(name));
            return;
        }

        Assert.Contains(problem, UserVariables.Problem(name, value), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => variables.Set(name, value));
        Assert.Empty(set);
    }

    [Fact]
    public void A_cancelled_measurement_stops_and_is_marked_failed()
    {
        var runs = Path.Join(_temp, "runs");
        var models = Path.Join(_temp, "models.json");
        SetupService.SetEndpoint(models, "https://llm.example.local");
        var variables = new Dictionary<string, string?> { ["YAAR_API_KEY"] = "synthetic-test-key" };
        var gym = new GymService(new YaarEnvironment(variables.GetValueOrDefault, null, new ModelList()));
        var prepared = gym.Prepare(new GymMeasureRequest(Demo(), "DEMO-001", ModelsFile: models, RunsFolder: runs));
        using var measurement = prepared.Measurement ?? throw new InvalidOperationException(prepared.Error);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => gym.Run(measurement, null, cancel.Token));

        Assert.Equal("failed", Assert.Single(gym.Status(null, runs)).State);
    }

    /// <summary>Lists three models; any chat call fails the test because nothing may be asked after a cancel.</summary>
    private sealed class ModelList : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            var list = JsonSerializer.Serialize(new { data = new[] { new { id = "model-a" }, new { id = "model-b" }, new { id = "gpt-4.1-mini" } } });
            return Task.FromResult(Reply(new StringContent(list)));
        }

        /// <summary>The response goes to the caller, which disposes it.</summary>
        private static HttpResponseMessage Reply(HttpContent content) => new(HttpStatusCode.OK) { Content = content };
    }
}
