using System.Globalization;
using Yaar.Core.Cache;
using Yaar.Core.Review;
using Yaar.Core.Stats;

namespace Yaar.Core.Tests;

/// <summary>Usage statistics: record, outbox, branch yaar-stats, aggregation (change add-rule-usage-stats).</summary>
public sealed class UsageStatsTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private readonly TempRoot _temp = new();
    private readonly GitRunner _git = new();
    private readonly string _bare;
    private readonly string _url;

    public UsageStatsTests()
    {
        // A shared rule repository with its rule branch main.
        _bare = Path.Join(_temp.Root, "rules.git");
        _git.Check(null, "init", "--quiet", "--bare", "-b", "main", _bare);
        var work = Path.Join(_temp.Root, "rules-work");
        _git.Check(null, "clone", "--quiet", _bare, work);
        _git.Check(work, "config", "user.name", "YAAR Test");
        _git.Check(work, "config", "user.email", "test@example.local");
        _git.Check(work, "config", "commit.gpgsign", "false");
        Directory.CreateDirectory(Path.Join(work, "rules", "code"));
        File.WriteAllText(Path.Join(work, "rules", "code", "rule.md"), "rule\n");
        _git.Check(work, "add", "--all");
        _git.Check(work, "commit", "--quiet", "-m", "rules");
        _git.Check(work, "push", "--quiet", "origin", "HEAD:refs/heads/main");
        _url = new Uri(_bare).AbsoluteUri;
    }

    public void Dispose() => _temp.Dispose();

    private static UsageRecord Record(int day, params (string Rule, RuleOutcome Outcome, int Findings)[] rules) => new(
        Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture), Start.AddDays(day), "local", "0.0.0-dev", "https://dev.example.local/org/project/_git/rules", "abc",
        "https://dev.example.local/org/project/_git/app", 10 + day, "def",
        rules.Select(r => new UsageEntry(r.Rule, r.Outcome, r.Findings, r.Outcome == RuleOutcome.NotApplicable ? null : "model-a",
            r.Outcome == RuleOutcome.NotApplicable ? 0 : 1000, r.Outcome == RuleOutcome.NotApplicable ? 0 : 100,
            r.Outcome == RuleOutcome.NotApplicable ? 0m : 0.01m)).ToList());

    private StatsBranch Branch(string name = "stats") => new(_git, Path.Join(_temp.Root, name));

    private string[] BranchFiles() =>
        _git.Check(_bare, "ls-tree", "-r", "--name-only", StatsBranch.Branch).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void Record_holds_ids_and_counts_but_no_code_text_or_people()
    {
        var review = new ReviewResult("https://dev.example.local/org/project/_git/app", 42, "Add secret worker", "refs/heads/feature",
            "s1", "b1", "file:///x", "r1", ["DEMO-001", "DEMO-009"], ["DEMO-009 (no matching files)"], [],
            [new ReviewFinding(1, "DEMO-001", "No silent catch", "L2", Severity.Major, RuleStatus.Released, "src/SecretWorker.cs", 11,
                "Secret message of the finding.", "Secret fix.")], 0.01m,
            [new RuleRun("DEMO-001", RuleOutcome.Finding, 1, "model-a", 1000, 100, 0.01m),
                new RuleRun("DEMO-009", RuleOutcome.NotApplicable, 0, null, 0, 0, 0m)]);

        var record = UsageRecord.From(review, "https://dev.example.local/org/project/_git/rules", pipeline: true, "1.0.0+abc", Start);
        var json = record.ToJson();

        Assert.Equal("pipeline", record.Origin);
        Assert.Contains("\"outcome\": \"not-applicable\"", json, StringComparison.Ordinal);
        Assert.Contains("\"outcome\": \"finding\"", json, StringComparison.Ordinal);
        Assert.Contains("\"pullRequest\": 42", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Secret", json, StringComparison.Ordinal);
        Assert.DoesNotContain("src/", json, StringComparison.Ordinal);
        Assert.Matches(@"^records/2026/12/20261201T080000Z-[0-9a-f]{32}\.json$", record.BranchPath);
        Assert.Equal(record, UsageRecord.Parse(json, "test") with { Rules = record.Rules });
        Assert.Equal(record.Rules, UsageRecord.Parse(json, "test").Rules);
    }

    [Fact]
    public void Old_records_parse_with_defaults()
    {
        const string json = """
            {"id":"a1","time":"2026-12-01T08:00:00Z","origin":"local","yaar":"0.0.0-dev","rulesRepository":"https://dev.example.local/org/project/_git/rules",
             "rulesCommit":"abc","repository":"https://dev.example.local/org/project/_git/app","pullRequest":11,"sourceCommit":"def",
             "rules":[{"id":"DEMO-001","outcome":"checked","findings":0,"model":"model-a","inputTokens":1000,"outputTokens":100,"costUsd":0.01}]}
            """;

        var record = UsageRecord.Parse(json, "test");

        Assert.Equal(UsageRecord.ReviewKind, record.Kind);
        Assert.True(record.CountsForUsage);
        Assert.Null(Assert.Single(record.Rules).Status);
    }

    [Fact]
    public void Entries_keep_the_status_at_run_time_and_cost_only_records_keep_no_outcome()
    {
        var review = new ReviewResult("https://dev.example.local/org/project/_git/app", 42, "t", "refs/heads/f", "s1", "b1", "file:///x", "r1",
            ["DEMO-001"], [], [], [], 0.01m, [new RuleRun("DEMO-001", RuleOutcome.Finding, 2, "model-a", 1000, 100, 0.01m)]);

        var kept = UsageRecord.From(review, "https://dev.example.local/org/project/_git/rules", false, "1.0.0", Start, status: _ => "observe");
        var costOnly = UsageRecord.From(review, "https://dev.example.local/org/project/_git/rules", false, "1.0.0", Start, UsageRecord.CostOnlyKind);

        Assert.Equal("observe", Assert.Single(UsageRecord.Parse(kept.ToJson(), "test").Rules).Status);
        var entry = Assert.Single(costOnly.Rules);
        Assert.Equal((RuleOutcome.Checked, 0, 0.01m), (entry.Outcome, entry.Findings, entry.CostUsd));
        Assert.False(costOnly.CountsForUsage);
    }

    [Fact]
    public void Usage_ignores_cost_only_records()
    {
        var review = Record(1, ("DEMO-001", RuleOutcome.Finding, 1));
        var test = Record(2, ("DEMO-001", RuleOutcome.Checked, 0)) with { Kind = UsageRecord.RuleTestKind };
        var off = Record(3, ("DEMO-001", RuleOutcome.Checked, 0)) with { Kind = UsageRecord.CostOnlyKind };

        var report = UsageStats.Aggregate([review, test, off], ["DEMO-001"], null, 1);

        Assert.Equal(1, report.ReviewCount);
        Assert.Equal((1, 1), (report.Rules[0].Reviews, report.Rules[0].WithFinding));
    }

    [Fact]
    public void Outbox_lists_records_oldest_first_and_reports_broken_files()
    {
        var outbox = new UsageOutbox(Path.Join(_temp.Root, "stats"));
        var later = Record(2, ("DEMO-001", RuleOutcome.Checked, 0));
        var earlier = Record(1, ("DEMO-001", RuleOutcome.Checked, 0));
        outbox.Write(later);
        outbox.Write(earlier);
        File.WriteAllText(Path.Join(_temp.Root, "stats", "outbox", "broken.json"), "{");
        var problems = new List<string>();

        var pending = outbox.Pending(problems);

        Assert.Equal(new[] { earlier.Id, later.Id }, pending.Select(p => p.Record.Id));
        Assert.Contains(problems, p => p.Contains("broken.json", StringComparison.Ordinal));
        Assert.Equal(Path.Join(_temp.Root, "custom"), UsageOutbox.ResolveFolder(null, n => n == "YAAR_STATS" ? Path.Join(_temp.Root, "custom") : null));
    }

    [Fact]
    public void Records_go_to_a_branch_without_rule_files_and_the_rule_branch_stays()
    {
        var main = _git.Check(_bare, "rev-parse", "main");
        UsageRecord[] records = [Record(1, ("DEMO-001", RuleOutcome.Checked, 0)), Record(2, ("DEMO-001", RuleOutcome.Finding, 2)), Record(3)];

        var result = Branch().Collect(_url, records);

        Assert.Equal(3, result.Added);
        Assert.Equal(_git.Check(_bare, "rev-parse", "main"), main);
        var files = BranchFiles();
        Assert.Equal(3, files.Length);
        Assert.All(files, f => Assert.StartsWith("records/2026/12/", f, StringComparison.Ordinal));
        Assert.Equal(records.Select(r => r.Id).Order(StringComparer.Ordinal),
            Branch("reader").Read(_url).Select(r => r.Id).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Records_on_the_branch_of_yade_are_read_and_continued()
    {
        var old = Record(1, ("DEMO-001", RuleOutcome.Checked, 0));
        Branch("before").Collect(_url, [old]);
        _git.Check(_bare, "branch", "-m", StatsBranch.Branch, FormerName.StatsBranch);

        Assert.Equal(old.Id, Assert.Single(Branch().Read(_url)).Id);
        Assert.Equal(1, Branch().Collect(_url, [old, Record(2)]).Added);

        Assert.Equal(2, BranchFiles().Length);
        Assert.Equal(2, Branch("reader").Read(_url).Count);
        Assert.Equal("1", _git.Check(_bare, "rev-list", "--count", FormerName.StatsBranch));
    }

    [Fact]
    public void Record_already_on_the_branch_is_not_stored_twice()
    {
        UsageRecord[] records = [Record(1, ("DEMO-001", RuleOutcome.Checked, 0)), Record(2, ("DEMO-001", RuleOutcome.Checked, 0))];
        Branch().Collect(_url, records);

        var again = Branch().Collect(_url, [records[0], Record(3)]);

        Assert.Equal(1, again.Added);
        Assert.Equal(2, again.Stored.Count);
        Assert.Equal(3, BranchFiles().Length);
        Assert.Equal("2", _git.Check(_bare, "rev-list", "--count", StatsBranch.Branch));
    }

    [Fact]
    public void Rejected_push_is_retried_and_nothing_is_lost()
    {
        Branch("computer-a").Collect(_url, [Record(1, ("DEMO-001", RuleOutcome.Checked, 0))]);
        var hook = Path.Join(_bare, "hooks", "pre-receive");
        File.WriteAllText(hook, "#!/bin/sh\nif [ -f once ]; then exit 0; fi\ntouch once\necho 'simulated race: rejected' >&2\nexit 1\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var result = Branch("computer-b").Collect(_url, [Record(2, ("DEMO-001", RuleOutcome.Finding, 1))]);

        Assert.Equal(1, result.Added);
        Assert.Equal(2, BranchFiles().Length);
    }

    [Fact]
    public void Several_at_once_in_the_same_clone_lose_nothing()
    {
        var records = Enumerable.Range(1, 6).Select(day => Record(day, ("DEMO-001", RuleOutcome.Checked, 0))).ToList();

        Parallel.ForEach(records, record => Branch().Collect(_url, [record]));

        Assert.Equal(records.Select(r => r.Id).Order(StringComparer.Ordinal), Branch().Read(_url).Select(r => r.Id).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Unreachable_repository_is_an_error_and_read_of_a_new_repository_is_empty()
    {
        var missing = new Uri(Path.Join(_temp.Root, "missing.git")).AbsoluteUri;

        var error = Assert.Throws<InvalidOperationException>(() => Branch().Collect(missing, [Record(1)]));

        Assert.StartsWith("rule repository not reachable", error.Message, StringComparison.Ordinal);
        Assert.Empty(Branch().Read(_url));
    }

    [Fact]
    public void Rule_that_never_applies_is_marked()
    {
        var records = Enumerable.Range(0, 20).Select(d => Record(d, ("DEMO-001", RuleOutcome.NotApplicable, 0), ("DEMO-002", RuleOutcome.Checked, 0)));

        var report = UsageStats.Aggregate(records, ["DEMO-001", "DEMO-002", "DEMO-003"], null, 20);

        var never = report.Rules[0];
        Assert.Equal(("DEMO-001", 20, 0, 0L, UsageStats.NeverApplicable), (never.RuleId, never.Reviews, never.Applicable, never.InputTokens, never.Mark));
        Assert.Null(never.LastApplied);
        var noFinding = report.Rules[1];
        Assert.Equal((20, 20, 0, UsageStats.NoFinding), (noFinding.Applicable, noFinding.CheckedWithoutFinding, noFinding.WithFinding, noFinding.Mark));
        Assert.Equal(20 * 1100L, noFinding.InputTokens + noFinding.OutputTokens);
        Assert.Equal(0.2m, noFinding.CostUsd);
        Assert.True(noFinding.CostComplete);
        Assert.Equal(Start.AddDays(19), noFinding.LastApplied);
        Assert.Equal(new RuleUsage("DEMO-003", 0, 0, 0, 0, 0, 0, 0, 0, null, true, null, null), report.Rules[2]);
    }

    [Fact]
    public void Too_few_reviews_have_no_mark_and_findings_are_counted()
    {
        var records = new[]
        {
            Record(1, ("DEMO-001", RuleOutcome.Finding, 2)),
            Record(2, ("DEMO-001", RuleOutcome.Checked, 0)),
            Record(3, ("DEMO-001", RuleOutcome.Error, 0)),
        };

        var row = UsageStats.Aggregate(records, ["DEMO-001"], null, 20).Rules[0];

        Assert.Equal((3, 2, 1, 1, 2, 1), (row.Reviews, row.Applicable, row.CheckedWithoutFinding, row.WithFinding, row.Findings, row.Errors));
        Assert.Null(row.Mark);
    }

    [Fact]
    public void Since_and_duplicates_and_removed_rules()
    {
        var old = Record(1, ("DEMO-001", RuleOutcome.Checked, 0));
        var recent = Record(5, ("DEMO-001", RuleOutcome.Finding, 1), ("DEMO-099", RuleOutcome.Checked, 0));

        var report = UsageStats.Aggregate([old, recent, recent], ["DEMO-001"], Start.AddDays(3), 1);

        Assert.Equal(1, report.ReviewCount);
        Assert.Equal((1, 1, (string?)null), (report.Rules[0].Reviews, report.Rules[0].WithFinding, report.Rules[0].Mark));
        Assert.Equal((1, 1100L), (report.OtherRuleEntries, report.OtherRuleTokens));
    }
}
