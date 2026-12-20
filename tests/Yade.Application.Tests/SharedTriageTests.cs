using Yade.Core;
using Yade.Core.Cache;
using Yade.Core.Review;

namespace Yade.Application.Tests;

/// <summary>Decisions on findings shared with the team through the branch <c>yade-stats</c> (change add-shared-triage).
/// Two "computers" are two sets of local folders against one rule repository and one fake Azure DevOps.</summary>
public sealed class SharedTriageTests : IDisposable
{
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";

    private readonly ReviewFixture _fixture = new();
    private readonly GitRunner _git = new();

    public void Dispose() => _fixture.Dispose();

    private static ReviewFinding Finding(int number, int? line, string rule = "DEMO-001", string? file = "src/A.cs") =>
        new(number, rule, "t", "L1", Severity.Major, RuleStatus.Released, file, line, "m", null);

    private static TriageEntry Entry(int? line, string commit = Commit, string rule = "DEMO-001", string? file = "src/A.cs", string? by = null,
        TriageDecision decision = TriageDecision.Skip, int minute = 0) =>
        new(commit, rule, file, line, decision, null, new DateTimeOffset(2026, 12, 20, 8, minute, 0, TimeSpan.Zero), by, by is null ? null : "id-" + by);

    [Fact]
    public void A_decision_matches_the_nearest_finding_within_the_tolerance()
    {
        IReadOnlyList<ReviewFinding> findings = [Finding(1, 11), Finding(2, 15), Finding(3, 40, file: "src/B.cs")];

        var decided = TriageMatch.Assign(Commit, findings, [Entry(12), Entry(16), Entry(30), Entry(14, commit: new string('a', 40))], 3);

        Assert.Equal(new[] { 1, 2 }, decided.Keys.Order());
        Assert.Equal(12, Assert.Single(decided[1]).Line);
        Assert.Equal(16, Assert.Single(decided[2]).Line);
        Assert.Empty(TriageMatch.Assign(Commit, findings, [Entry(12)], 0));
        Assert.Single(TriageMatch.Assign(Commit, findings, [Entry(40, file: "/src\\B.cs")], 0));
        Assert.Single(TriageMatch.Assign(Commit, [Finding(1, null, file: null)], [Entry(null, file: null)], 3));
    }

    [Fact]
    public void State_shows_who_decided_and_different_decisions()
    {
        bool Me(TriageEntry e) => e.By is null or "Me";

        var other = TriageMatch.State([Entry(11, by: "Demo Reviewer", decision: TriageDecision.Wrong)], Me);
        Assert.Equal("wrong · Demo Reviewer", other.Text);
        Assert.StartsWith("Marked wrong by Demo Reviewer on ", other.Note, StringComparison.Ordinal);

        var mine = TriageMatch.State([Entry(11, by: "Me", decision: TriageDecision.Post)], Me);
        Assert.Equal("posted", mine.Text);
        Assert.StartsWith("Posted by you on ", mine.Note, StringComparison.Ordinal);

        var both = TriageMatch.State([Entry(11, by: "Me", decision: TriageDecision.Post), Entry(12, by: "Demo Reviewer", decision: TriageDecision.Wrong, minute: 5)], Me);
        Assert.True(both.Conflict);
        Assert.Equal(TriageDecision.Wrong, both.Latest.Decision);
        Assert.Equal("⚠ different decisions", both.Text);
        Assert.EndsWith("Others decided this finding differently.", both.Note, StringComparison.Ordinal);

        Assert.False(TriageMatch.State([Entry(11, by: "Me"), Entry(11, by: "Me", decision: TriageDecision.Post, minute: 3)], Me).Conflict);
    }

    [Fact]
    public void A_yade_comment_counts_as_posted()
    {
        var threads = new[]
        {
            new PullRequestThread(1, "active", "🟠 **[major | L1] DEMO-001 Title**\n\nm\n\n_YADE · rule DEMO-001_", "src/A.cs", 12, "Carla Reviewer", "carla@example.local"),
            new PullRequestThread(2, "active", "🟠 **[major | L1] DEMO-0011 Other**\n\n_YADE · rule DEMO-0011_", "src/A.cs", 11, "Carla Reviewer"),
            new PullRequestThread(3, "active", "DEMO-001 looks wrong here", "src/A.cs", 11, "Ben Reviewer"),
        };

        var entry = Assert.Single(TriageMatch.FromComments(Commit, threads, [Finding(1, 11)]));

        Assert.Equal((TriageDecision.Post, "Carla Reviewer", 12), (entry.Decision, entry.By, entry.Line));
    }

