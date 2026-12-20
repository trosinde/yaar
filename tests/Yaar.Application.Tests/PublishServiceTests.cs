using System.Globalization;
using Yaar.Core;
using Yaar.Core.Cache;

namespace Yaar.Application.Tests;

/// <summary>Gym results and releases through a pull request that completes by itself (change add-direct-push).</summary>
public sealed class PublishServiceTests : IDisposable
{
    private const string Repository = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/rules";
    private const string Result = "evaluation/results/DEMO-001/20261219-080000.json";
    private readonly string _root = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly GitRunner _git = new();
    private readonly string _bare;
    private readonly string _rules;
    private readonly FakePullRequestHost _azure = new();

    public PublishServiceTests()
    {
        _bare = Path.Join(_root, "rules.git");
        _git.Check(null, "init", "--quiet", "--bare", "-b", "main", _bare);
        _rules = Path.Join(_root, "rules");
        _git.Check(null, "clone", "--quiet", _bare, _rules);
        _git.Check(_rules, "config", "user.name", "YAAR Test");
        _git.Check(_rules, "config", "user.email", "test@example.local");
        _git.Check(_rules, "config", "commit.gpgsign", "false");
        File.WriteAllText(Path.Join(_rules, "rule.md"), "rule\n");
        _git.Check(_rules, "add", "--all");
        _git.Check(_rules, "commit", "--quiet", "-m", "rules");
        _git.Check(_rules, "push", "--quiet", "origin", "HEAD:refs/heads/main");
        _git.Check(_rules, "remote", "set-url", "origin", new Uri(_bare).AbsoluteUri);
        Directory.CreateDirectory(Path.Join(_rules, "evaluation", "results", "DEMO-001"));
        File.WriteAllText(Path.Join(_rules, Result), "{\"runs\":5}\n");
    }

    public void Dispose()
    {
        _azure.Dispose();
        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    private Project Project => new("demo", "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app", _rules, "main", Repository, "main");

    private PublishService Service() => new(new YaarEnvironment(new Dictionary<string, string?>
    {
        ["YAAR_STATS"] = Path.Join(_root, "stats"),
        ["YAAR_AZDO_TOKEN"] = "synthetic-token",
    }.GetValueOrDefault, null, _azure))
    { Wait = TimeSpan.Zero };

    private string[] Branches() => _git.Check(_bare, "for-each-ref", "--format=%(refname:short)", "refs/heads/").Split('\n');

    [Fact]
    public void Results_go_through_a_pull_request_and_the_rule_folder_stays()
    {
        var outcome = Service().Publish(Project, PublishService.ResultFiles(_rules, ["DEMO-001"]), "yaar gym: DEMO-001", "Gym result",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal((418, true), (outcome.PullRequest, outcome.Completed));
        Assert.Null(outcome.Problem);
        Assert.Equal("Result published to main (pull request 418).", outcome.Text);
        Assert.Contains(Branches(), b => b.StartsWith("yaar-gym/", StringComparison.Ordinal));
        Assert.Contains(_azure.Requests, r => r.Method == HttpMethod.Patch && r.Body!.Contains("autoCompleteSetBy", StringComparison.Ordinal));
        Assert.Equal("?? evaluation/", _git.Check(_rules, "status", "--porcelain"));
        Assert.Empty(Service().Open(cancel: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Blocking_policy_is_named_and_pull_request_stays()
    {
        _azure.Status = "active";
        _azure.Blocking = ["Minimum number of reviewers"];

        var outcome = Service().Publish(Project, [Result], "yaar gym: DEMO-001", "Gym result", cancel: TestContext.Current.CancellationToken);

        Assert.False(outcome.Completed);
        Assert.Equal(new[] { "Minimum number of reviewers" }, outcome.Blocking);
        Assert.Contains("waits for: Minimum number of reviewers", outcome.Text, StringComparison.Ordinal);
        var open = Assert.Single(Service().Open(cancel: TestContext.Current.CancellationToken));
        Assert.Equal((418, Repository), (open.Id, open.Repository));

        _azure.Status = "completed";
        Assert.Empty(Service().Open(cancel: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Refused_push_keeps_results_local_and_nothing_new_needs_no_pull_request()
    {
        _git.Check(_rules, "remote", "set-url", "origin", new Uri(Path.Join(_root, "missing.git")).AbsoluteUri);
        var refused = Service().Publish(Project, [Result], "yaar gym: DEMO-001", "Gym result", cancel: TestContext.Current.CancellationToken);
        Assert.StartsWith("Results stay local: ", refused.Text, StringComparison.Ordinal);
        Assert.Empty(_azure.Requests);

        _git.Check(_rules, "remote", "set-url", "origin", new Uri(_bare).AbsoluteUri);
        var nothing = Service().Publish(Project, ["rule.md"], "yaar gym: nothing", "", cancel: TestContext.Current.CancellationToken);
        Assert.Equal("Results already on main.", nothing.Text);
        Assert.Empty(_azure.Requests);
    }

    [Fact]
    public void Rule_folder_without_remote_has_nowhere_to_publish()
    {
        _git.Check(_rules, "remote", "remove", "origin");

        var outcome = Service().Publish(Project, [Result], "yaar gym: DEMO-001", "", cancel: TestContext.Current.CancellationToken);

        Assert.True(outcome.NoRemote);
        Assert.False(Service().HasRemote(_rules));
    }
}
