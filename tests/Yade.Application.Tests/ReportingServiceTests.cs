using System.Text.Json.Nodes;
using Yade.Core;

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
