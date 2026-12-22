using Yaar.Core.Cache;
using Yaar.Core.Gym;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Core.Tests;

public sealed class ReviewerTests : IDisposable
{
    private readonly TempRoot _temp = new();
    private readonly GitRunner _git = new();
    private readonly string _source;
    private readonly HttpClient _http;

    public ReviewerTests()
    {
        _source = Path.Join(_temp.Root, "source");
        Directory.CreateDirectory(_source);
        _git.Check(_source, "init", "--quiet", "-b", "main");
        _git.Check(_source, "config", "user.name", "YAAR Test");
        _git.Check(_source, "config", "user.email", "test@example.local");
        _git.Check(_source, "config", "commit.gpgsign", "false");
        File.WriteAllText(Path.Join(_source, "README.md"), "demo\n");
        _git.Check(_source, "add", "--all");
        _git.Check(_source, "commit", "--quiet", "-m", "base");
        Target = _git.Check(_source, "rev-parse", "HEAD");
        _git.Check(_source, "checkout", "--quiet", "-b", "feature");
        var code = ExpectedFindings.Load(Repo.Demo()).For("DEMO-001")[0].Files[0].Content;
        Directory.CreateDirectory(Path.Join(_source, "src", "Demo"));
        File.WriteAllText(Path.Join(_source, "src", "Demo", "OrderWorker.cs"), code);
        _git.Check(_source, "add", "--all");
        _git.Check(_source, "commit", "--quiet", "-m", "worker");
        Source = _git.Check(_source, "rev-parse", "HEAD");
        _http = new HttpClient(new GymFakeEndpoint(["model-a"], (_, user, _) => GymFakeEndpoint.Correct(user)));
    }

    private string Target { get; }

    private string Source { get; }

    public void Dispose()
    {
        _http.Dispose();
        _temp.Dispose();
    }

    private PullRequestInfo Pr => new(42, "Add order worker", "Demo Author", "refs/heads/feature", "refs/heads/main", Source, Target,
        DateTimeOffset.UtcNow, new Uri(_source).AbsoluteUri);

