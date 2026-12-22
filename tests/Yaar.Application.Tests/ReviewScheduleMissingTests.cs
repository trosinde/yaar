using Yaar.Core;
using Yaar.Core.Review;

namespace Yaar.Application.Tests;

/// <summary>Which rules a repeated review runs, and how its results join the saved ones (change rerun-missing-rules).</summary>
public sealed class ReviewScheduleMissingTests
{
    private static readonly string Commit = new('a', 40);

    private static readonly PullRequestInfo Pr = new(42, "Add order worker", "Demo Author", "refs/heads/feature", "refs/heads/main", Commit, new string('b', 40),
        DateTimeOffset.UnixEpoch, "https://devops.example.local/tfs/C/Demo/_git/app");

    private static Rule Rule(string id, string version = "v1", string model = "azure_ai/claude-sonnet-5-5", Severity severity = Severity.Major,
        RuleStatus status = RuleStatus.Released) =>
        new(id, "Title of " + id, "code", "rules/code/" + id + ".md", true, "L2", severity, status, model, [], [], [], [], new Dictionary<string, string>()) { Version = version };

    private static RuleRun Run(string id, RuleOutcome outcome = RuleOutcome.Checked, string? version = "v1", decimal? cost = 0.1m, int attempts = 0) =>
        new(id, outcome, outcome == RuleOutcome.Finding ? 1 : 0, "azure_ai/claude-sonnet-5-5", 1000, 100, cost) { RuleVersion = version, Attempts = attempts };

    private static ReviewFinding Finding(int number, string id, string file = "src/A.cs", int line = 1, Severity severity = Severity.Major) =>
        new(number, id, "Title of " + id, "L2", severity, RuleStatus.Released, file, line, "message " + id, null);

    private static ReviewResult Review(IReadOnlyList<RuleRun> runs, params ReviewFinding[] findings) =>
        new("https://devops.example.local/tfs/C/Demo/_git/app", 42, "t", "refs/heads/feature", Commit, new string('b', 40), "file:///x", null,
            [.. runs.Select(r => r.RuleId)], [], [.. runs.Where(r => r.Outcome == RuleOutcome.Error).Select(r => r.RuleId + ": failed")], findings,
            runs.Sum(r => r.CostUsd ?? 0m), runs, "Demo Author", "all categories · observe + released");

    private static string[] Missing(ReviewResult? saved, params Rule[] rules) => [.. ReviewSchedule.Missing(saved, Pr, rules).Rules.Select(r => r.Id)];

    [Fact]
    public void New_changed_and_failed_rules_are_missing_the_others_are_not()
    {
        var saved = Review([Run("DEMO-001"), Run("DEMO-002"), Run("DEMO-003", RuleOutcome.Error), Run("DEMO-004", RuleOutcome.NotApplicable)]);

        var missing = ReviewSchedule.Missing(saved, Pr, [Rule("DEMO-001"), Rule("DEMO-002", version: "v2"), Rule("DEMO-003"), Rule("DEMO-004"), Rule("DEMO-005")]);

        Assert.Equal(new[] { "DEMO-002", "DEMO-003", "DEMO-005" }, missing.Rules.Select(r => r.Id));
        Assert.Equal((2, 0, " · 3 rules run, 2 kept"), (missing.Kept, missing.GivenUp, missing.Note));
    }

    [Fact]
    public void A_new_commit_or_no_review_runs_everything()
    {
        var saved = Review([Run("DEMO-001")]);

        Assert.Equal(new[] { "DEMO-001" }, Missing(null, Rule("DEMO-001")));
        Assert.Equal(new[] { "DEMO-001" }, Missing(saved with { SourceCommit = new string('c', 40) }, Rule("DEMO-001")));
        Assert.Empty(Missing(saved, Rule("DEMO-001")));
    }

    [Fact]
    public void Another_model_counts_the_same_model_of_another_provider_and_another_severity_do_not()
    {
        var saved = Review([Run("DEMO-001")]);

        Assert.Equal(new[] { "DEMO-001" }, Missing(saved, Rule("DEMO-001", model: "azure_ai/claude-haiku-5-5")));
        Assert.Empty(Missing(saved, Rule("DEMO-001", model: "copilot/claude-sonnet-5.5")));
        Assert.Empty(Missing(saved, Rule("DEMO-001", severity: Severity.Critical, status: RuleStatus.Observe)));
    }

    [Fact]
    public void Reviews_saved_before_stay_valid_except_failed_and_absent_rules()
    {
        var saved = Review([Run("DEMO-001", version: null), Run("DEMO-002", RuleOutcome.Error, version: null)]);
        Assert.Equal(new[] { "DEMO-002", "DEMO-003" }, Missing(saved, Rule("DEMO-001"), Rule("DEMO-002"), Rule("DEMO-003")));

        // Before the runs were recorded, the errors say which rules failed.
        Assert.Equal(new[] { "DEMO-002", "DEMO-003" }, Missing(saved with { Runs = null }, Rule("DEMO-001"), Rule("DEMO-002"), Rule("DEMO-003")));
    }

    [Fact]
    public void Automatic_runs_give_up_after_three_paid_failures_a_person_and_a_changed_rule_do_not()
    {
        var saved = Review([Run("DEMO-001", RuleOutcome.Error, attempts: 3), Run("DEMO-002", RuleOutcome.Error, attempts: 2)]);
        Rule[] rules = [Rule("DEMO-001"), Rule("DEMO-002")];

        var automatic = ReviewSchedule.Missing(saved, Pr, rules, automatic: true);

        Assert.Equal("DEMO-002", Assert.Single(automatic.Rules).Id);
        Assert.Equal((0, 1, " · 1 rule failed 3 times, left out"), (automatic.Kept, automatic.GivenUp, automatic.GivenUpNote));
        Assert.Equal(2, ReviewSchedule.Missing(saved, Pr, rules).Rules.Count);
        Assert.Equal(2, ReviewSchedule.Missing(saved, Pr, [Rule("DEMO-001", version: "v2"), Rule("DEMO-002")], automatic: true).Rules.Count);
    }

