using System.Text.Json.Nodes;
using Yade.Core;
using Yade.Core.Review;

namespace Yade.Application.Tests;

/// <summary>Quality report, rule effectiveness and review coverage (change add-manager-reporting), end to end with a
/// local git repository, a fake Azure DevOps (open and completed pull requests, votes, threads) and fake models.</summary>
public sealed class ReportingServiceTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 19);
    private static readonly ReportPeriod December = new(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
    private readonly ReviewFixture _fixture = new();

    public ReportingServiceTests() => _fixture.Azure.Completed = true;

    public void Dispose() => _fixture.Dispose();

    private ReportingService Service() => new(_fixture.Environment());

    // Change fix-quality-report-rule-scope: observe rules in scope, covered reviews, no fake zero.

    private void OnlyObserveRules()
    {
        var file = Path.Join(_fixture.Rules, "rules", "naming", "naming-guideline.md");
        File.WriteAllText(file, File.ReadAllText(file).Replace("status: released", "status: observe", StringComparison.Ordinal));
    }

    [Fact]
    public void Quality_scope_defaults_to_observe_without_released_rules_and_marks_observe_findings()
    {
        OnlyObserveRules();
        var service = Service();

        var plan = service.PlanQuality(_fixture.Project, December, includeOpen: true);
        Assert.Equal((QualityScope.ReleasedAndObserve, false), (plan.Scope, plan.HasReleased));
        Assert.Equal(new[] { "DEMO-003", "DEMO-004" }, plan.RulesInScope);
        service.RunQuality(_fixture.Project, plan, 4, "0.0.0-test", cancel: TestContext.Current.CancellationToken);

        var report = service.Quality(_fixture.Project, service.PlanQuality(_fixture.Project, December, includeOpen: true), Today);
        Assert.Equal(3, report.Reviewed);
        Assert.True(report.ObserveFindings > 0);
        Assert.Equal(report.Critical + report.Major + report.Minor, report.ObserveFindings);
        Assert.True(Assert.Single(report.Rules, r => r.RuleId == "DEMO-004").Observe);
        Assert.Equal("DEMO-004 · observe", report.Rules.Single(r => r.RuleId == "DEMO-004").Label);
        Assert.Contains("released and observe rules", report.ToMarkdown(), StringComparison.Ordinal);
    }

    [Fact]
    public void Quality_with_released_scope_and_no_released_rule_reviews_nothing()
    {
        OnlyObserveRules();
        var service = Service();

        var plan = service.PlanQuality(_fixture.Project, December, includeOpen: true, QualityScope.Released);
        var lines = service.RunQuality(_fixture.Project, plan, 4, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        var report = service.Quality(_fixture.Project, plan, Today);

        Assert.True(plan.NoRuleInScope);
        Assert.Empty(plan.New);
        Assert.Empty(lines);
        Assert.Equal((true, 0, 0), (report.NoRuleInScope, report.Reviewed, report.Months.Count));
        Assert.Equal("No rule in scope", report.EmptyText);
    }

    [Fact]
    public void Quality_reuses_the_review_run_and_reviews_completed_pull_requests_again_for_observe()
    {
        var service = Service();
        var released = service.PlanQuality(_fixture.Project, December, includeOpen: true);
        Assert.Equal(QualityScope.Released, released.Scope);
        service.RunQuality(_fixture.Project, released, 4, "0.0.0-test", cancel: TestContext.Current.CancellationToken);

        // The open pull request 42 ran with observe and released rules; the completed ones with the released rules only.
        var both = service.PlanQuality(_fixture.Project, December, includeOpen: true, QualityScope.ReleasedAndObserve);

        Assert.Equal(new[] { 41, 40 }, both.New.Select(p => p.PullRequest.Id));
        Assert.Equal(1, both.Covered);
        Assert.Equal(1, service.Quality(_fixture.Project, both, Today).Reviewed);
    }

    [Fact]
    public void Quality_report_reviews_new_pull_requests_once_and_counts_released_findings()
    {
        var service = Service();
        var plan = service.PlanQuality(_fixture.Project, December, includeOpen: true);
        Assert.Equal(new[] { 42, 41, 40 }, plan.PullRequests.Select(p => p.PullRequest.Id));
        Assert.Equal(3, plan.New.Count);
        Assert.True(plan.Calls > 0);

        var lines = service.RunQuality(_fixture.Project, plan, 4, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        Assert.Equal(3, lines.Count(l => !l.Skipped && !l.Failed));
        var again = service.PlanQuality(_fixture.Project, December, includeOpen: true);
        Assert.Empty(again.New);

        var report = service.Quality(_fixture.Project, again, Today);
        Assert.Equal((3, 3), (report.PullRequests, report.Reviewed));
        var summary = Assert.Single(report.Rules, r => r.RuleId == "DEMO-004");
        Assert.Equal((3, 3), (summary.PrsWithFinding, summary.PrsApplicable));
        Assert.DoesNotContain(report.Rules, r => r.RuleId == "DEMO-003");
        var month = Assert.Single(report.Months);
        Assert.Equal(("2026-12", true, 3), (month.Month, month.Partial, month.Minor));
        Assert.Equal("src/Demo/", Assert.Single(report.Hotspots).Name);
        Assert.Equal(3, report.Levels.Sum(l => l.Count));
        Assert.Contains("# Quality report · demo", report.ToMarkdown(), StringComparison.Ordinal);
        Assert.Contains("<h1>Quality report · demo</h1>", report.ToHtml(), StringComparison.Ordinal);
        Assert.Equal(0, report.Fixed.PullRequests);
        Assert.Equal("no completed PR was reviewed at an earlier commit", report.FixedText);
    }

    [Fact]
    public void Fixed_before_merge_counts_findings_of_earlier_commits_that_are_gone_at_the_merge()
    {
        static ReviewFinding F(string rule, string file, int line) =>
            new(1, rule, "t", "L2", Severity.Major, RuleStatus.Released, file, line, "m", null);
        static ReviewResult R(int pr, string commit, params ReviewFinding[] findings) =>
            new(ReviewFixture.Repo, pr, "t", "refs/heads/f", commit, "base", "file:///x", null, ["DEMO-001", "DEMO-004"], [], [], findings, 0m);

        // PR 1: two findings at commit a, one moved by two lines at b, the other gone at the merge commit c.
        var oneFinal = R(1, "c", F("DEMO-001", "src/A.cs", 12));
        var oneHistory = new[] { R(1, "a", F("DEMO-001", "src/A.cs", 10), F("DEMO-004", "src/B.cs", 5)), R(1, "b", F("DEMO-001", "src/A.cs", 11)), oneFinal };
        // PR 2: only reviewed at the merge commit – not in the base.
        var twoFinal = R(2, "z", F("DEMO-001", "src/C.cs", 3));
        // PR 3: a finding of a rule that is not released is not counted.
        var threeFinal = R(3, "y");
        var threeHistory = new[] { R(3, "x", F("DEMO-003", "src/D.cs", 1), F("DEMO-004", "src\\E.cs", 7)), threeFinal };

        var result = ReportingService.CountFixed(
            [(oneFinal, oneHistory), (twoFinal, new[] { twoFinal }), (threeFinal, threeHistory)],
            new HashSet<string>(["DEMO-001", "DEMO-004"], StringComparer.Ordinal));

        Assert.Equal(2, result.PullRequests);
        Assert.Equal(new FixedCount(3, 2), result.Total);
        Assert.Equal(new FixedCount(1, 0), result.Rules["DEMO-001"]);
        Assert.Equal(new FixedCount(2, 2), result.Rules["DEMO-004"]);
        Assert.Equal("67 % (2 of 3)", result.Total.ToString());
    }

    [Fact]
    public void Coverage_counts_group_reviews_and_lists_severe_findings_without_one()
    {
        using (var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project))
        {
            var completed = workflow.Completed(December.Start).Select(p => p.PullRequest).ToList();
            workflow.Run(completed, new ReviewSelection(), skipUnchanged: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        }

        var report = Service().Coverage(_fixture.Project, December, "[Demo]\\Architecture", Today);

        Assert.Equal((2, 2, 1), (report.Completed, report.ReviewedByYade, report.WithGroupReview));
        var row = Assert.Single(report.WithoutReview);
        Assert.Equal((40, "DEMO-003", Severity.Critical, "src/Demo/"), (row.PullRequest, row.RuleId, row.Severity, row.Path));
        Assert.Equal(new CoverageMonth("2026-12", 1, 1, true), Assert.Single(report.Months));

        var anyone = Service().Coverage(_fixture.Project, December, null, Today);
        Assert.Equal(0, anyone.WithGroupReview);

        // "Mine" (change add-report-mine): only the signed-in person's pull requests.
        _fixture.Azure.User = "Demo Author";
        var me = Service().Me(_fixture.Project);
        Assert.Equal("Demo Author", me);
        Assert.Equal(2, Service().Coverage(_fixture.Project, December, null, Today, me).Completed);
        Assert.Equal(0, Service().Coverage(_fixture.Project, December, null, Today, "Someone Else").Completed);
    }

    [Fact]
    public void Mine_keeps_the_own_pull_requests_and_scales_the_estimate()
    {
        static ReportPullRequest Pr(int id, string author) => new(
            new PullRequestInfo(id, "t", author, "refs/heads/f", "refs/heads/main", "s", "t", new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero), "file:///x"),
            true, new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero), []);
        var all = new[] { Pr(1, "Ada Example"), Pr(2, "Ben Example"), Pr(3, "ada example"), Pr(4, "Ben Example") };
        var plan = new QualityPlan(December, all, [all[0], all[1]], 10, 2.0m);

        var mine = ReportingService.Mine(plan, "Ada Example");

        Assert.Equal(new[] { 1, 3 }, mine.PullRequests.Select(p => p.PullRequest.Id));
        Assert.Equal(1, Assert.Single(mine.New).PullRequest.Id);
        Assert.Equal((5, 1.0m), (mine.Calls, mine.EstimatedUsd));
    }

    [Fact]
    public void Effectiveness_counts_decisions_threads_and_readiness_with_thresholds_from_yade_json()
    {
        var config = Path.Join(_fixture.Rules, "yade.json");
        var json = JsonNode.Parse(File.ReadAllText(config))!.AsObject();
        json["release"] = new JsonObject
        {
            ["minPullRequests"] = 10,
            ["rules"] = new JsonObject { ["DEMO-003"] = new JsonObject { ["minPullRequests"] = 1, ["minPrecision"] = 0.5 } },
        };
        File.WriteAllText(config, json.ToJsonString());
        using (var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project))
        {
            var pr = Assert.Single(workflow.PullRequests()).PullRequest;
            workflow.Run([pr], new ReviewSelection(), skipUnchanged: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
            foreach (var item in workflow.Queue([42]))
            {
                workflow.Decide(item, TriageDecision.Post, null);
            }
        }

        var report = Service().Effectiveness(_fixture.Project, null, threads: true, TestContext.Current.CancellationToken);

        var released = Assert.Single(report.Rules, r => r.RuleId == "DEMO-004");
        Assert.Equal((1, 1, 1, 1, 1d), (released.Reviews, released.Applicable, released.Findings, released.Posted, released.Precision!.Value));
        Assert.Equal("works", released.Mark);
        Assert.Equal(new ThreadCounts(1, 0, 0, 0), released.Threads);
        var observe = Assert.Single(report.Rules, r => r.RuleId == "DEMO-003");
        Assert.True(observe.Ready);
        Assert.Equal("ready for released", observe.Mark);
        Assert.Contains(observe.Readiness, c => c.Text.StartsWith("checked on at least 1 pull requests", StringComparison.Ordinal));
        Assert.Equal("ready for released · checked on 1 pull request · precision 100 %", observe.ReadinessText);
        Assert.Equal("", released.ReadinessText);

        // The manager reads the same numbers with its open workflow (change show-ready-for-released).
        using var open = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);
        var observed = ReportingService.Observed(open, _fixture.Project);
        Assert.Equal(observe.ReadinessText, observed["DEMO-003"].ReadinessText);
        Assert.DoesNotContain("DEMO-004", observed.Keys);
    }

    [Fact]
    public void An_observe_rule_that_is_not_ready_says_what_is_missing()
    {
        using var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);

        Assert.Equal("not ready for released yet · checked on 0 pull requests (10 needed) · no decision yet (80 % needed)",
            ReportingService.Observed(workflow, _fixture.Project)["DEMO-003"].ReadinessText);
    }

    [Fact]
    public void Pulse_of_to_do_compares_8_weeks_and_counts_today()
    {
        var now = new DateTimeOffset(2026, 12, 19, 15, 0, 0, TimeSpan.Zero);
        static ReviewResult R(int pr, Severity? severe, decimal usd, int calls) => new(ReviewFixture.Repo, pr, "t", "f", "s", "b", "file:///x", null, [], [], [],
            severe is { } s ? [new ReviewFinding(1, "DEMO-004", "t", "L2", s, RuleStatus.Released, "a.cs", 1, "m", null)] : [], usd,
            [.. Enumerable.Range(0, calls).Select(i => new RuleRun("DEMO-004", RuleOutcome.Checked, 0, "m", 1, 1, 0m)), new RuleRun("DEMO-001", RuleOutcome.NotApplicable, 0, null, 0, 0, null)]);
        var saved = new List<(ReviewResult, DateTimeOffset)>
        {
            (R(1, Severity.Critical, 0.10m, 2), now.AddHours(-2)),
            (R(2, null, 0.05m, 1), now.AddHours(-1)),
            (R(3, Severity.Minor, 0.20m, 3), now.AddDays(-3)),
            (R(4, Severity.Major, 0m, 0), now.AddDays(-60)),
            (R(5, null, 0m, 0), now.AddDays(-70)),
        };

        var pulse = ReportingService.Pulse(saved, new HashSet<string>(["DEMO-004"], StringComparer.Ordinal), now);

        Assert.Equal((3, "33 %"), (pulse.Reviewed, pulse.SevereText));
        Assert.Equal("▼ 17 pts against the 8 weeks before · 3 PRs", pulse.SevereNote);
        Assert.Equal(("0.15 USD", "3 model calls in reviews"), (pulse.TodayText, pulse.TodayNote));
        Assert.Equal("no reviewed PR in the last 8 weeks", ReportingService.Pulse([], new HashSet<string>(StringComparer.Ordinal), now).SevereNote);
    }

    [Fact]
    public void The_period_before_has_the_same_length()
    {
        Assert.Equal(new ReportPeriod(new DateOnly(2026, 10, 31), new DateOnly(2026, 11, 30)), ReportingService.Before(December));
        Assert.Equal(new ReportPeriod(new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 30)),
            ReportingService.Before(new ReportPeriod(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1))));
    }

    [Fact]
    public void Trend_per_rule_and_change_of_the_severe_share()
    {
        static QualityReport Report(ReportPeriod period, int reviewed, int severe, params QualityRuleRow[] rules) =>
            new("demo", period, reviewed, reviewed, 0, severe, 0, severe, 0m, 0, [], [], [], rules, []);
        static QualityRuleRow Row(string id, int with, int applicable) => new(id, "t", "L2", Severity.Major, with, applicable, null, 0m);
        var before = Report(ReportingService.Before(December), 10, 3, Row("DEMO-001", 3, 10), Row("DEMO-002", 1, 10), Row("DEMO-004", 0, 0));
        var now = Report(December, 10, 1, Row("DEMO-001", 1, 10), Row("DEMO-002", 2, 10), Row("DEMO-003", 1, 4), Row("DEMO-004", 0, 5));

        var trends = ReportingService.Trends(now, before);
        var comparison = new QualityComparison(before, trends, []);

        Assert.Equal(new[] { "▼ 30 → 10 %", "▲ 10 → 20 %", "new", "new" }, trends.Select(t => t.ToString()));
        Assert.Equal(-20, QualityComparison.Points(now, before));
        Assert.Equal("▼ 20 pts against 2026-10-31 – 2026-11-30", comparison.SevereText(now));
        Assert.Contains("| DEMO-001 | ▼ 30 → 10 % |", comparison.ToMarkdown(now), StringComparison.Ordinal);
        Assert.Equal("no reviewed PR in 2026-10-31 – 2026-11-30", (comparison with { Before = Report(before.Period, 0, 0) }).SevereText(now));
    }

    [Fact]
    public void Rule_changes_come_from_the_log_of_the_rule_repository()
    {
        const string log = "@2026-12-03\tNarrow applies_to of DEMO-001\nrules/code/no-silent-catch.md\nREADME.md\n\n@2026-12-01\tTwo rules\r\nrules/code/no-silent-catch.md\r\nrules/naming/naming-guideline.md\r\n";
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["rules/code/no-silent-catch.md"] = "DEMO-001",
            ["rules/naming/naming-guideline.md"] = "DEMO-004",
        };

        var changes = ReportingService.ParseRuleChanges(log, paths);

        Assert.Equal(new[] { "2026-12-03 DEMO-001", "2026-12-01 DEMO-001", "2026-12-01 DEMO-004" },
            changes.Select(c => c.Day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + " " + c.RuleId));
        Assert.Equal("Narrow applies_to of DEMO-001", changes[0].Subject);
        Assert.Empty(new ReportingService(_fixture.Environment()).RuleChanges(_fixture.Project with { Rules = Path.Join(_fixture.Root, "no-git") }, December));
    }

    [Theory]
    [InlineData("🟠 **[major | L2] DEMO-001 No silent catch**\n\nSwallowed.", "DEMO-001")]
    [InlineData("**[critical | L3] DEMO-003 Dispose**", "DEMO-003")]
    [InlineData("Please rename.", null)]
    public void Rule_of_a_comment(string comment, string? rule) => Assert.Equal(rule, ReportingService.RuleOfComment(comment));

    [Theory]
    [InlineData("src/Demo/Orders/OrderWorker.cs", "src/Demo/Orders/")]
    [InlineData("src/Demo/A/B/C/D.cs", "src/Demo/A/")]
    [InlineData("README.md", "/")]
    public void Folder_of_a_file(string file, string folder) => Assert.Equal(folder, ReportingService.Folder(file));
}
