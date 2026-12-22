using System.Text;
using Yaar.Core;

namespace Yaar.Application.Tests;

public sealed class ProjectWorkspaceTests : IDisposable
{
    private readonly ReviewFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private ProjectWorkspace Workspace(HttpMessageHandler handler, string rules) => new(
        new WorkspaceSettings("demo", Path.Join(_fixture.Root, "web", "demo"), [ReviewFixture.Repo], rules, "main",
            new Uri("https://llm.example.local"), "project-token", "project-key"),
        handler);

    [Fact]
    public void Reviews_an_open_pull_request_with_the_project_secrets_and_saves_it()
    {
        var bare = _fixture.RulesWithRemote();
        using var routing = new ReviewFixture.Routing(_fixture.Azure);
        var workspace = Workspace(routing, new Uri(bare).AbsoluteUri);

        var (pullRequests, problems) = workspace.OpenPullRequests();
        Assert.Empty(problems);
        var open = Assert.Single(pullRequests);
        Assert.Equal(42, open.PullRequest.Id);
        Assert.True(workspace.NeedsReview(open));

        var review = workspace.Review(ReviewFixture.Repo, 42, "test", cancel: TestContext.Current.CancellationToken);

        Assert.Contains(review.Result.Findings, f => f.Message == "Exception is swallowed.");
        Assert.True(File.Exists(Path.Join(workspace.RulesFolder, "yaar.json")));
        Assert.False(workspace.NeedsReview(open));
        var saved = Assert.Single(workspace.SavedReviews());
        Assert.Equal(42, saved.PullRequest);
        Assert.Equal("Add order worker", saved.Title);
        Assert.NotNull(workspace.Load(ReviewFixture.Repo, 42));
        Assert.Null(workspace.Load(ReviewFixture.Repo, 99));
    }

    [Fact]
    public void Estimates_and_today_come_from_the_projects_own_reviews()
    {
        var bare = _fixture.RulesWithRemote();
        using var routing = new ReviewFixture.Routing(_fixture.Azure);
        var workspace = Workspace(routing, new Uri(bare).AbsoluteUri);
        workspace.Review(ReviewFixture.Repo, 42, "test", cancel: TestContext.Current.CancellationToken);

        // Change add-web-cost-estimate: rules × pull requests, the gym by cases × models × runs, today's reviews.
        var review = workspace.EstimateReview(2);
        Assert.True(review.Calls > 0);
        Assert.Equal(0, review.Calls % 2);
        var rule = workspace.Rules().Rows[0].Id;
        Assert.True(workspace.EstimateMeasure([rule]).Calls >= 0);
        Assert.Throws<ArgumentException>(() => workspace.EstimateMeasure(["NO-SUCH-RULE"]));
        var today = workspace.Today(DateTimeOffset.Now);
        Assert.True(today.TodayCalls > 0);
    }

    [Fact]
    public void Reports_of_a_code_repository_come_from_its_saved_reviews()
    {
        var bare = _fixture.RulesWithRemote();
        using var routing = new ReviewFixture.Routing(_fixture.Azure);
        var workspace = Workspace(routing, new Uri(bare).AbsoluteUri);
        workspace.Review(ReviewFixture.Repo, 42, "test", cancel: TestContext.Current.CancellationToken);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var period = new ReportPeriod(today.AddDays(-90), today);

        // Change add-web-reporting: the same services as the manager and the command line, one code repository at a time.
        var plan = workspace.PlanQuality(0, period, includeOpen: true, QualityScope.ReleasedAndObserve);
        var report = workspace.Quality(0, plan, today);
        Assert.Equal("demo", report.Project);
        Assert.NotNull(workspace.CompareQuality(0, report, includeOpen: true, today));
        Assert.Throws<ArgumentOutOfRangeException>(() => workspace.Quality(1, plan, today));
    }

    [Fact]
    public void Training_steps_of_the_manager_work_in_the_workspace()
    {
        var bare = _fixture.RulesWithRemote();
        using var routing = new ReviewFixture.Routing(_fixture.Azure);
        var workspace = Workspace(routing, new Uri(bare).AbsoluteUri);
        var review = workspace.Review(ReviewFixture.Repo, 42, "test", cancel: TestContext.Current.CancellationToken);

        // Change add-web-train-parity: untested rules, examples and wiki into the local folder, a missed case, readiness.
        Assert.NotNull(workspace.Untested());
        Assert.NotEmpty(workspace.WriteExamples());
        Assert.NotNull(workspace.WriteWiki());
        var rule = review.Result.Rules[0];
        var added = workspace.Missed(ReviewFixture.Repo, 42, rule, "src/Orders/Worker.cs", 12);
        Assert.Equal(rule, added.RuleId);
        Assert.StartsWith("bad: missed in pull request 42", added.Name, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => workspace.Missed(ReviewFixture.Repo, 42, rule, "../secret.txt", null));
        Assert.Throws<ArgumentException>(() => workspace.Missed(ReviewFixture.Repo, 42, rule, "src/A.cs", 0));
    }

