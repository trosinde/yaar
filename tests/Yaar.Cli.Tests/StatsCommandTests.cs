using System.Globalization;
using System.Text.Json;
using Yaar.Core.Cache;
using Yaar.Core.Review;
using Yaar.Core.Stats;

namespace Yaar.Cli.Tests;

/// <summary><c>yaar stats collect|show</c> against a local bare rule repository (change add-rule-usage-stats).</summary>
public sealed class StatsCommandTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly GitRunner _git = new();
    private readonly string _bare;
    private readonly string _url;
    private readonly string _rules;
    private readonly string _stats;

    public StatsCommandTests()
    {
        _bare = Path.Join(_temp, "rules.git");
        _git.Check(null, "init", "--quiet", "--bare", "-b", "main", _bare);
        _url = new Uri(_bare).AbsoluteUri;
        _rules = Path.Join(_temp, "rules");
        _git.Check(null, "clone", "--quiet", _url, _rules);
        _git.Check(_rules, "config", "user.name", "YAAR Test");
        _git.Check(_rules, "config", "user.email", "test@example.local");
        _git.Check(_rules, "config", "commit.gpgsign", "false");
        var demo = Path.Join(FindRoot(), "demo");
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Join(_rules, Path.GetRelativePath(demo, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        _git.Check(_rules, "add", "--all");
        _git.Check(_rules, "commit", "--quiet", "-m", "rules");
        _git.Check(_rules, "push", "--quiet", "origin", "HEAD:refs/heads/main");
        _stats = Path.Join(_temp, "stats");
    }

    public void Dispose() => DeleteFolder(_temp);

    private static void DeleteFolder(string folder)
    {
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(folder, recursive: true);
    }

    private (int ExitCode, string Text) Run(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var code = StatsCommand.Run([.. args, "--stats", _stats], output, _ => null);
        return (code ?? -1, output.ToString());
    }

    private UsageRecord Write(int day, params (string Rule, RuleOutcome Outcome)[] rules)
    {
        var record = new UsageRecord(Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture), new DateTimeOffset(2026, 12, 1 + day, 9, 0, 0, TimeSpan.Zero),
            "local", "0.0.0-dev", _url, null, "https://dev.example.local/org/project/_git/app", day, "abc",
            rules.Select(r => r.Outcome == RuleOutcome.NotApplicable
                ? new UsageEntry(r.Rule, r.Outcome, 0, null, 0, 0, 0m)
                : new UsageEntry(r.Rule, r.Outcome, r.Outcome == RuleOutcome.Finding ? 1 : 0, "model-a", 1000, 100, 0.01m)).ToList());
        new UsageOutbox(_stats).Write(record);
        return record;
    }

    [Fact]
    public void Collect_moves_the_outbox_into_the_branch_and_show_counts_per_rule()
    {
        Write(1, ("DEMO-003", RuleOutcome.Finding), ("DEMO-004", RuleOutcome.NotApplicable));
        Write(2, ("DEMO-003", RuleOutcome.Checked), ("DEMO-004", RuleOutcome.NotApplicable));
        var main = _git.Check(_bare, "rev-parse", "main");

        var (code, text) = Run("collect", _rules);

        Assert.Equal(0, code);
        Assert.Contains($"2 records collected into {_url} (yaar-stats)", text, StringComparison.Ordinal);
        Assert.Empty(new UsageOutbox(_stats).Pending());
        Assert.Equal(main, _git.Check(_bare, "rev-parse", "main"));

        Write(3, ("DEMO-003", RuleOutcome.Checked));
        var (showCode, table) = Run("show", _rules);

        Assert.Equal(0, showCode);
        Assert.Contains("Usage of 2 rules in review over 3 reviews (1 not collected yet)", table, StringComparison.Ordinal);
        var lines = table.Split('\n', StringSplitOptions.TrimEntries);
        Assert.Matches(@"^DEMO-003\s+3\s+3\s+2\s+1\s+1\s+0\s+3,300\s+0\.030\s+0\.000\s+2026-12-04\s*$", lines.Single(l => l.StartsWith("DEMO-003", StringComparison.Ordinal)));
        Assert.Matches(@"^DEMO-004\s+2\s+0\s+0\s+0\s+0\s+0\s+0\s+0\.000\s+0\.000\s+never\s*$", lines.Single(l => l.StartsWith("DEMO-004", StringComparison.Ordinal)));
    }

    [Fact]
    public void Show_json_has_one_object_per_rule_and_marks_from_min_reviews()
    {
        File.WriteAllText(Path.Join(_rules, "yaar.json"), """{ "stats": { "minReviews": 2 } }""");
        Write(1, ("DEMO-004", RuleOutcome.NotApplicable), ("DEMO-003", RuleOutcome.Checked));
        Write(2, ("DEMO-004", RuleOutcome.NotApplicable), ("DEMO-003", RuleOutcome.Checked));

        var (code, json) = Run("show", _rules, "--json");

        Assert.Equal(0, code);
        using var document = JsonDocument.Parse(json);
        var rows = document.RootElement.EnumerateArray().ToDictionary(r => r.GetProperty("ruleId").GetString()!, r => r.GetProperty("mark").GetString());
        Assert.Equal(new Dictionary<string, string?> { ["DEMO-003"] = "no finding", ["DEMO-004"] = "never applicable" }, rows);
        Assert.All(document.RootElement.EnumerateArray(), r => Assert.Equal(0m, r.GetProperty("trainingUsd").GetDecimal()));
    }

    [Fact]
    public void Show_json_has_training_usd()
    {
        Write(1, ("DEMO-003", RuleOutcome.Checked));
        var results = Path.Join(_rules, "evaluation", "results", "DEMO-003");
        Directory.CreateDirectory(results);
        File.WriteAllText(Path.Join(results, "20261202-080000.json"), """
            {"rule":"DEMO-003","started":"2026-12-02T08:00:00Z","runs":2,"models":[
              {"model":"model-a","cases":[{"name":"bad","runs":[{"costUsd":0.25},{"costUsd":0.25}]}]},
              {"model":"copilot/model-b","cases":[{"name":"bad","runs":[{"costUsd":null},{"costUsd":null}]}]}]}
            """);

        var (code, json) = Run("show", _rules, "--json");

        Assert.Equal(0, code);
        using var document = JsonDocument.Parse(json);
        var row = document.RootElement.EnumerateArray().Single(r => r.GetProperty("ruleId").GetString() == "DEMO-003");
        Assert.Equal(0.5m, row.GetProperty("trainingUsd").GetDecimal());
    }

    [Fact]
    public void Nothing_to_collect_and_unreachable_repository_keeps_the_records()
    {
        Assert.Equal((0, "Nothing to collect."), (Run("collect").ExitCode, Run("collect").Text.Trim()));

        var record = Write(1, ("DEMO-003", RuleOutcome.Checked));
        DeleteFolder(_bare);
        var (code, text) = Run("collect");

        Assert.Equal(1, code);
        Assert.Contains("1 records stay in the outbox", text, StringComparison.Ordinal);
        Assert.Equal(record.Id, Assert.Single(new UsageOutbox(_stats).Pending()).Record.Id);
    }

    [Fact]
    public void Show_needs_a_rule_folder_with_a_remote()
    {
        var local = Path.Join(_temp, "local-rules");
        Directory.CreateDirectory(local);
        _git.Check(local, "init", "--quiet");

        var (code, text) = Run("show", local);

        Assert.Equal(1, code);
        Assert.Contains("has no remote 'origin'", text, StringComparison.Ordinal);
        Assert.Null(StatsCommand.Run(["show"], TextWriter.Null, _ => null));
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }
}
