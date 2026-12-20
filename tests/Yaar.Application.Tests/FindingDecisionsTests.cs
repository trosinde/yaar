using Yaar.Core;
using Yaar.Core.Review;

namespace Yaar.Application.Tests;

/// <summary>The one workflow for decisions on findings (change unify-finding-decisions), with a store in memory as a stand-in
/// for file and database.</summary>
public sealed class FindingDecisionsTests : IDisposable
{
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";

    private readonly ReviewFixture _fixture = new();
    private readonly ReviewService _service;
    private readonly MemoryStore _store = new();

    public FindingDecisionsTests()
    {
        _service = new ReviewService(_fixture.Environment(), ReviewFixture.Repo);
        _fixture.Azure.SourceCommit = Commit;
    }

    public void Dispose()
    {
        _service.Dispose();
        _fixture.Dispose();
    }

    private sealed class MemoryStore : ITriageStore
    {
        private readonly Lock _gate = new();

        public List<(TriageEntry Entry, TriageEntry? Replaced)> Recorded { get; } = [];

        public IReadOnlyList<TriageEntry> Load(int pullRequest)
        {
            lock (_gate)
            {
                return [.. Recorded.Select(r => r.Entry)];
            }
        }

        public void Record(int pullRequest, TriageEntry entry, TriageEntry? replaced)
        {
            lock (_gate)
            {
                Recorded.RemoveAll(r => r.Entry.Id == replaced?.Id);
                Recorded.Add((entry, replaced));
            }
        }
    }

    private FindingDecisions As(string person) => new(_service, _store, _fixture.Rules, () => new SignedInUser(person, null));

    private static ReviewFinding Finding(int number, int? line, string rule = "DEMO-001", string? file = "src/A.cs", Severity severity = Severity.Major) =>
        new(number, rule, "t", "L1", severity, RuleStatus.Released, file, line, "m" + number, null);

    private static ReviewResult Review(params ReviewFinding[] findings) =>
        new(ReviewFixture.Repo, 42, "Add order worker", "refs/heads/feature", Commit, new string('c', 40), "https://devops.example.local/app", null, [], [], [], findings, null);

    private int Posts => _fixture.Azure.Requests.Count(r => r.Method == HttpMethod.Post && r.Path.EndsWith("/threads", StringComparison.Ordinal));

    [Fact]
    public void A_review_that_runs_again_gives_new_numbers_and_the_decision_stays_at_its_finding()
    {
        var first = Review(Finding(1, 20));
        As("Ada").Decide(Assert.Single(As("Ada").Items(first)), TriageDecision.Skip, null);

        // The same commit again: a critical finding is new and takes number 1.
        var again = As("Ada").Items(Review(Finding(1, 90, "DEMO-003", severity: Severity.Critical), Finding(2, 20)));

        Assert.Null(again[0].State);
        Assert.Equal("skipped", again[1].State!.Word);
    }

    [Fact]
    public void A_key_names_the_finding_whatever_its_number()
    {
        var first = Review(Finding(1, 20));
        var again = Review(Finding(1, 90, "DEMO-003"), Finding(2, 20));

        Assert.Equal(TriageMatch.KeyOf(first, first.Findings[0]), TriageMatch.KeyOf(again, again.Findings[1]));
        Assert.NotEqual(TriageMatch.KeyOf(first, first.Findings[0]), TriageMatch.KeyOf(again, again.Findings[0]));
        Assert.NotEqual(TriageMatch.KeyOf(first, first.Findings[0]), TriageMatch.KeyOf(first with { SourceCommit = new string('a', 40) }, first.Findings[0]));
    }

    [Fact]
    public void Two_findings_of_a_rule_at_the_same_place_are_decided_one_by_one()
    {
        var review = Review(Finding(1, 20), Finding(2, 20));

        As("Ada").Decide(As("Ada").Items(review)[1], TriageDecision.Skip, null);
        Assert.Equal(new[] { null, "skipped" }, As("Ada").Items(review).Select(i => i.State?.Word));

        As("Ada").Decide(As("Ada").Items(review)[0], TriageDecision.Wrong, "Logged by the caller.");
        Assert.Equal(new[] { "wrong", "skipped" }, As("Ada").Items(review).Select(i => i.State?.Word));
        Assert.NotEqual(TriageMatch.KeyOf(review, review.Findings[0]), TriageMatch.KeyOf(review, review.Findings[1]));
    }

    [Fact]
    public async Task Two_people_who_post_at_the_same_moment_post_one_comment()
    {
        var review = Review(Finding(1, 20));
        var item = Assert.Single(As("Ada").Items(review));

        var outcomes = await Task.WhenAll(new[] { "Ada", "Ben", "Cem", "Dora" }
            .Select(p => Task.Run(() => As(p).Decide(item, TriageDecision.Post, null), TestContext.Current.CancellationToken)));

        Assert.Equal(1, Posts);
        Assert.Single(outcomes, o => o.Posted);
        Assert.Equal(3, outcomes.Count(o => o.Text == "Already on pull request 42."));
        Assert.Single(_store.Recorded);
    }