    private Reviewer CreateReviewer()
    {
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY",
            new Dictionary<string, ModelPrice> { ["model-a"] = new(1m, 1m) });
        return new Reviewer(new ModelGateway(settings, _http, "test-key"),
            new RepoCache(new CacheLayout(Path.Join(_temp.Root, "cache")), _git), _git);
    }

    private static ModelInfo AnyModel(string _) => new("model-a", null, null, new ModelPrice(1m, 1m));

    [Fact]
    public async Task Single_rule_finds_the_swallowed_exception()
    {
        var rules = Core.Review.Reviewer.Select(RuleLoader.Load(Repo.Demo()).Rules, "DEMO-001", null);

        var result = await CreateReviewer().ReviewAsync("https://devops.example.local/tfs/C/Demo/_git/app", Pr, rules, AnyModel, "abc",
            cancellationToken: TestContext.Current.CancellationToken);

        var finding = Assert.Single(result.Findings);
        Assert.Equal(1, finding.Number);
        Assert.Equal("DEMO-001", finding.RuleId);
        Assert.Equal("src/Demo/OrderWorker.cs", finding.File);
        Assert.Equal(11, finding.Line);
        Assert.Equal("Log the InvalidOperationException.", finding.Fix);
        Assert.Equal("catch (InvalidOperationException)", finding.Code);
        Assert.True(finding.CodeFound);
        Assert.Null(finding.CodeWarning);
        Assert.Equal(Target, result.BaseCommit);
        Assert.Empty(result.Errors);
        Assert.Equal("[1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.", Core.Review.Reviewer.Line(finding));
    }

    [Fact]
    public async Task Finding_in_a_diagram_quotes_the_connection_and_has_no_line()
    {
        File.WriteAllBytes(Path.Join(_source, "context.png"), DiagramPng.Text(DiagramPng.Model()));
        _git.Check(_source, "add", "--all");
        _git.Check(_source, "commit", "--quiet", "-m", "diagram");
        var pr = Pr with { SourceCommit = _git.Check(_source, "rev-parse", "HEAD") };
        using var http = new HttpClient(new GymFakeEndpoint(["model-a"], (_, user, _) => (200,
            user.Contains("+  connection [Order Worker] -> [Orders]: writes\n", StringComparison.Ordinal)
                ? System.Text.Json.JsonSerializer.Serialize(new { findings = new[] { new { file = "context.png", line = 5, code = "+  connection [Order Worker] -> [Orders]: writes",
                    message = "Order Worker writes to Orders directly.", fix = "Connect Order Worker with the service of Orders." } } })
                : GymFakeEndpoint.NoFindings)));
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY", new Dictionary<string, ModelPrice> { ["model-a"] = new(1m, 1m) });
        var reviewer = new Reviewer(new ModelGateway(settings, http, "test-key"), new RepoCache(new CacheLayout(Path.Join(_temp.Root, "cache")), _git), _git);
        var rule = RuleLoader.Load(Repo.Demo()).Rules.Single(r => r.Id == "DEMO-001") with { AppliesTo = ["**/*.png"] };

        var result = await reviewer.ReviewAsync("https://devops.example.local/tfs/C/Demo/_git/app", pr, [rule], AnyModel, null,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
        var finding = Assert.Single(result.Findings);
        Assert.Equal(("context.png", null, "connection [Order Worker] -> [Orders]: writes"), (finding.File, finding.Line, finding.Code));
        Assert.Null(finding.CodeWarning);
    }

    [Fact]
    public async Task Pull_request_without_merge_commits_stops()
    {
        var rules = Core.Review.Reviewer.Select(RuleLoader.Load(Repo.Demo()).Rules, "DEMO-001", null);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateReviewer().ReviewAsync(
            "https://devops.example.local/tfs/C/Demo/_git/app", Pr with { TargetCommit = "" }, rules, AnyModel, null,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.StartsWith("pull request 42 has no merge commits from Azure DevOps yet", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rule_without_matching_files_is_skipped()
    {
        var rules = RuleLoader.Load(Repo.Demo()).Rules.Where(r => r.Id == "DEMO-001")
            .Select(r => r with { AppliesTo = ["docs/**"] }).ToList();

        var result = await CreateReviewer().ReviewAsync("https://devops.example.local/tfs/C/Demo/_git/app", Pr, rules, AnyModel, null,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(result.Findings);
        Assert.Equal(new[] { "DEMO-001 (no matching files)" }, result.Skipped);
    }

    [Fact]
    public async Task Each_rule_has_an_outcome()
    {
        var demo = RuleLoader.Load(Repo.Demo()).Rules.Single(r => r.Id == "DEMO-001");
        Rule[] rules =
        [
            demo with { Model = "model-a" },
            demo with { Id = "DEMO-007", Model = "model-b" },
            demo with { Id = "DEMO-008", Model = "model-c" },
            demo with { Id = "DEMO-009", Model = "model-a", AppliesTo = ["docs/**"] },
        ];
        using var endpoint = new GymFakeEndpoint(["model-a", "model-b", "model-c"], (model, user, _) => model switch
        {
            "model-a" => GymFakeEndpoint.Correct(user),
            "model-b" => (200, GymFakeEndpoint.NoFindings),
            _ => (500, ""),
        });
        using var http = new HttpClient(endpoint);
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY", new Dictionary<string, ModelPrice>());
        var reviewer = new Core.Review.Reviewer(new ModelGateway(settings, http, "test-key"),
            new RepoCache(new CacheLayout(Path.Join(_temp.Root, "cache")), _git), _git);

        var result = await reviewer.ReviewAsync("https://devops.example.local/tfs/C/Demo/_git/app", Pr, rules,
            id => new ModelInfo(id, null, null, new ModelPrice(1m, 1m)), null, cancellationToken: TestContext.Current.CancellationToken);

        var runs = result.Runs!.ToDictionary(r => r.RuleId, StringComparer.Ordinal);
        Assert.Equal(new[] { "DEMO-001", "DEMO-007", "DEMO-008", "DEMO-009" }, result.Runs!.Select(r => r.RuleId));
        Assert.Equal((RuleOutcome.Finding, 1, "model-a", 1000L, 100L), (runs["DEMO-001"].Outcome, runs["DEMO-001"].Findings, runs["DEMO-001"].Model, runs["DEMO-001"].InputTokens, runs["DEMO-001"].OutputTokens));
        Assert.Equal((RuleOutcome.Checked, 0, "model-b"), (runs["DEMO-007"].Outcome, runs["DEMO-007"].Findings, runs["DEMO-007"].Model));
        Assert.Equal((RuleOutcome.Error, "model-c"), (runs["DEMO-008"].Outcome, runs["DEMO-008"].Model));
        Assert.Equal(new RuleRun("DEMO-009", RuleOutcome.NotApplicable, 0, null, 0, 0, 0m) { RuleVersion = demo.Version }, runs["DEMO-009"]);
        Assert.NotNull(runs["DEMO-001"].Seconds);
        Assert.NotNull(result.Seconds);
        Assert.Equal(2, endpoint.ChatModels.Count(m => m is "model-a" or "model-b"));
    }

    /// <summary>Change fix-lost-rule-answers: the model was asked and paid for, although the rule failed.</summary>
    [Fact]
    public async Task Failed_rule_keeps_its_tokens_and_cost()
    {
        var demo = RuleLoader.Load(Repo.Demo()).Rules.Single(r => r.Id == "DEMO-001");
        using var http = new HttpClient(new GymFakeEndpoint(["model-a"], (_, _, _) => (200, "I found nothing.")));
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY", new Dictionary<string, ModelPrice>());
        var reviewer = new Reviewer(new ModelGateway(settings, http, "test-key"), new RepoCache(new CacheLayout(Path.Join(_temp.Root, "cache")), _git), _git);

        var result = await reviewer.ReviewAsync("https://devops.example.local/tfs/C/Demo/_git/app", Pr, [demo], AnyModel, null,
            cancellationToken: TestContext.Current.CancellationToken);

        var run = Assert.Single(result.Runs!);
        Assert.Equal((RuleOutcome.Error, 2000L, 200L, 0.0022m), (run.Outcome, run.InputTokens, run.OutputTokens, run.CostUsd!.Value));
        Assert.Equal(0.0022m, result.CostUsd);
        Assert.Equal("DEMO-001: model model-a did not return a JSON object (16 characters of text)", Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Progress_reports_fetching_then_each_applicable_rule()
    {
        var demo = RuleLoader.Load(Repo.Demo()).Rules.Single(r => r.Id == "DEMO-001");
        Rule[] rules = [demo, demo with { Id = "DEMO-007" }, demo with { Id = "DEMO-009", AppliesTo = ["docs/**"] }];
        var steps = new Steps();

        await CreateReviewer().ReviewAsync("https://devops.example.local/tfs/C/Demo/_git/app", Pr, rules, AnyModel, null,
            cancellationToken: TestContext.Current.CancellationToken, progress: steps);

        Assert.Equal(ReviewPhase.Fetching, steps.All[0].Phase);
        var done = steps.All.Skip(1).ToList();
        Assert.Equal(2, done.Count);
        Assert.All(done, s => Assert.Equal((ReviewPhase.Rules, 2), (s.Phase, s.Total)));
        Assert.Equal(new[] { 1, 2 }, done.Select(s => s.Done).Order());
        Assert.Equal(new[] { "DEMO-001", "DEMO-007" }, done.Select(s => s.RuleId).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Cancelled_review_stops_before_the_model_calls()
    {
        var rules = Core.Review.Reviewer.Select(RuleLoader.Load(Repo.Demo()).Rules, "DEMO-001", null);
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateReviewer().ReviewAsync(
            "https://devops.example.local/tfs/C/Demo/_git/app", Pr, rules, AnyModel, null, cancellationToken: cancel.Token));
    }

    private sealed class Steps : IProgress<ReviewProgress>
    {
        public List<ReviewProgress> All { get; } = [];

        public void Report(ReviewProgress value)
        {
            lock (All)
            {
                All.Add(value);
            }
        }
    }

    [Fact]
    public void Review_saved_before_this_change_still_loads()
    {
        var folder = Path.Join(_temp.Root, "reviews");
        var result = new ReviewResult("https://devops.example.local/tfs/C/Demo/_git/app", 7, "t", "refs/heads/feature", Source, Target,
            "file:///x", null, ["DEMO-001"], [], [], [], 0m);
        var file = ReviewStore.Save(folder, result);
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        json.Remove("Runs");
        File.WriteAllText(file, json.ToJsonString());

        Assert.DoesNotContain("Runs", File.ReadAllText(file), StringComparison.Ordinal);
        Assert.Null(ReviewStore.Load(folder, result.RepositoryUrl, 7).Runs);
    }

    [Fact]
    public void Active_rules_are_observe_and_released_and_enabled()
    {
        var rules = RuleLoader.Load(Repo.Demo()).Rules;

        Assert.Equal(new[] { "DEMO-003", "DEMO-004" }, Core.Review.Reviewer.Select(rules, null, null).Select(r => r.Id));
        Assert.Equal(new[] { "DEMO-003" }, Core.Review.Reviewer.Select(rules, null, "resources").Select(r => r.Id));
        Assert.Throws<InvalidOperationException>(() => Core.Review.Reviewer.Select(rules, "DEMO-005", null));
    }

    [Fact]
    public void Category_and_status_narrow_the_active_rules()
    {
        var rules = RuleLoader.Load(Repo.Demo()).Rules;

        Assert.Equal(new[] { "DEMO-004" }, Core.Review.Reviewer.Select(rules, null, null, null, RuleStatus.Released).Select(r => r.Id));
        Assert.Equal(new[] { "DEMO-003" }, Core.Review.Reviewer.Select(rules, null, null, "resources", null).Select(r => r.Id));
        Assert.Equal(new[] { "DEMO-003" }, Core.Review.Reviewer.Select(rules, null, "resources", "resources", RuleStatus.Observe).Select(r => r.Id));
        Assert.Empty(Core.Review.Reviewer.Select(rules, null, null, "resources", RuleStatus.Released));
        Assert.Empty(Core.Review.Reviewer.Select(rules, null, null, "code", null));
        Assert.StartsWith("category 'nope' not found; categories: code, ",
            Assert.Throws<ArgumentException>(() => Core.Review.Reviewer.Select(rules, null, null, "nope", null)).Message, StringComparison.Ordinal);
        Assert.Equal("--category and --status do not combine with --rule",
            Assert.Throws<ArgumentException>(() => Core.Review.Reviewer.Select(rules, "DEMO-001", null, "code", null)).Message);
        Assert.Throws<ArgumentException>(() => Core.Review.Reviewer.Select(rules, null, null, null, RuleStatus.Draft));
    }

    [Fact]
    public void Selection_is_described_for_the_overview()
    {
        Assert.Equal("category resources · released", Core.Review.Reviewer.Describe(null, null, "resources", RuleStatus.Released));
        Assert.Equal("all categories · observe + released · set nightly", Core.Review.Reviewer.Describe(null, "nightly", null, null));
        Assert.Equal("rule DEMO-001", Core.Review.Reviewer.Describe("DEMO-001", null, null, null));
    }

    [Fact]
    public async Task Finding_without_a_real_line_is_kept_and_marked()
    {
        using var endpoint = new GymFakeEndpoint(["model-a"], (_, _, _) =>
            (200, """{"findings":[{"file":"src/Demo/OrderWorker.cs","line":11,"code":"catch (Exception)","message":"Swallowed.","fix":"Log it."}]}"""));
        using var http = new HttpClient(endpoint);
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY", new Dictionary<string, ModelPrice>());
        var reviewer = new Core.Review.Reviewer(new ModelGateway(settings, http, "test-key"),
            new RepoCache(new CacheLayout(Path.Join(_temp.Root, "cache")), _git), _git);
        var rules = Core.Review.Reviewer.Select(RuleLoader.Load(Repo.Demo()).Rules, "DEMO-001", null);

        var result = await reviewer.ReviewAsync("https://devops.example.local/tfs/C/Demo/_git/app", Pr, rules, AnyModel, null,
            cancellationToken: TestContext.Current.CancellationToken);

        var finding = Assert.Single(result.Findings);
        Assert.Equal(2, endpoint.ChatModels.Count);
        Assert.Equal(11, finding.Line);
        Assert.Null(finding.Code);
        Assert.False(finding.CodeFound);
        Assert.NotNull(finding.CodeWarning);
        Assert.DoesNotContain(finding.CodeWarning!, Core.Review.Reviewer.Comment(finding, null), StringComparison.Ordinal);
        var run = Assert.Single(result.Runs!);
        Assert.Equal((2000L, 200L), (run.InputTokens, run.OutputTokens));
    }

    [Theory]
    [InlineData("catch (InvalidOperationException)", "```")]
    [InlineData("var fence = \"```\";", "``````")]
    public void Comment_quotes_the_line(string code, string fence)
    {
        var finding = new ReviewFinding(1, "DEMO-001", "No silent catch", "L2", Severity.Major, RuleStatus.Released, "src/A.cs", 11, "Swallowed.", "Log it.",
            Code: code, CodeFound: true);

        Assert.StartsWith($"🟠 **[major | L2] DEMO-001 No silent catch**\n\n{fence}\n{code}\n{fence}\n\nSwallowed.\n\n**Fix:** Log it.\n",
            Core.Review.Reviewer.Comment(finding, null), StringComparison.Ordinal);
    }

    [Fact]
    public void Comment_names_severity_level_rule_and_fix()
    {
        var finding = new ReviewFinding(1, "DEMO-001", "No silent catch", "L2", Severity.Major, RuleStatus.Observe, "src/A.cs", 11, "Swallowed.", "Log it.");

        Assert.Equal(
            "🟠 **[major | L2] DEMO-001 No silent catch**\n\nSwallowed.\n\n**Fix:** Log it.\n\n_YAAR · rule DEMO-001 at 0123456789ab_",
            Core.Review.Reviewer.Comment(finding, "0123456789abcdef"));
    }

    [Theory]
    [InlineData(Severity.Critical, "🔴 **[critical | L2] ")]
    [InlineData(Severity.Major, "🟠 **[major | L2] ")]
    [InlineData(Severity.Minor, "🟡 **[minor | L2] ")]
    public void Comment_starts_with_the_coloured_mark_of_its_severity(Severity severity, string start)
    {
        var finding = new ReviewFinding(1, "DEMO-001", "No silent catch", "L2", severity, RuleStatus.Released, "src/A.cs", 11, "Swallowed.", null);

        Assert.StartsWith(start, Core.Review.Reviewer.Comment(finding, null), StringComparison.Ordinal);
    }

    [Fact]
    public void Review_is_saved_and_loaded()
    {
        var folder = Path.Join(_temp.Root, "reviews");
        var result = new ReviewResult("https://devops.example.local/tfs/C/Demo/_git/app", 42, "t", "refs/heads/feature", Source, Target,
            "file:///x", null, ["DEMO-001"], [], [],
            [new ReviewFinding(1, "DEMO-001", "No silent catch", "L2", Severity.Major, RuleStatus.Draft, "src/A.cs", 11, "m", null)], 0.001m);

        ReviewStore.Save(folder, result);
        var loaded = ReviewStore.Load(folder, result.RepositoryUrl, 42);

        Assert.Equal(result.Findings[0], loaded.Findings[0]);
        Assert.Equal(Source, loaded.SourceCommit);
        Assert.Throws<InvalidOperationException>(() => ReviewStore.Load(folder, result.RepositoryUrl, 43));
    }
    [Fact]
    public void History_keeps_one_review_per_commit_and_the_latest_wins()
    {
        var folder = Path.Join(_temp.Root, "reviews");
        var first = new ReviewResult("https://devops.example.local/tfs/C/Demo/_git/app", 5, "t", "refs/heads/feature", "aaa111", Target,
            "file:///x", null, ["DEMO-001"], [], [],
            [new ReviewFinding(1, "DEMO-001", "No silent catch", "L2", Severity.Major, RuleStatus.Released, "src/A.cs", 11, "m", null)], 0m);
        ReviewStore.Save(folder, first);
        ReviewStore.Save(folder, first with { SourceCommit = "bbb222", Findings = [] });
        ReviewStore.Save(folder, first with { SourceCommit = "bbb222", Title = "again" });

        var history = ReviewStore.History(folder, first.RepositoryUrl, 5);

        Assert.Equal(new[] { "aaa111", "bbb222" }, history.Select(h => h.SourceCommit));
        Assert.Equal("again", history[^1].Title);
        Assert.Equal("again", ReviewStore.Load(folder, first.RepositoryUrl, 5).Title);
        Assert.Empty(ReviewStore.History(folder, first.RepositoryUrl, 6));
    }

    [Fact]
    public void History_counts_a_review_saved_before_the_history_existed()
    {
        var folder = Path.Join(_temp.Root, "reviews");
        var result = new ReviewResult("https://devops.example.local/tfs/C/Demo/_git/app", 8, "t", "refs/heads/feature", Source, Target,
            "file:///x", null, ["DEMO-001"], [], [], [], 0m);
        ReviewStore.Save(folder, result);
        Directory.Delete(ReviewStore.HistoryFolderOf(folder, result.RepositoryUrl, 8), recursive: true);

        Assert.Equal(Source, Assert.Single(ReviewStore.History(folder, result.RepositoryUrl, 8)).SourceCommit);
    }

    [Fact]
    public void History_keeps_at_most_the_limit()
    {
        var folder = Path.Join(_temp.Root, "reviews");
        var result = new ReviewResult("https://devops.example.local/tfs/C/Demo/_git/app", 9, "t", "refs/heads/feature", Source, Target,
            "file:///x", null, ["DEMO-001"], [], [], [], 0m);
        for (var i = 0; i < ReviewStore.HistoryLimit + 3; i++)
        {
            ReviewStore.Save(folder, result with { SourceCommit = "c" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) });
        }

        Assert.Equal(ReviewStore.HistoryLimit, Directory.GetFiles(ReviewStore.HistoryFolderOf(folder, result.RepositoryUrl, 9), "*.json").Length);
    }
}
