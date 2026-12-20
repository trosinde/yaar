using System.Net;
using System.Text;
using Yaar.Core;
using Yaar.Core.Cache;

namespace Yaar.Application.Tests;

/// <summary>The rule folder of YAAR Web never gets stuck (change fix-web-rule-publish): its own releases stay on top of the newest
/// rules, reach the branch through a pull request as in the manager, and a conflict has a way out.</summary>
public sealed class WebRulePublishTests : IDisposable
{
    private const string RulesUrl = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/rules";
    private const string RuleFile = "rules/code/no-silent-catch.md";

    private readonly ReviewFixture _fixture = new();
    private readonly GitRunner _git = new();
    private readonly string _bare;

    public WebRulePublishTests() => _bare = _fixture.RulesWithRemote();

    public void Dispose() => _fixture.Dispose();

    private string Folder => Path.Join(_fixture.Root, "web", "demo");

    private string WebRules => Path.Join(Folder, "rules");

    private ProjectWorkspace Workspace(string rules, HttpMessageHandler? handler = null) => new(
        new WorkspaceSettings("demo", Folder, [ReviewFixture.Repo], rules, "main", new Uri("https://llm.example.local"), "", "project-key"), handler)
    {
        PublishWait = TimeSpan.Zero,
    };

    /// <summary>Somebody else changes the rule branch, as the manager does with its pull requests.</summary>
    private void OthersPush(string file, Func<string, string> change)
    {
        var path = Path.Join(_fixture.Rules, file);
        _git.Check(_fixture.Rules, "pull", "--quiet", "--ff-only", "origin", "main");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, change(File.Exists(path) ? File.ReadAllText(path) : ""));
        _git.Check(_fixture.Rules, "add", "--all");
        _git.Check(_fixture.Rules, "commit", "--quiet", "-m", "others");
        _git.Check(_fixture.Rules, "push", "--quiet", "origin", "HEAD:refs/heads/main");
    }

    /// <summary>A release of this server: the status line of the rule, committed as "gym release" does.</summary>
    private void Release(string from, string to)
    {
        var path = Path.Join(WebRules, RuleFile);
        File.WriteAllText(path, File.ReadAllText(path).Replace("status: " + from, "status: " + to, StringComparison.Ordinal));
        _git.Check(WebRules, "-c", "user.name=YAAR Web", "-c", "user.email=yaar-web@localhost", "-c", "commit.gpgsign=false", "commit", "--quiet", "-am", "Release DEMO-001 as " + to);
    }

    private string OnBranch(string file) => _git.Check(_bare, "show", "main:" + file);

    /// <summary>A clone whose address is one of Azure DevOps, while git reaches the local bare repository.</summary>
    private void CloneAsAzureDevOps()
    {
        _git.Check(null, "clone", "--quiet", "--branch", "main", new Uri(_bare).AbsoluteUri, WebRules);
        _git.Check(WebRules, "remote", "set-url", "origin", RulesUrl);
        _git.Check(WebRules, "config", "url." + new Uri(_bare).AbsoluteUri + ".insteadOf", RulesUrl);
    }

    [Fact]
    public void A_release_that_waits_does_not_block_new_rules()
    {
        var workspace = Workspace(new Uri(_bare).AbsoluteUri);
        workspace.SyncRules();
        Release("draft", "observe");
        OthersPush("evaluation/results/DEMO-003/20261220-070000.json", _ => "{}");

        Assert.StartsWith("updated ", workspace.SyncRules(), StringComparison.Ordinal);

        Assert.True(File.Exists(Path.Join(WebRules, "evaluation", "results", "DEMO-003", "20261220-070000.json")));
        Assert.Contains("status: observe", File.ReadAllText(Path.Join(WebRules, RuleFile)), StringComparison.Ordinal);
        Assert.Equal((1, 0), (workspace.RulesState()!.Ahead, workspace.RulesState()!.Behind));
    }

    /// <summary>Change change-web-jobs: the page shows what the server has and asks nobody; a job asks.</summary>
    [Fact]
    public void The_state_changes_only_when_a_job_asked_the_server()
    {
        var workspace = Workspace(new Uri(_bare).AbsoluteUri);
        Assert.False(workspace.HasRules);
        Assert.Null(workspace.RulesFetched);
        workspace.FetchRules();
        Assert.True(workspace.HasRules);
        Assert.NotNull(workspace.RulesFetched);
        OthersPush("evaluation/other.md", _ => "others\n");

        Assert.Equal(0, workspace.RulesState()!.Behind);
        workspace.FetchRules();

        Assert.Equal(1, workspace.RulesState()!.Behind);
        Assert.False(File.Exists(Path.Join(WebRules, "evaluation", "other.md")));
    }

    [Fact]
    public void Push_after_somebody_else_pushed_goes_through()
    {
        var workspace = Workspace(new Uri(_bare).AbsoluteUri);
        workspace.SyncRules();
        Release("draft", "observe");
        File.WriteAllText(Path.Join(WebRules, "evaluation", "note.md"), "a case of this server\n");
        OthersPush("evaluation/other.md", _ => "others\n");

        var published = workspace.Push("admin");

        Assert.StartsWith("Pushed: ", published.Text, StringComparison.Ordinal);
        Assert.True(published.Done);
        Assert.Contains("status: observe", OnBranch(RuleFile), StringComparison.Ordinal);
        Assert.Equal("a case of this server", OnBranch("evaluation/note.md"));
        Assert.Equal("others", OnBranch("evaluation/other.md"));
        Assert.Equal((0, 0), (workspace.RulesState()!.Ahead, workspace.RulesState()!.Behind));
        Assert.StartsWith("Nothing to push", workspace.Push("admin").Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_conflict_changes_nothing_and_the_rule_branch_can_be_taken()
    {
        var workspace = Workspace(new Uri(_bare).AbsoluteUri);
        workspace.SyncRules();
        Release("draft", "observe");
        OthersPush(RuleFile, t => t.Replace("status: draft", "status: deprecated", StringComparison.Ordinal));

        var conflict = Assert.Throws<RuleConflictException>(() => workspace.Push("admin"));

        Assert.Equal("the rule folder and the branch 'main' changed the same place: " + RuleFile, conflict.Message);
        Assert.Equal("main", _git.Check(WebRules, "rev-parse", "--abbrev-ref", "HEAD"));
        Assert.Contains("status: observe", File.ReadAllText(Path.Join(WebRules, RuleFile)), StringComparison.Ordinal);

        var kept = workspace.TakeRulesBranch();

        Assert.StartsWith("yaar-kept/", kept, StringComparison.Ordinal);
        Assert.Contains("status: deprecated", File.ReadAllText(Path.Join(WebRules, RuleFile)), StringComparison.Ordinal);
        Assert.Contains("status: observe", _git.Check(WebRules, "show", kept + ":" + RuleFile), StringComparison.Ordinal);
        Assert.StartsWith("up to date", workspace.SyncRules(), StringComparison.Ordinal);
    }

    [Fact]
    public void Reviews_go_on_with_the_rules_of_the_server_during_a_conflict_and_say_so()
    {
        using var routing = new ReviewFixture.Routing(_fixture.Azure);
        var workspace = Workspace(new Uri(_bare).AbsoluteUri, routing);
        workspace.SyncRules();
        Release("draft", "observe");
        OthersPush(RuleFile, t => t.Replace("status: draft", "status: deprecated", StringComparison.Ordinal));

        var review = workspace.Review(ReviewFixture.Repo, 42, "test", cancel: TestContext.Current.CancellationToken);

        Assert.NotEmpty(review.Result.Rules);
        Assert.Contains(review.Result.Errors, e => e.StartsWith("Reviewed with older rules, because the rule folder and the branch 'main' changed the same place", StringComparison.Ordinal));
    }

    [Fact]
    public void In_azure_devops_the_changes_go_through_a_pull_request()
    {
        CloneAsAzureDevOps();
        using var host = new CompletingHost(_git, _bare);
        var workspace = Workspace(RulesUrl, host);
        Release("draft", "observe");

        var published = workspace.Push("admin");

        Assert.Equal("Pushed: Changes published to main (pull request 418).", published.Text);
        Assert.Contains("status: observe", OnBranch(RuleFile), StringComparison.Ordinal);
        Assert.Equal((0, 0), (workspace.RulesState()!.Ahead, workspace.RulesState()!.Behind));
    }

    [Fact]
    public void A_pull_request_that_waits_is_not_opened_twice_and_later_work_stays()
    {
        CloneAsAzureDevOps();
        using var host = new CompletingHost(_git, _bare) { Waiting = true };
        var workspace = Workspace(RulesUrl, host);
        Release("draft", "observe");

        var first = workspace.Push("admin");
        Assert.Equal((false, "Pull request 418 into main is open and completes by itself."), (first.Done, first.Text));
        Release("observe", "released");
        Assert.StartsWith("Pull request 418 of this server is still open", workspace.Push("admin").Text, StringComparison.Ordinal);
        Assert.Equal(1, host.Opened);

        // The pull request completes; the second release touched the same line and is no conflict.
        host.Complete();
        Assert.StartsWith("updated ", workspace.SyncRules(), StringComparison.Ordinal);
        Assert.Contains("status: released", File.ReadAllText(Path.Join(WebRules, RuleFile)), StringComparison.Ordinal);
        Assert.Equal((1, 0), (workspace.RulesState()!.Ahead, workspace.RulesState()!.Behind));

        host.Waiting = false;
        Assert.True(workspace.Push("admin").Done);
        Assert.Contains("status: released", OnBranch(RuleFile), StringComparison.Ordinal);
    }

    /// <summary>Azure DevOps for the rule repository: a pull request that completes puts its branch on <c>main</c>.</summary>
    private sealed class CompletingHost(GitRunner git, string bare) : HttpMessageHandler
    {
        private string? _branch;

        public bool Waiting { get; set; }

        public int Opened { get; private set; }

        public void Complete()
        {
            if (_branch is { } branch)
            {
                git.Check(bare, "update-ref", "refs/heads/main", "refs/heads/" + branch);
                _branch = null;
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            string json;
            if (request.Method == HttpMethod.Post && path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase))
            {
                Opened++;
                var body = System.Text.Json.Nodes.JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
                _branch = body["sourceRefName"]!.GetValue<string>()["refs/heads/".Length..];
                if (!Waiting)
                {
                    Complete();
                }

                json = """{"pullRequestId":418,"status":"active","createdBy":{"id":"user-1","displayName":"svc-yaar"}}""";
            }
            else
            {
                json = "{\"pullRequestId\":418,\"status\":\"" + (_branch is null ? "completed" : "active") + "\"}";
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    /// <summary>Change share-web-decisions: the branch <c>yaar-stats</c> joins the decisions of YAAR Web and of the managers.</summary>
    [Fact]
    public void Decisions_of_the_server_and_of_a_manager_meet_on_the_branch()
    {
        var web = Workspace(new Uri(_bare).AbsoluteUri);
        web.SyncRules();
        var byVera = new TriageEntry(new string('a', 40), "DEMO-001", "src/Demo/OrderWorker.cs", 11, TriageDecision.Skip, "Generated code", DateTimeOffset.UtcNow,
            "vera", null, TriageRecord.NewId());
        var manager = new TriageSharing(new YaarEnvironment(_ => null), _fixture.Rules, Path.Join(_fixture.Root, "manager-stats"));
        var remote = manager.Remote()!;
        var byCarla = byVera with { RuleId = "DEMO-003", Decision = TriageDecision.Wrong, By = "Carla Reviewer", Id = TriageRecord.NewId() };
        manager.Push(remote, [TriageRecord.From(ReviewFixture.Repo, 42, byCarla)]);

        Assert.True(web.SyncDecisions(ReviewFixture.Repo, [(42, byVera)]));

        Assert.Equal(new[] { "Carla Reviewer", "vera" }, web.TeamDecisions(ReviewFixture.Repo, 42).Select(d => d.By).Order(StringComparer.Ordinal));
        Assert.Equal(new[] { "Carla Reviewer", "vera" }, manager.Read(remote, ReviewFixture.Repo).Select(d => d.By).Order(StringComparer.Ordinal));
        Assert.Single(TriageMatch.Merge([byVera], web.TeamDecisions(ReviewFixture.Repo, 42)), d => d.By == "vera");
    }

    [Fact]
    public void Decisions_stay_on_the_server_when_the_rules_say_so()
    {
        OthersPush("yaar.json", text => text.Length > 0 && text.TrimEnd().EndsWith('}') ? text.TrimEnd()[..^1] + ", \"triage\": { \"shared\": false } }" : "{ \"triage\": { \"shared\": false } }");
        var web = Workspace(new Uri(_bare).AbsoluteUri);
        web.SyncRules();

        Assert.False(web.SyncDecisions(ReviewFixture.Repo, []));
        Assert.Empty(web.TeamDecisions(ReviewFixture.Repo, 42));
    }
}
