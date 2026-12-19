using System.Text.Json.Nodes;
using Yade.Core;

namespace Yade.Application.Tests;

/// <summary>Posting per author and the automatic run (change add-manager-automation).</summary>
public sealed class AutomationServiceTests : IDisposable
{
    private readonly ReviewFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private string Posting => Path.Join(_fixture.Root, PostingStore.FileName);

    private AutomationService Service() => new(_fixture.Environment());

    [Fact]
    public void Posting_policy_defaults_to_ask_and_round_trips()
    {
        Assert.Equal(PostingRule.Ask, PostingStore.Load(Posting).For("Anyone"));

        var policy = new PostingPolicy(PostingRule.Block).With("Demo Author", PostingRule.Allow)
            .Posted("Demo Author", 42, new DateTimeOffset(2026, 12, 18, 7, 12, 0, TimeSpan.Zero));
        PostingStore.Save(Posting, policy);
        var loaded = PostingStore.Load(Posting);

        Assert.Equal((PostingRule.Allow, PostingRule.Block), (loaded.For("Demo Author"), loaded.For("Anyone")));
        Assert.Equal(42, loaded.LastPosts!["Demo Author"].PullRequest);
        Assert.Equal(PostingRule.Block, loaded.Without("Demo Author").For("Demo Author"));
        Assert.Contains("\"Allow\"", File.ReadAllText(Posting), StringComparison.Ordinal);
    }

    [Fact]
    public void Allow_posts_released_findings_and_observe_findings_wait()
    {
        PostingStore.Save(Posting, new PostingPolicy().With("Demo Author", PostingRule.Allow));

        var result = Service().Run(_fixture.Project, Posting, new AutomationOptions(), cancel: TestContext.Current.CancellationToken);

        Assert.Equal(1, result.Reviewed);
        Assert.Equal(1, result.Posted);
        Assert.Equal(1, result.Waiting);
        Assert.Equal(1, result.NewSevere);
        Assert.Contains(_fixture.Azure.Requests, r => r.Method == HttpMethod.Post && r.Path.EndsWith("/threads", StringComparison.Ordinal));
        using var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);
        var waiting = Assert.Single(workflow.Queue([42]));
        Assert.Equal(RuleStatus.Observe, waiting.Finding.Status);
        Assert.Equal(42, PostingStore.Load(Posting).LastPosts!["Demo Author"].PullRequest);
        Assert.Contains("\"Post\"", File.ReadAllText(TriageStore.PathOf(workflow.Reviews, ReviewFixture.Repo, 42)), StringComparison.Ordinal);
    }

    [Fact]
    public void Ask_by_default_and_block_records_a_skip()
    {
        var asked = Service().Run(_fixture.Project, Posting, new AutomationOptions(), cancel: TestContext.Current.CancellationToken);
        Assert.Equal((0, 2), (asked.Posted, asked.Waiting));
        Assert.DoesNotContain(_fixture.Azure.Requests, r => r.Method == HttpMethod.Post);

        PostingStore.Save(Posting, new PostingPolicy(PostingRule.Block));
        var blocked = Service().Run(_fixture.Project, Posting, new AutomationOptions(), cancel: TestContext.Current.CancellationToken);

        Assert.Equal(1, blocked.Skipped);
        Assert.Equal((0, 1, 1), (blocked.Posted, blocked.Blocked, blocked.Waiting));
        Assert.Equal(0, blocked.NewSevere);
        Assert.DoesNotContain(_fixture.Azure.Requests, r => r.Method == HttpMethod.Post);
    }

    [Fact]
    public void Budget_leaves_the_next_pull_request_for_the_next_run()
    {
        _fixture.Azure.Second = true;
        var models = JsonNode.Parse(File.ReadAllText(_fixture.Models))!.AsObject();
        models["prices"] = new JsonObject
        {
            ["gpt-4.1-mini"] = new JsonObject { ["inputPerMillion"] = 1000, ["outputPerMillion"] = 1000 },
            ["gpt-4.1"] = new JsonObject { ["inputPerMillion"] = 1000, ["outputPerMillion"] = 1000 },
        };
        File.WriteAllText(_fixture.Models, models.ToJsonString());

        var result = Service().Run(_fixture.Project, Posting, new AutomationOptions(Budget: 0.5m), cancel: TestContext.Current.CancellationToken);

        Assert.Equal(42, Assert.Single(result.Lines).PullRequest);
        Assert.Equal(new[] { 43 }, result.Left);
        Assert.True(result.CostUsd >= 0.5m);
        Assert.Contains("1 left (budget)", result.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_pushes_usage_once_and_a_run_without_review_pushes_nothing()
    {
        var bare = _fixture.RulesWithRemote();

        var first = Service().Run(_fixture.Project, Posting, new AutomationOptions(), cancel: TestContext.Current.CancellationToken);
        var second = Service().Run(_fixture.Project, Posting, new AutomationOptions(), cancel: TestContext.Current.CancellationToken);

        Assert.Equal(new UsagePush(1, null), first.Usage);
        Assert.Null(second.Usage);
        var files = new Yade.Core.Cache.GitRunner().Check(bare, "ls-tree", "-r", "--name-only", "yade-stats");
        Assert.Single(files.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void Released_only_runs_no_observe_rule()
    {
        var result = Service().Run(_fixture.Project, Posting, new AutomationOptions(Status: RuleStatus.Released), cancel: TestContext.Current.CancellationToken);

        Assert.Equal(1, result.Waiting);
        using var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);
        Assert.Equal(RuleStatus.Released, Assert.Single(workflow.Queue([42])).Finding.Status);
    }
}
