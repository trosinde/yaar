using Yade.Core.Cache;
using Yade.Core.Gym;
using Yade.Core.Models;
using Yade.Core.Review;

namespace Yade.Core.Tests;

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
        _git.Check(_source, "config", "user.name", "YADE Test");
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
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YADE_API_KEY",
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
        Assert.Equal("Log it.", finding.Fix);
        Assert.Equal(Target, result.BaseCommit);
        Assert.Empty(result.Errors);
        Assert.Equal("[1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.", Core.Review.Reviewer.Line(finding));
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
    public void Active_rules_are_observe_and_released_and_enabled()
    {
        var rules = RuleLoader.Load(Repo.Demo()).Rules;

        Assert.Equal(new[] { "DEMO-003", "DEMO-004" }, Core.Review.Reviewer.Select(rules, null, null).Select(r => r.Id));
        Assert.Equal(new[] { "DEMO-003" }, Core.Review.Reviewer.Select(rules, null, "resources").Select(r => r.Id));
        Assert.Throws<InvalidOperationException>(() => Core.Review.Reviewer.Select(rules, "DEMO-005", null));
    }

    [Fact]
    public void Comment_names_severity_level_rule_and_fix()
    {
        var finding = new ReviewFinding(1, "DEMO-001", "No silent catch", "L2", Severity.Major, RuleStatus.Observe, "src/A.cs", 11, "Swallowed.", "Log it.");

        Assert.Equal(
            "**[major | L2] DEMO-001 No silent catch**\n\nSwallowed.\n\n**Fix:** Log it.\n\n_YADE · rule DEMO-001 at 0123456789ab_",
            Core.Review.Reviewer.Comment(finding, "0123456789abcdef"));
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
}
