using System.Globalization;

namespace Yade.Cli.Tests;

public sealed class GymCommandTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _root;

    public GymCommandTests()
    {
        _root = Path.Join(_temp, "rules-repo");
        var demo = Path.Join(FindRoot(), "demo");
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories))
        {
            var target = Path.Join(_root, Path.GetRelativePath(demo, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private (int ExitCode, string[] Lines, GymFakeEndpoint Endpoint) Run(
        Func<string, string, int, (int Status, string Content)> script, params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var endpoint = new GymFakeEndpoint(["model-a", "model-b", "gpt-4.1-mini"], script);
        string[] all = [.. args, "--models-file", Path.Join(_root, "models", "models.json"), "--cache", Path.Join(_temp, "cache")];
        var code = GymCommand.Run(all, output, Environment, endpoint);
        var lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        _progress = lines.TakeWhile(l => !l.StartsWith("DEMO-", StringComparison.Ordinal)).ToArray();
        return (code ?? -1, lines.Where(l => !l.StartsWith('[') && !l.StartsWith("Measuring ", StringComparison.Ordinal)
            && !l.StartsWith("Cheapest model first", StringComparison.Ordinal)).ToArray(), endpoint);
    }

    private string[] _progress = [];

    private string? Environment(string name) => name switch
    {
        "YADE_API_KEY" => "test-key",
        "YADE_GYM_RUNS" => Path.Join(_temp, "gym-runs"),
        _ => null,
    };

    private static (int, string) Correct(string _, string user, int __) => GymFakeEndpoint.Correct(user);

    [Fact]
    public void Demo_rule_is_measured_with_the_model_set_and_exit_code_is_0()
    {
        var (code, lines, endpoint) = Run(Correct, "measure", _root, "DEMO-001", "--all");

        Assert.Equal(0, code);
        Assert.Equal("DEMO-001 No silent catch · 3 cases (dry run only) · 5 runs", lines[0]);
        Assert.StartsWith("model-a", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("model-b", lines[2], StringComparison.Ordinal);
        Assert.StartsWith("gpt-4.1-mini", lines[3], StringComparison.Ordinal);
        Assert.Contains("■■■■■", lines[1], StringComparison.Ordinal);
        Assert.Contains("cost unknown", lines[3], StringComparison.Ordinal);
        Assert.Equal("Proposal: model-b", lines[4]);
        Assert.StartsWith("Result: evaluation/results/DEMO-001/", lines[5], StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(_root, lines[5]["Result: ".Length..])));
        Assert.Equal(45, endpoint.ChatModels.Count);
    }

    [Fact]
    public void Measure_prints_one_progress_line_per_call_and_a_status_file()
    {
        var (code, _, _) = Run(Correct, "measure", _root, "DEMO-001", "--models", "model-a", "--runs", "2");

        Assert.Equal(0, code);
        Assert.Equal("Measuring DEMO-001: 1 models × 3 cases × 2 runs = up to 6 calls, up to 4 at once", _progress[0]);
        var calls = _progress.Where(l => l.StartsWith('[')).ToList();
        Assert.Equal(6, calls.Count);
        Assert.Matches(@"^\[1/6\] model-a · .+ · run [12]/2 · (hit|miss) · \d+\.\d s · about \d+ (s|min) left$", calls[0]);
        Assert.StartsWith("[6/6] model-a", calls[5], StringComparison.Ordinal);
        Assert.DoesNotContain("left", calls[5], StringComparison.Ordinal);

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Equal(0, GymCommand.Run(["status"], output, Environment));
        var status = output.ToString();
        Assert.Contains("| DEMO-001 | 6/6 (100%) |", status, StringComparison.Ordinal);
        Assert.Contains("| finished | model-a |", status, StringComparison.Ordinal);
        Assert.Contains("0 running, at most 3 at once.", status, StringComparison.Ordinal);
    }

    [Fact]
    public void Measure_refuses_when_too_many_are_running()
    {
        var runs = new Yade.Core.Gym.GymRuns(Path.Join(_temp, "gym-runs"));
        foreach (var rule in new[] { "API-001", "API-002" })
        {
            runs.Write(new Yade.Core.Gym.GymRunStatus(rule, Path.Join(_temp, "other"), System.Environment.ProcessId,
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, 1, 10, Yade.Core.Gym.GymRuns.Running, null));
        }

        var (code, lines, endpoint) = Run(Correct, "measure", _root, "DEMO-001", "--max-measurements", "2");

        Assert.Equal(1, code);
        Assert.StartsWith("error: 2 measurements are running (", lines[0], StringComparison.Ordinal);
        Assert.Contains("at most 2 at once", lines[0], StringComparison.Ordinal);
        Assert.Empty(endpoint.ChatModels);
    }

    [Fact]
    public void Show_prints_the_last_measurement_as_one_table_with_cost()
    {
        var (_, measured, _) = Run(Correct, "measure", _root, "DEMO-001", "--models", "model-a,gpt-4.1-mini", "--runs", "2", "--all");
        var file = measured.Single(l => l.StartsWith("Result: ", StringComparison.Ordinal))["Result: ".Length..];

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Equal(0, GymCommand.Run(["show", _root, "DEMO-001", "--models-file", Path.Join(_root, "models", "models.json")], output, Environment));
        var shown = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Assert.Matches(@"^DEMO-001 No silent catch · measured \d{4}-\d{2}-\d{2} \d{2}:\d{2} · 3 cases \(dry run only\) · 2 runs, gate 1 needs 2 of 2$", shown[0]);
        Assert.Equal(file, shown[1]);
        Assert.StartsWith("| Model | ", shown[2], StringComparison.Ordinal);
        Assert.EndsWith(" | Total | Gate 1 | Cost USD | Ø time |", shown[2], StringComparison.Ordinal);
        var modelA = shown.Single(l => l.StartsWith("| model-a |", StringComparison.Ordinal)).Split('|', StringSplitOptions.TrimEntries);
        Assert.Equal("■■", modelA[2]);
        Assert.Equal("100 %", modelA[^5]);
        Assert.Equal("passed", modelA[^4]);
        Assert.Matches(@"^\d+\.\d{3}$", modelA[^3]);
        Assert.Contains(shown, l => l.StartsWith("| gpt-4.1-mini |", StringComparison.Ordinal) && l.Contains("| unknown |", StringComparison.Ordinal));
        Assert.Contains("Total cost: unknown (prices missing in the model settings) for 12 calls", shown);
        Assert.Equal("Proposal: model-a", shown[^1]);
    }

    [Fact]
    public void Show_list_has_one_line_per_measurement()
    {
        Run(Correct, "measure", _root, "DEMO-001", "--models", "model-a", "--runs", "2");
        Thread.Sleep(1100);
        Run(Correct, "measure", _root, "DEMO-001", "--models", "model-a", "--runs", "2");

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Assert.Equal(0, GymCommand.Run(["show", _root, "DEMO-001", "--list"], output, Environment));
        var lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Assert.Equal(2, lines.Length);
        Assert.Matches(@"^1  \d{4}-\d{2}-\d{2} \d{2}:\d{2}  proposal model-a  model-a 100 %$", lines[0]);
    }

    [Fact]
    public void Show_without_measurement_says_so()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal(1, GymCommand.Run(["show", _root, "DEMO-001"], output, Environment));
        Assert.Equal("No measurement of DEMO-001 yet; run yade gym measure first.", output.ToString().Trim());
    }

    [Fact]
    public void Status_without_measurements_says_so()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal(0, GymCommand.Run(["status"], output, Environment));
        Assert.Equal("No measurement running or finished in the last day.", output.ToString().Trim());
    }

    [Fact]
    public void Cheapest_model_first_and_the_others_only_when_it_fails()
    {
        var (code, lines, endpoint) = Run(Correct, "measure", _root, "DEMO-001");

        Assert.Equal(0, code);
        Assert.All(endpoint.ChatModels, m => Assert.Equal("model-b", m));
        Assert.Equal(15, endpoint.ChatModels.Count);
        Assert.Contains(lines, l => l.StartsWith("model-a", StringComparison.Ordinal) && l.EndsWith("not measured: cheaper model model-b passed", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("gpt-4.1-mini", StringComparison.Ordinal) && l.Contains("not measured", StringComparison.Ordinal));
        Assert.Contains("Proposal: model-b", lines);
    }

    [Fact]
    public void A_model_that_cannot_pass_stops_early()
    {
        var (code, lines, endpoint) = Run((_, _, _) => (200, GymFakeEndpoint.NoFindings), "measure", _root, "DEMO-001", "--models", "model-a");

        Assert.Equal(1, code);
        Assert.True(endpoint.ChatModels.Count < 15, $"{endpoint.ChatModels.Count} calls");
        Assert.Contains(lines, l => l.StartsWith("stopped early: '", StringComparison.Ordinal) && l.Contains("gate 1 needs 4", StringComparison.Ordinal));
    }

    [Fact]
    public void Models_option_replaces_the_set()
    {
        var (code, lines, _) = Run(Correct, "measure", _root, "DEMO-001", "--models", "model-a", "--runs", "2");

        Assert.Equal(0, code);
        Assert.Equal("DEMO-001 No silent catch · 3 cases (dry run only) · 2 runs", lines[0]);
        Assert.Equal("Proposal: model-a", lines[2]);
    }

    [Fact]
    public void No_model_passing_exits_with_1()
    {
        var (code, lines, _) = Run((_, _, _) => (200, GymFakeEndpoint.NoFindings), "measure", _root, "DEMO-001", "--models", "model-a");

        Assert.Equal(1, code);
        Assert.Contains("Proposal: none (no model passed gate 1 and gate 2)", lines);
    }

    [Fact]
    public void Unknown_model_stops_before_any_call()
    {
        var (code, lines, endpoint) = Run(Correct, "measure", _root, "DEMO-001", "--models", "nope");

        Assert.Equal(1, code);
        Assert.StartsWith("error: unknown model 'nope'; available:", lines[0], StringComparison.Ordinal);
        Assert.Empty(endpoint.ChatModels);
    }

    [Fact]
    public void Unknown_rule_exits_with_1()
    {
        var (code, lines, _) = Run(Correct, "measure", _root, "DEMO-999");

        Assert.Equal(1, code);
        Assert.Equal("error: rule 'DEMO-999' not found or invalid", lines[^1]);
    }

    [Fact]
    public void Rule_without_cases_exits_with_1()
    {
        var (code, lines, _) = Run(Correct, "measure", _root, "DEMO-002");

        Assert.Equal(1, code);
        Assert.Equal("error: DEMO-002 needs at least 1 bad and 1 good case (found 0 bad, 0 good)", lines[0]);
    }

    [Fact]
    public void Bad_number_exits_with_2()
    {
        var (code, _, _) = Run(Correct, "measure", _root, "DEMO-001", "--runs", "zero");

        Assert.Equal(2, code);
    }

    [Fact]
    public void Missing_arguments_print_usage()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal(2, CommandLine.Run(["gym", "measure"], output));
        Assert.StartsWith("Usage:", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Classify_prints_proposal_reason_and_similar_rules()
    {
        var (code, lines, _) = Run(
            (_, _, _) => (200, """{"level":"L2","severity":"major","reason":"Hides failures.","similar":[]}"""),
            "classify", _root, "DEMO-001", "--model", "model-a");

        Assert.Equal(0, code);
        Assert.Equal("DEMO-001 No silent catch", lines[0]);
        Assert.Equal("Proposal: L2 major (now: L2 major)", lines[1]);
        Assert.Equal("Reason: Hides failures.", lines[2]);
        Assert.StartsWith("Similar: ", lines[3], StringComparison.Ordinal);
    }

    [Fact]
    public void Measure_then_release_without_commit()
    {
        Run(Correct, "measure", _root, "DEMO-001", "--models", "model-b");

        var (code, lines, _) = Run(Correct, "release", _root, "DEMO-001", "--status", "observe", "--severity", "major", "--no-commit");

        Assert.Equal(0, code);
        Assert.Equal("Release DEMO-001 as observe with model-b (gate 1 5/5, gate 2 0 false positives)", lines[0]);
        Assert.Equal("Changed rules/code/no-silent-catch.md; not committed.", lines[1]);
        var rule = File.ReadAllText(Path.Join(_root, "rules", "code", "no-silent-catch.md"));
        Assert.Contains("status: observe", rule, StringComparison.Ordinal);
        Assert.Contains("model: model-b", rule, StringComparison.Ordinal);
    }

    [Fact]
    public void Release_without_measurement_exits_with_1()
    {
        var (code, lines, _) = Run(Correct, "release", _root, "DEMO-001", "--no-commit");

        Assert.Equal(1, code);
        Assert.Equal("error: no measurement for DEMO-001; run yade gym measure first", lines[0]);
    }

    [Fact]
    public void Add_case_appends_a_good_case()
    {
        var local = Path.Join(_temp, "retry.cs");
        File.WriteAllText(local, "class Retry { }\n");

        var (code, lines, _) = Run(Correct, "add-case", _root, "DEMO-001", "--name", "good: retry", "--expect", "clean",
            "--file", "src/Retry.cs", "--from", local);

        Assert.Equal(0, code);
        Assert.Equal("Added case 'good: retry' to DEMO-001 in evaluation/expected-findings.md.", lines[0]);
        Assert.Contains("### good: retry", File.ReadAllText(Path.Join(_root, "evaluation", "expected-findings.md")), StringComparison.Ordinal);
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yade.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yade.slnx not found above the test output.");
    }
}
