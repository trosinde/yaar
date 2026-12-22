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

    /// <summary>One group (change add-finding-groups): three places of DEMO-001, led by number 2, and one of DEMO-003; number 5 is alone.</summary>
    private static ReviewResult Grouped() =>
        Review(Finding(1, 20), Finding(2, 40), Finding(3, 60), Finding(4, 80, "DEMO-003"), Finding(5, 100)) with { Groups = [new([2, 1, 3, 4], "One cause", true)] };

    private string[] Words(string person) => [.. As(person).Items(Grouped()).SelectMany(i => i.All).OrderBy(i => i.Finding.Number).Select(i => i.State?.Word ?? "open")];

    private string[] OpenComments => [.. _fixture.Azure.Comments!.Where(c => c["status"]!.GetValue<string>() == "active").Select(c => c["comments"]![0]!["content"]!.GetValue<string>())];

    [Fact]
    public void A_group_is_one_item_and_posts_one_comment_for_all_its_places()
    {
        _fixture.Azure.Comments = [];
        var items = As("Ada").Items(Grouped());
        Assert.Equal(new[] { "2:1,3,4", "5:" }, items.Select(i => i.Finding.Number + ":" + string.Join(",", i.Others.Select(o => o.Finding.Number))));
        Assert.Equal("One cause", items[0].Cause);

        var outcome = As("Ada").Decide(items[0], TriageDecision.Post, null);

        Assert.True(outcome.Posted);
        var comment = Assert.Single(OpenComments);
        Assert.Contains("**Also at:** `src/A.cs:20`, `src/A.cs:60`, `src/A.cs:80`", comment, StringComparison.Ordinal);
        Assert.Contains("**Also violates:** DEMO-003 t", comment, StringComparison.Ordinal);
        Assert.Equal(new[] { "posted", "posted", "posted", "posted", "open" }, Words("Ada"));
        Assert.Equal("Already on pull request 42.", As("Ada").Decide(As("Ada").Items(Grouped())[0], TriageDecision.Post, null).Text);
        Assert.Single(OpenComments);
    }

    [Fact]
    public void Wrong_counts_for_the_leading_rule_with_one_case_and_the_other_rule_stays_open()
    {
        var outcome = As("Ada").Decide(As("Ada").Items(Grouped())[0], TriageDecision.Wrong, "Generated code");

        Assert.StartsWith("DEMO-001: test case", outcome.Text, StringComparison.Ordinal);
        Assert.Equal(new[] { "wrong", "wrong", "wrong", "open", "open" }, Words("Ada"));
        Assert.Single(_store.Recorded, r => r.Entry.Case is not null);
        var items = As("Ada").Items(Grouped());
        Assert.Equal(new[] { 2, 4, 5 }, items.Select(i => i.Finding.Number));

        // Taken back: the case goes, the three places are skipped together.
        As("Ada").Decide(items[0], TriageDecision.Skip, null);
        Assert.Equal(new[] { "skipped", "skipped", "skipped", "open", "open" }, Words("Ada"));
        Assert.DoesNotContain(Directory.EnumerateFiles(_fixture.Rules, "*", SearchOption.AllDirectories), f => File.ReadAllText(f).Contains("Generated code", StringComparison.Ordinal));
    }

    [Fact]
    public void Changing_a_posted_group_withdraws_its_comment_and_the_rest_gets_its_own()
    {
        _fixture.Azure.Comments = [];
        As("Ada").Decide(As("Ada").Items(Grouped())[0], TriageDecision.Post, null);

        var outcome = As("Ada").Decide(As("Ada").Items(Grouped())[0], TriageDecision.Wrong, "Generated code");

        Assert.StartsWith("The other finding of the group has a comment of its own now. Comment withdrawn. DEMO-001: test case", outcome.Text, StringComparison.Ordinal);
        Assert.Contains("DEMO-003", Assert.Single(OpenComments).Split('\n')[0], StringComparison.Ordinal);
        Assert.Equal(new[] { "wrong", "wrong", "wrong", "posted", "open" }, Words("Ada"));
    }

    [Fact]
    public void One_place_can_be_decided_alone_and_leaves_the_group()
    {
        _fixture.Azure.Comments = [];
        As("Ada").Decide(As("Ada").Items(Grouped())[0].Others[1], TriageDecision.Skip, null);
        var items = As("Ada").Items(Grouped());
        Assert.Equal(new[] { "2:1,4", "3:", "5:" }, items.Select(i => i.Finding.Number + ":" + string.Join(",", i.Others.Select(o => o.Finding.Number))));

        As("Ada").Decide(items[0], TriageDecision.Post, null);
        var outcome = As("Ada").Decide(As("Ada").Items(Grouped())[0].Others[0], TriageDecision.Skip, null);

        Assert.Equal("The comment of the group still names this place. Skipped.", outcome.Text);
        Assert.Single(OpenComments);
        Assert.Equal(new[] { "skipped", "posted", "skipped", "posted", "open" }, Words("Ada"));
    }

    [Fact]
    public void The_comment_of_a_colleague_speaks_for_the_whole_group_without_a_shared_decision()
    {
        _fixture.Azure.Comments = [];
        As("Ada").Decide(As("Ada").Items(Grouped())[0], TriageDecision.Post, null);
        _store.Recorded.Clear();

        Assert.Equal(new[] { "posted", "posted", "posted", "posted", "open" }, Words("Ben"));
        Assert.Equal("Already on pull request 42.", As("Ben").Decide(As("Ben").Items(Grouped())[0], TriageDecision.Post, null).Text);
    }

    [Fact]
    public void A_place_a_colleague_decided_meanwhile_stops_the_decision_on_the_group()
    {
        var seen = As("Ben").Items(Grouped())[0];
        As("Ada").Decide(As("Ada").Items(Grouped())[0].Others[0], TriageDecision.Skip, null);

        var refused = Assert.Throws<InvalidOperationException>(() => As("Ben").Decide(seen, TriageDecision.Post, null));

        Assert.StartsWith("Finding 1 was decided meanwhile: skipped by Ada.", refused.Message, StringComparison.Ordinal);
        Assert.Equal(0, Posts);
        Assert.Single(_store.Recorded);
    }

    [Fact]
    public void Places_of_a_group_decided_together_count_once_per_rule()
    {
        As("Ada").Decide(As("Ada").Items(Grouped())[0], TriageDecision.Skip, null);
        As("Ada").Decide(As("Ada").Items(Grouped()).Single(i => i.Finding.Number == 5), TriageDecision.Skip, null);

        var once = TriageMatch.OncePerGroup(Grouped(), _store.Load(42), 3);

        Assert.Equal(5, _store.Load(42).Count);
        Assert.Equal(new[] { "DEMO-001:100", "DEMO-001:40", "DEMO-003:80" }, once.Select(e => e.RuleId + ":" + e.Line).Order(StringComparer.Ordinal));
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
