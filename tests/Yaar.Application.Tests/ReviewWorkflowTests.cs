using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Review;

namespace Yaar.Application.Tests;

/// <summary>The review of the manager on the application layer (change add-manager-review).</summary>
public sealed class ReviewWorkflowTests : IDisposable
{
    private readonly ReviewFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private ReviewWorkflow Workflow() => new(_fixture.Environment(), _fixture.Project);

    [Fact]
    public void Run_queue_post_and_rows()
    {
        using var workflow = Workflow();
        var pr = Assert.Single(workflow.PullRequests());
        Assert.False(pr.Reviewed);
        Assert.Equal(1, workflow.Estimate(ReviewFixture.DemoRule, 1).Rules);

        var lines = workflow.Run([pr.PullRequest], ReviewFixture.DemoRule, onlyMissing: true, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        Assert.Equal("1 findings", Assert.Single(lines).Result.Split(" · ")[0]);
        var again = workflow.Run([pr.PullRequest], ReviewFixture.DemoRule, onlyMissing: true, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        Assert.True(Assert.Single(again).Skipped);

        var item = Assert.Single(workflow.Queue([42]));
        Assert.Equal("DEMO-001", item.Finding.RuleId);
        Assert.Contains(workflow.Excerpt(item).Lines, l => l.Marked && l.Text.Contains("catch", StringComparison.Ordinal));
        Assert.Contains("DEMO-001", ReviewWorkflow.Comment(item), StringComparison.Ordinal);

        Assert.Equal("Posted on pull request 42.", workflow.Decide(item, TriageDecision.Post, "Correct and important"));
        Assert.Contains(_fixture.Azure.Requests, r => r.Method == HttpMethod.Post && r.Path.EndsWith("/threads", StringComparison.Ordinal));
        Assert.Empty(workflow.Queue([42]));
        var row = Assert.Single(workflow.PullRequests());
        Assert.Equal((1, 0, false), (row.Findings, row.Undecided, row.Changed));

        var stored = File.ReadAllText(TriageStore.PathOf(workflow.Reviews, ReviewFixture.Repo, 42));
        Assert.Contains("\"Post\"", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("swallowed", stored, StringComparison.Ordinal);
    }

    /// <summary>Change rerun-missing-rules: a failed rule runs again, the other results and the decisions on them stay.</summary>
    [Fact]
    public void Rerun_takes_only_the_failed_rule_and_keeps_findings_and_decisions()
    {
        using var workflow = Workflow();
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;
        _fixture.Azure.ModelAnswer = system => system.Contains("# Rule DEMO-003", StringComparison.Ordinal) ? "no object" : null;
        var first = Assert.Single(workflow.Run([pr], new ReviewSelection(), onlyMissing: true, "0.0.0-test", cancel: TestContext.Current.CancellationToken));
        Assert.True(first.Failed);
        var item = Assert.Single(workflow.Queue([42]));
        workflow.Decide(item, TriageDecision.Skip, "known");
        Assert.Equal((2, 1, 1), Counts(workflow.EstimateMissing(new ReviewSelection(), [pr])));

        _fixture.Azure.ModelAnswer = null;
        _fixture.Azure.Asked.Clear();
        var second = Assert.Single(workflow.Run([pr], new ReviewSelection(), onlyMissing: true, "0.0.0-test", cancel: TestContext.Current.CancellationToken));

        Assert.All(_fixture.Azure.Asked, id => Assert.Equal("DEMO-003", id));
        Assert.NotEmpty(_fixture.Azure.Asked);
        Assert.Contains(" · 1 rule run, 1 kept", second.Result, StringComparison.Ordinal);
        Assert.Equal(new[] { "DEMO-003" }, second.Rules);
        Assert.Equal("DEMO-003", Assert.Single(workflow.Queue([42])).Finding.RuleId);
        var saved = workflow.SavedReview(42)!;
        Assert.Equal((2, 2, 0), (saved.Findings.Count, saved.Runs!.Count, saved.Errors.Count));
        Assert.Equal((2, 0, 0), Counts(workflow.EstimateMissing(new ReviewSelection(), [pr])));
        Assert.True(Assert.Single(workflow.Run([pr], new ReviewSelection(), onlyMissing: true, "0.0.0-test", cancel: TestContext.Current.CancellationToken)).Skipped);

        // Records hold only what ran: two rules, then one.
        var records = Directory.EnumerateFiles(Path.Join(_fixture.Root, "stats", "outbox"), "*.json", SearchOption.AllDirectories)
            .Select(f => Yaar.Core.Stats.UsageRecord.Parse(File.ReadAllText(f), f).Rules.Count).Order();
        Assert.Equal(new[] { 1, 2 }, records);

        static (int, int, int) Counts(ReviewEstimate e) => (e.Rules, e.PullRequests, e.Calls);
    }

    [Fact]
    public void Changed_rule_runs_again_a_changed_severity_does_not()
    {
        using var workflow = Workflow();
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;
        workflow.Run([pr], new ReviewSelection(), onlyMissing: true, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        _fixture.Azure.Asked.Clear();
        var file = Path.Join(_fixture.Rules, "rules", "naming", "naming-guideline.md");
        var text = File.ReadAllText(file);

        File.WriteAllText(file, System.Text.RegularExpressions.Regex.Replace(text, "(?m)^severity: .*$", "severity: critical"));
        Assert.True(Assert.Single(workflow.Run([pr], new ReviewSelection(), onlyMissing: true, "0.0.0-test", cancel: TestContext.Current.CancellationToken)).Skipped);
        Assert.Empty(_fixture.Azure.Asked);

        File.WriteAllText(file, text.Replace("## Instructions", "## Instructions\n\nLook at public names only.", StringComparison.Ordinal));
        var line = Assert.Single(workflow.Run([pr], new ReviewSelection(), onlyMissing: true, "0.0.0-test", cancel: TestContext.Current.CancellationToken));

        Assert.Equal(new[] { "DEMO-004" }, line.Rules);
        Assert.All(_fixture.Azure.Asked, id => Assert.Equal("DEMO-004", id));
    }

    [Fact]
    public void Run_end_collects_into_yaar_stats()
    {
        var bare = _fixture.RulesWithRemote();
        using var workflow = Workflow();
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;
        Assert.Equal(new UsagePush(0, null), workflow.CollectUsage());

        workflow.Run([pr], new ReviewSelection(), onlyMissing: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        var usage = workflow.CollectUsage();

        Assert.Equal(new UsagePush(1, null), usage);
        Assert.Contains("1 records pushed", usage.Text, StringComparison.Ordinal);
        var git = new Yaar.Core.Cache.GitRunner();
        Assert.StartsWith("records/", git.Check(bare, "ls-tree", "-r", "--name-only", "yaar-stats"), StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFiles(Path.Join(_fixture.Root, "stats", "outbox"), "*.json"));
        Assert.Equal(new UsagePush(0, null), workflow.CollectUsage());
    }

    [Fact]
    public void Collect_failure_keeps_run_done()
    {
        _fixture.RulesWithRemote();
        var git = new Yaar.Core.Cache.GitRunner();
        git.Check(_fixture.Rules, "remote", "set-url", "origin", new Uri(Path.Join(_fixture.Root, "missing.git")).AbsoluteUri);
        using var workflow = Workflow();
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;

        var line = Assert.Single(workflow.Run([pr], new ReviewSelection(), onlyMissing: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken));
        var usage = workflow.CollectUsage();

        Assert.False(line.Failed);
        Assert.Equal(0, usage.Pushed);
        Assert.NotNull(usage.Problem);
        Assert.StartsWith("usage statistics stay local", usage.Text, StringComparison.Ordinal);
        Assert.Single(Directory.EnumerateFiles(Path.Join(_fixture.Root, "stats", "outbox"), "*.json"));
    }

    [Fact]
    public void Run_reports_steps_per_pull_request()
    {
        using var workflow = Workflow();
        workflow.Parallel = 1;
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;
        var steps = new Steps(null);

        workflow.Run([pr], ReviewFixture.DemoRule, onlyMissing: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken, steps: steps);

        Assert.Equal(new[] { "#42 · reading the pull request …", "#42 · fetching the repository …", "#42 · 1 of 1 rules" }, steps.All.Select(s => s.Text));
        Assert.Equal(new[] { 0d, 0d, 1d }, steps.All.Select(s => s.Fraction));
    }

    [Theory]
    [InlineData(0, 2, null, null, 0.0)]
    [InlineData(1, 2, 3, 6, 0.75)]
    [InlineData(1, 2, 0, 0, 0.5)]
    public void Step_fraction_counts_pull_requests_and_rules(int index, int count, int? done, int? total, double fraction)
    {
        var progress = done is null ? null : new ReviewProgress(ReviewPhase.Rules, done.Value, total!.Value, null);

        Assert.Equal(fraction, new ReviewStep(12, index, count, progress).Fraction, 3);
    }

    [Fact]
    public void Stop_during_a_pull_request_saves_nothing()
    {
        using var workflow = Workflow();
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;
        using var cancel = new CancellationTokenSource();
        var steps = new Steps(step =>
        {
            if (step.Progress?.Phase == ReviewPhase.Fetching)
            {
                cancel.Cancel();
            }
        });

        Assert.ThrowsAny<OperationCanceledException>(() =>
            workflow.Run([pr], ReviewFixture.DemoRule, onlyMissing: false, "0.0.0-test", cancel: cancel.Token, steps: steps));

        Assert.Null(workflow.SavedReview(42));
    }

    private sealed class Steps(Action<ReviewStep>? seen) : IProgress<ReviewStep>
    {
        public List<ReviewStep> All { get; } = [];

        public void Report(ReviewStep value)
        {
            All.Add(value);
            seen?.Invoke(value);
        }
    }

    [Fact]
    public void Wrong_finding_becomes_a_good_case_and_missed_problem_a_bad_case()
    {
        using var workflow = Workflow();
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;
        workflow.Run([pr], ReviewFixture.DemoRule, onlyMissing: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        var item = Assert.Single(workflow.Queue([42]));

        Assert.StartsWith("DEMO-001: test case 'good: false positive in pull request 42", workflow.Decide(item, TriageDecision.Wrong, "Logged by the caller."), StringComparison.Ordinal);
        Assert.StartsWith("bad: missed in pull request 42 src/Demo/OrderWorker.cs:5", workflow.Missed(42, "DEMO-001", "src/Demo/OrderWorker.cs", 5), StringComparison.Ordinal);

        var cases = ExpectedFindings.Load(_fixture.Rules).For("DEMO-001");
        var wrong = cases.Single(c => c.Name.StartsWith("good: false positive in pull request 42", StringComparison.Ordinal));
        Assert.Equal("Logged by the caller.", wrong.Reason);
        Assert.Equal(item.Finding.Message, wrong.Reported);
        Assert.Contains(cases, c => c.Name.StartsWith("bad: missed in pull request 42", StringComparison.Ordinal));
        Assert.DoesNotContain(_fixture.Azure.Requests, r => r.Method == HttpMethod.Post);
    }

    [Fact]
    public void Missed_problem_keeps_its_comment_with_its_lines_and_without_a_name()
    {
        using var workflow = Workflow();
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;
        workflow.Run([pr], ReviewFixture.DemoRule, onlyMissing: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);

        workflow.Missed(42, "DEMO-001", "src/Demo/OrderWorker.cs", 11, "The exception is swallowed:\n- no log\n- no rethrow");

        var file = Assert.Single(ExpectedFindings.FeedbackFiles(_fixture.Rules, "DEMO-001"));
        var text = File.ReadAllText(Path.Join(_fixture.Rules, file));
        // No field names a person: only the fields of a pull request case and the comment.
        var fields = text.Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l[2..].Split(':')[0]).ToList();
        Assert.All(fields, f => Assert.Contains(f, new[] { "expect", "repo", "ref", "base", "head", "file", "line", "reason" }));
        var missed = ExpectedFindings.Load(_fixture.Rules).For("DEMO-001").Single(c => c.Name.StartsWith("bad: missed", StringComparison.Ordinal));
        Assert.Equal("The exception is swallowed:\n- no log\n- no rethrow", missed.Reason);
        Assert.Equal(Expectation.Finding, missed.Expect);
    }

    [Fact]
    public void Changed_pull_request_refuses_posting_and_its_findings_are_undecided_on_a_new_commit()
    {
        using var workflow = Workflow();
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;
        workflow.Run([pr], ReviewFixture.DemoRule, onlyMissing: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        var item = Assert.Single(workflow.Queue([42]));
        workflow.Decide(item, TriageDecision.Skip, null);
        Assert.Empty(workflow.Queue([42]));

        _fixture.Azure.SourceCommit = new string('a', 40);
        Assert.True(Assert.Single(workflow.PullRequests()).Changed);
        var error = Assert.Throws<InvalidOperationException>(() => workflow.Decide(item, TriageDecision.Post, null));
        Assert.StartsWith("pull request changed since the review", error.Message, StringComparison.Ordinal);

        var entry = new TriageEntry(item.Review.SourceCommit, item.Finding.RuleId, item.Finding.File, item.Finding.Line, TriageDecision.Skip, null, DateTimeOffset.UtcNow);
        Assert.True(entry.Matches(item.Review.SourceCommit, item.Finding));
        Assert.False(entry.Matches(new string('a', 40), item.Finding));
    }

    [Fact]
    public void Queue_is_most_severe_first()
    {
        ReviewFinding Finding(int number, Severity severity, string level) =>
            new(number, "DEMO-00" + number, "t", level, severity, RuleStatus.Released, "a.cs", number, "m", null);
        var review = new ReviewResult(ReviewFixture.Repo, 7, "t", "refs/heads/f", new string('b', 40), new string('c', 40), "u", null,
            [], [], [], [Finding(1, Severity.Minor, "L1"), Finding(2, Severity.Critical, "L2"), Finding(3, Severity.Major, "L3"), Finding(4, Severity.Critical, "L3")], null);
        Directory.CreateDirectory(_fixture.Variables["YAAR_REVIEWS"]!);
        ReviewStore.Save(_fixture.Variables["YAAR_REVIEWS"]!, review);
        using var workflow = Workflow();

        Assert.Equal(new[] { 4, 2, 3, 1 }, workflow.Queue([7]).Select(i => i.Finding.Number));
    }
    [Fact]
    public void Rules_in_this_review_lists_findings_first()
    {
        var review = new ReviewResult(ReviewFixture.Repo, 42, "t", "refs/heads/f", "s", "b", "file:///x", null, ["DEMO-001", "DEMO-003", "DEMO-004", "DEMO-005"], [], [], [], 0m,
        [
            new RuleRun("DEMO-004", RuleOutcome.NotApplicable, 0, null, 0, 0, null),
            new RuleRun("DEMO-003", RuleOutcome.Checked, 0, "m", 1, 1, 0m),
            new RuleRun("DEMO-001", RuleOutcome.Finding, 2, "m", 1, 1, 0m),
            new RuleRun("DEMO-005", RuleOutcome.Error, 0, "m", 0, 0, null),
        ]);

        Assert.Equal("Rules in this review: 1 with findings · 1 failed · 1 nothing found · 1 no matching file",
            ReviewWorkflow.RulesInReview(review));
        var groups = ReviewWorkflow.RuleGroups(review);
        Assert.Equal(["With findings", "Failed", "Nothing found", "No matching file"], groups.Select(g => g.Name));
        Assert.Equal(new RuleInReview("DEMO-001", "2 findings"), Assert.Single(groups[0].Rules));
        Assert.Equal(new RuleInReview("DEMO-005", ""), Assert.Single(groups[1].Rules));
        var limited = ReviewWorkflow.RuleGroups(review with { Runs = [.. review.Runs!.Select(r => r with { LimitReached = r.Outcome != RuleOutcome.NotApplicable })] });
        Assert.Equal("2 findings · reading limit reached", Assert.Single(limited[0].Rules).Detail);
        Assert.Equal("reading limit reached", Assert.Single(limited[2].Rules).Detail);
        Assert.Null(ReviewWorkflow.RulesInReview(review with { Runs = null }));
        Assert.Empty(ReviewWorkflow.RuleGroups(review with { Runs = [] }));
    }

    [Fact]
    public void Rules_in_this_review_without_failed_rules_leaves_the_group_out()
    {
        var review = new ReviewResult(ReviewFixture.Repo, 42, "t", "refs/heads/f", "s", "b", "file:///x", null, ["DEMO-001", "DEMO-003", "DEMO-004"], [], [], [], 0m,
        [
            new RuleRun("DEMO-001", RuleOutcome.Finding, 2, "m", 1, 1, 0m),
            new RuleRun("DEMO-003", RuleOutcome.Checked, 0, "m", 1, 1, 0m),
            new RuleRun("DEMO-004", RuleOutcome.NotApplicable, 0, null, 0, 0, null),
        ]);

        Assert.Equal("Rules in this review: 1 with findings · 1 nothing found · 1 no matching file", ReviewWorkflow.RulesInReview(review));
        Assert.DoesNotContain(ReviewWorkflow.RuleGroups(review), g => g.Name == "Failed");
    }
}