    /// <summary>Change rerun-missing-rules: the schedule sees a rule that was pushed after the review.</summary>
    [Fact]
    public void A_changed_rule_needs_a_scheduled_review_of_this_rule_only()
    {
        var bare = _fixture.RulesWithRemote();
        using var routing = new ReviewFixture.Routing(_fixture.Azure);
        var workspace = Workspace(routing, new Uri(bare).AbsoluteUri);
        workspace.Review(ReviewFixture.Repo, 42, "test", cancel: TestContext.Current.CancellationToken);
        var open = Assert.Single(workspace.OpenPullRequests().PullRequests);
        Assert.False(workspace.NeedsScheduledReview(open));
        Assert.Equal("No model call needed", workspace.EstimateReview([open]).Text);

        var file = Path.Join(_fixture.Rules, "rules", "naming", "naming-guideline.md");
        File.WriteAllText(file, File.ReadAllText(file).Replace("## Instructions", "## Instructions\n\nLook at public names only.", StringComparison.Ordinal));
        var git = new Yaar.Core.Cache.GitRunner();
        git.Check(_fixture.Rules, "commit", "--quiet", "-am", "sharper");
        git.Check(_fixture.Rules, "push", "--quiet", "origin", "HEAD:refs/heads/main");
        workspace.RefreshRules();

        Assert.False(workspace.NeedsReview(open));
        Assert.True(workspace.NeedsScheduledReview(open));
        Assert.Equal(1, workspace.EstimateReview([open]).Calls);
        var review = workspace.Review(ReviewFixture.Repo, 42, "test", automatic: true, cancel: TestContext.Current.CancellationToken);
        Assert.Equal((" · 1 rule run, 1 kept", 1), (review.Note, review.Result.Runs!.Count));
        Assert.Equal(2, workspace.Load(ReviewFixture.Repo, 42)!.Runs!.Count);

        var nothing = workspace.Review(ReviewFixture.Repo, 42, "test", cancel: TestContext.Current.CancellationToken);
        Assert.Null(nothing.Saved);
        Assert.Equal(" · unchanged, result kept", nothing.Note);
    }

    [Fact]
    public void A_new_commit_needs_a_new_review()
    {
        var bare = _fixture.RulesWithRemote();
        using var routing = new ReviewFixture.Routing(_fixture.Azure);
        var workspace = Workspace(routing, new Uri(bare).AbsoluteUri);
        workspace.Review(ReviewFixture.Repo, 42, "test", cancel: TestContext.Current.CancellationToken);

        _fixture.Azure.SourceCommit = new string('a', 40);
        var open = Assert.Single(workspace.OpenPullRequests().PullRequests);

        Assert.True(workspace.NeedsReview(open));
    }

    [Fact]
    public void A_repository_that_fails_is_reported_and_holds_no_secret()
    {
        var workspace = new ProjectWorkspace(new WorkspaceSettings("demo", Path.Join(_fixture.Root, "web", "x"), ["not an address project-token"], "", "main", null, "project-token", ""));

        var (pullRequests, problems) = workspace.OpenPullRequests();

        Assert.Empty(pullRequests);
        var problem = Assert.Single(problems);
        Assert.DoesNotContain("project-token", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Measures_releases_and_pushes_a_rule()
    {
        var bare = _fixture.RulesWithRemote();
        using var routing = new ReviewFixture.Routing(_fixture.Azure);
        var workspace = Workspace(routing, new Uri(bare).AbsoluteUri);
        Assert.Contains(workspace.Rules().Rows, r => r.Id == "DEMO-001");

        var measured = workspace.Measure("DEMO-001", cancel: TestContext.Current.CancellationToken);

        Assert.NotEmpty(measured.Models);
        Assert.NotNull(workspace.GymResults("DEMO-001").Table);
        var outcome = workspace.Release("DEMO-001", RuleStatus.Observe);
        Assert.True(outcome.Committed, outcome.Message);
        Assert.True(workspace.RulesState()!.Ahead > 0);
        workspace.Push("test");
        Assert.Equal(0, workspace.RulesState()!.Ahead);
        Assert.Empty(workspace.RulesChanges());
    }

    [Fact]
    public void Git_gets_the_token_as_access_header()
    {
        var access = ProjectWorkspace.GitAccess("pat");

        Assert.Equal("http.extraHeader", access["GIT_CONFIG_KEY_0"]);
        Assert.Equal("Authorization: Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(":pat")), access["GIT_CONFIG_VALUE_0"]);
        Assert.Empty(ProjectWorkspace.GitAccess(""));
    }
}