    [Fact]
    public void Triage_settings_are_read_and_written()
    {
        var folder = Path.Join(_fixture.Root, "settings");
        Directory.CreateDirectory(folder);
        Assert.Equal(TriageSettings.Default, RuleConfigFile.Load(folder).Triage);

        File.WriteAllText(Path.Join(folder, "yade.json"), """{ "triage": { "shared": false, "lineTolerance": 5 } }""");
        Assert.Equal(new TriageSettings(false, 5), RuleConfigFile.Load(folder).Triage);

        RuleConfigFile.Save(folder, RuleConfigFile.Settings(folder) with { ShareDecisions = true, LineTolerance = 2 });
        Assert.Equal(new TriageSettings(true, 2), RuleConfigFile.Load(folder).Triage);

        File.WriteAllText(Path.Join(folder, "yade.json"), """{ "triage": { "lineTolerance": -1 } }""");
        var errors = new List<RuleError>();
        YadeConfig.Load(folder, errors);
        Assert.Contains(errors, e => e.Message.Contains("triage.lineTolerance", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_decision_reaches_the_other_computer_with_the_name_of_who_decided()
    {
        var bare = _fixture.RulesWithRemote();
        _fixture.Azure.User = "Demo Reviewer";
        using (var first = new ReviewWorkflow(_fixture.Environment(), _fixture.Project))
        {
            first.Run([Assert.Single(first.PullRequests()).PullRequest], ReviewFixture.DemoRule, skipUnchanged: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
            var item = Assert.Single(first.Queue([42]));
            Assert.Equal("Skipped.", first.Decide(item, TriageDecision.Skip, "Correct, but not worth a comment"));
            await first.Sharing;
            Assert.Null(first.SharingProblem);
            Assert.Equal(0, first.NotShared());
        }

        var files = _git.Check(bare, "ls-tree", "-r", "--name-only", "yade-stats");
        var path = Assert.Single(files.Split('\n'), f => f.StartsWith("triage/", StringComparison.Ordinal));
        Assert.Contains("/pr42/", path, StringComparison.Ordinal);
        var json = _git.Check(bare, "show", "yade-stats:" + path);
        Assert.Contains("\"decision\": \"skip\"", json, StringComparison.Ordinal);
        Assert.Contains("\"by\": \"Demo Reviewer\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("swallowed", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("catch", json, StringComparison.Ordinal);

        _fixture.Azure.User = "Other Reviewer";
        using var second = new ReviewWorkflow(_fixture.OtherComputer(), _fixture.Project);
        second.Run([Assert.Single(second.PullRequests()).PullRequest], ReviewFixture.DemoRule, skipUnchanged: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);

        Assert.Empty(second.Queue([42]));
        var shown = Assert.Single(second.Findings([42]));
        Assert.Equal("skipped · Demo Reviewer", shown.State!.Text);
        Assert.StartsWith("Skipped by Demo Reviewer on ", shown.State.Note, StringComparison.Ordinal);
        Assert.EndsWith(": Correct, but not worth a comment", shown.State.Note, StringComparison.Ordinal);
        Assert.Equal(0, Assert.Single(second.PullRequests()).Undecided);
        Assert.Single(second.Decisions(42));
    }

    [Fact]
    public async Task A_decision_that_cannot_be_pushed_stays_on_the_computer_until_the_next_reading()
    {
        var bare = _fixture.RulesWithRemote();
        _git.Check(_fixture.Rules, "remote", "set-url", "origin", new Uri(Path.Join(_fixture.Root, "missing.git")).AbsoluteUri);
        using var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);
        workflow.Run([Assert.Single(workflow.PullRequests()).PullRequest], ReviewFixture.DemoRule, skipUnchanged: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);

        workflow.Decide(Assert.Single(workflow.Queue([42])), TriageDecision.Skip, null);
        await workflow.Sharing;

        Assert.NotNull(workflow.SharingProblem);
        Assert.Equal(1, workflow.NotShared());
        Assert.Empty(workflow.Queue([42]));

        _git.Check(_fixture.Rules, "remote", "set-url", "origin", new Uri(bare).AbsoluteUri);
        workflow.Sync(force: true);

        Assert.Null(workflow.SharingProblem);
        Assert.Equal(0, workflow.NotShared());
        Assert.Contains("triage/", _git.Check(bare, "ls-tree", "-r", "--name-only", "yade-stats"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Switched_off_decisions_stay_on_the_computer()
    {
        var bare = _fixture.RulesWithRemote();
        RuleConfigFile.Save(_fixture.Rules, RuleConfigFile.Settings(_fixture.Rules) with { ShareDecisions = false });
        using var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);
        workflow.Run([Assert.Single(workflow.PullRequests()).PullRequest], ReviewFixture.DemoRule, skipUnchanged: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);

        workflow.Decide(Assert.Single(workflow.Queue([42])), TriageDecision.Skip, null);
        await workflow.Sharing;

        Assert.Equal(0, workflow.NotShared());
        Assert.False(_git.Run(bare, "rev-parse", "--verify", "yade-stats").Succeeded);
    }

    [Fact]
    public void A_yade_comment_on_the_pull_request_is_not_posted_again()
    {
        _fixture.Azure.YadeComment = true;
        using var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);
        workflow.Run([Assert.Single(workflow.PullRequests()).PullRequest], ReviewFixture.DemoRule, skipUnchanged: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);

        var item = Assert.Single(workflow.Findings([42]));
        Assert.Equal("posted · Carla Reviewer", item.State!.Text);
        Assert.Empty(workflow.Queue([42]));

        Assert.Equal("Already on pull request 42.", workflow.Decide(item with { State = null }, TriageDecision.Post, null));
        Assert.DoesNotContain(_fixture.Azure.Requests, r => r.Method == HttpMethod.Post);
    }

    [Fact]
    public void Changing_a_posted_finding_withdraws_the_comment_and_needs_a_reason_for_someone_elses()
    {
        _fixture.Azure.YadeComment = true;
        using var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);
        workflow.Run([Assert.Single(workflow.PullRequests()).PullRequest], ReviewFixture.DemoRule, skipUnchanged: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        var item = Assert.Single(workflow.Findings([42]));

        var refused = Assert.Throws<ArgumentException>(() => workflow.Decide(item, TriageDecision.Skip, null));
        Assert.Contains("Carla Reviewer", refused.Message, StringComparison.Ordinal);
        Assert.Equal("Comment withdrawn. Skipped.", workflow.Decide(item, TriageDecision.Skip, "Generated code"));

        Assert.Contains(_fixture.Azure.Requests, r => r.Method == HttpMethod.Post && r.Path.EndsWith("/threads/21/comments", StringComparison.Ordinal));
        Assert.Contains(_fixture.Azure.Requests, r => r.Method == HttpMethod.Patch && r.Path.EndsWith("/threads/21", StringComparison.Ordinal));
        var now = Assert.Single(workflow.Findings([42])).State!;
        Assert.Equal(("skipped", false, false), (now.Text, now.ByOther, now.Conflict));
        Assert.Equal("Already skipped.", workflow.Decide(item, TriageDecision.Skip, null));
    }

    [Fact]
    public void Changing_a_wrong_finding_takes_the_test_case_back()
    {
        using var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);
        workflow.Run([Assert.Single(workflow.PullRequests()).PullRequest], ReviewFixture.DemoRule, skipUnchanged: false, "0.0.0-test", cancel: TestContext.Current.CancellationToken);
        var item = Assert.Single(workflow.Queue([42]));
        workflow.Decide(item, TriageDecision.Wrong, "The caller logs it");
        var added = Assert.Single(workflow.Decisions(42)).Case;
        Assert.NotNull(added);
        Assert.True(File.Exists(Path.Join(_fixture.Rules, added)));

        var text = workflow.Decide(Assert.Single(workflow.Findings([42])), TriageDecision.Skip, null);

        Assert.Equal("Test case " + added + " taken back. Skipped.", text);
        Assert.False(File.Exists(Path.Join(_fixture.Rules, added)));
        Assert.Equal(TriageDecision.Skip, Assert.Single(workflow.Findings([42])).State!.Latest.Decision);
    }
}