    [Fact]
    public void Failures_count_up_only_when_they_cost_something_and_the_rule_is_the_same()
    {
        Rule[] rules = [Rule("DEMO-001")];
        var failed = Review([Run("DEMO-001", RuleOutcome.Error)]);
        var first = ReviewMerge.Merge(null, failed, rules);
        var second = ReviewMerge.Merge(first, failed, rules);
        var unreachable = ReviewMerge.Merge(second, Review([Run("DEMO-001", RuleOutcome.Error, cost: null) with { InputTokens = 0, OutputTokens = 0 }]), rules);
        var changed = ReviewMerge.Merge(second, Review([Run("DEMO-001", RuleOutcome.Error, version: "v2")]), rules);

        Assert.Equal(new[] { 1, 2, 2, 1 }, new[] { first, second, unreachable, changed }.Select(r => Assert.Single(r.Runs!).Attempts));
    }

    [Fact]
    public void Merge_keeps_the_other_rules_with_their_findings_and_sums_the_cost()
    {
        var saved = Review([Run("DEMO-001", RuleOutcome.Finding), Run("DEMO-002", RuleOutcome.Error), Run("DEMO-003", RuleOutcome.Finding)],
            Finding(1, "DEMO-001"), Finding(2, "DEMO-003"));
        var run = Review([Run("DEMO-002", RuleOutcome.Finding, cost: 0.2m)], Finding(1, "DEMO-002", severity: Severity.Critical)) with { Selection = "category code · released" };

        var merged = ReviewMerge.Merge(saved, run, [Rule("DEMO-001", severity: Severity.Minor), Rule("DEMO-002"), Rule("DEMO-003")]);

        Assert.Equal(new[] { (1, "DEMO-002"), (2, "DEMO-003"), (3, "DEMO-001") }, [.. merged.Findings.OrderBy(f => f.Number).Select(f => (f.Number, f.RuleId))]);
        Assert.Equal(Severity.Minor, merged.Findings.Single(f => f.RuleId == "DEMO-001").Severity);
        Assert.Equal(new[] { "DEMO-001", "DEMO-002", "DEMO-003" }, merged.Rules);
        Assert.Empty(merged.Errors);
        Assert.Equal(0.4m, merged.CostUsd);
        Assert.Equal("all categories · observe + released + category code · released", merged.Selection);
    }

    [Fact]
    public void Rules_that_are_gone_or_back_in_draft_leave_the_review()
    {
        var saved = Review([Run("DEMO-001", RuleOutcome.Finding), Run("DEMO-002", RuleOutcome.Finding)], Finding(1, "DEMO-001"), Finding(2, "DEMO-002"));

        var merged = ReviewMerge.Merge(saved, Review([Run("DEMO-003")]), [Rule("DEMO-001", status: RuleStatus.Draft), Rule("DEMO-003")]);

        Assert.Empty(merged.Findings);
        Assert.Equal(new[] { "DEMO-003" }, merged.Runs!.Select(r => r.RuleId));
    }

    [Fact]
    public void A_failed_rerun_never_costs_a_valid_result_but_the_result_of_an_older_rule_goes()
    {
        var saved = Review([Run("DEMO-001", RuleOutcome.Finding)], Finding(1, "DEMO-001"));

        var same = ReviewMerge.Merge(saved, Review([Run("DEMO-001", RuleOutcome.Error)]), [Rule("DEMO-001")]);
        var changed = ReviewMerge.Merge(saved, Review([Run("DEMO-001", RuleOutcome.Error, version: "v2")]), [Rule("DEMO-001", version: "v2")]);

        Assert.Equal((1, 0, RuleOutcome.Finding), (same.Findings.Count, same.Errors.Count, Assert.Single(same.Runs!).Outcome));
        Assert.Equal((0, 1, RuleOutcome.Error), (changed.Findings.Count, changed.Errors.Count, Assert.Single(changed.Runs!).Outcome));
    }

    [Fact]
    public void An_imported_review_with_own_results_is_shared_again()
    {
        var mark = new ReviewImport(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
        var saved = Review([Run("DEMO-001") with { At = DateTimeOffset.UtcNow }]) with { Imported = mark };

        var merged = ReviewMerge.Merge(saved, Review([Run("DEMO-002") with { At = DateTimeOffset.UtcNow }]), [Rule("DEMO-001"), Rule("DEMO-002")]);

        Assert.Null(merged.Imported);
        Assert.Null(merged.Runs![0].At);
        Assert.NotNull(merged.Runs[1].At);
    }

    [Fact]
    public void Kept_results_of_another_day_are_no_cost_of_today()
    {
        var now = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        var review = Review([Run("DEMO-001", cost: 5m) with { At = now.AddDays(-1) }, Run("DEMO-002", cost: 0.2m) with { At = now }]);

        var today = ReportingService.Pulse([(review, now)], new HashSet<string>(), now);
        var before = ReportingService.Pulse([(Review([Run("DEMO-001", cost: 5m)]), now)], new HashSet<string>(), now);

        Assert.Equal((0.2m, 1), (today.TodayUsd, today.TodayCalls));
        Assert.Equal((5m, 1), (before.TodayUsd, before.TodayCalls));
    }
}
