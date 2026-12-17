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
        var code = GymCommand.Run(all, output, n => n == "YADE_API_KEY" ? "test-key" : null, endpoint);
        return (code ?? -1, output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), endpoint);
    }

    private static (int, string) Correct(string _, string user, int __) => GymFakeEndpoint.Correct(user);

    [Fact]
    public void Demo_rule_is_measured_with_the_model_set_and_exit_code_is_0()
    {
        var (code, lines, endpoint) = Run(Correct, "measure", _root, "DEMO-001");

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
        Assert.Contains("Proposal: none (no model passed gate 1)", lines);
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