    [Fact]
    public void A_decision_somebody_made_meanwhile_is_not_changed_unseen()
    {
        var review = Review(Finding(1, 20));
        var open = Assert.Single(As("Ben").Items(review));
        As("Ada").Decide(open, TriageDecision.Post, null);

        var refused = Assert.Throws<InvalidOperationException>(() => As("Ben").Decide(open, TriageDecision.Wrong, "Logged by the caller."));

        Assert.Equal("Finding 1 was decided meanwhile: posted by Ada. Look at it again before you change it.", refused.Message);
        Assert.Equal("posted", Assert.Single(As("Ben").Items(review)).State!.Word);

        // Now he sees it, and changes it with a reason.
        var seen = Assert.Single(As("Ben").Items(review));
        Assert.Throws<ArgumentException>(() => As("Ben").Decide(seen, TriageDecision.Skip, null));
        var outcome = As("Ben").Decide(seen, TriageDecision.Skip, "Generated code");
        Assert.Equal(("posted", "Ada"), (outcome.Before!.Word, outcome.Before.Latest.By));
        Assert.Equal(("skipped", "Ben"), (Assert.Single(As("Ben").Items(review)).State!.Word, Assert.Single(_store.Recorded).Entry.By));
    }

    [Fact]
    public void Without_an_answer_about_the_comments_nothing_is_posted_and_nothing_withdrawn()
    {
        var review = Review(Finding(1, 20), Finding(2, 60));
        _fixture.Azure.ThreadsFail = true;
        var items = As("Ada").Items(review);

        var refused = Assert.Throws<InvalidOperationException>(() => As("Ada").Decide(items[0], TriageDecision.Post, null));

        Assert.StartsWith("Azure DevOps did not say which comments are on the pull request, so nothing was changed: ", refused.Message, StringComparison.Ordinal);
        Assert.Equal(0, Posts);
        Assert.Empty(_store.Recorded);
        Assert.Equal("Skipped.", As("Ada").Decide(items[1], TriageDecision.Skip, null).Text);
    }

    [Fact]
    public void A_comment_next_to_another_finding_does_not_stop_the_post()
    {
        _fixture.Azure.YaarComment = true; // DEMO-001 at src/Demo/OrderWorker.cs line 12
        var review = Review(Finding(1, 12, file: "src/Demo/OrderWorker.cs"), Finding(2, 14, file: "src/Demo/OrderWorker.cs"));
        var items = As("Ada").Items(review);
        Assert.Equal(new[] { "posted", null }, items.Select(i => i.State?.Word));

        Assert.True(As("Ada").Decide(items[1], TriageDecision.Post, null).Posted);
        Assert.Equal(1, Posts);
    }

    [Fact]
    public void The_web_workspace_counts_and_finds_decisions_by_place()
    {
        var bare = _fixture.RulesWithRemote();
        using var fresh = new ReviewFixture();
        using var routing = new ReviewFixture.Routing(fresh.Azure);
        var workspace = new ProjectWorkspace(new WorkspaceSettings("demo", Path.Join(fresh.Root, "web", "demo"), [ReviewFixture.Repo], new Uri(bare).AbsoluteUri, "main",
            new Uri("https://llm.example.local"), "project-token", "project-key"), routing);
        workspace.Review(ReviewFixture.Repo, 42, "test", cancel: TestContext.Current.CancellationToken);
        var review = workspace.Load(ReviewFixture.Repo, 42)!;
        var items = workspace.Findings(review, ReviewFixture.Repo, _store, "vera")!;
        var all = items.Count;
        Assert.All(items, i => Assert.Null(i.State));

        Assert.Equal("Skipped.", workspace.Decide(ReviewFixture.Repo, items[0], TriageDecision.Skip, null, _store, "vera").Text);

        var saved = Assert.Single(workspace.SavedReviews((_, pullRequest) => _store.Load(pullRequest)));
        Assert.Equal((all, 1), (saved.Findings, saved.Decided));
        Assert.Equal(0, Assert.Single(workspace.SavedReviews()).Decided);
        Assert.Null(workspace.Findings(null, ReviewFixture.Repo, _store, "vera"));

        var finding = review.Findings[0];
        Assert.Equal((finding.File, finding.Line, 0), (workspace.FindingOf(ReviewFixture.Repo, 42, review.SourceCommit, finding.Number, finding.RuleId) is { } found
            ? (found.Finding.File, found.Finding.Line, found.Occurrence) : default));
        Assert.Null(workspace.FindingOf(ReviewFixture.Repo, 42, review.SourceCommit, finding.Number, "DEMO-999"));
        Assert.Null(workspace.FindingOf(ReviewFixture.Repo, 42, new string('a', 40), finding.Number, finding.RuleId));
    }
}
