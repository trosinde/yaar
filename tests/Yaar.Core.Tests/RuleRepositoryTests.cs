using Yaar.Core.Cache;

namespace Yaar.Core.Tests;

public sealed class RuleRepositoryTests : IDisposable
{
    private readonly TempRoot _temp = new();
    private readonly GitRunner _git = new();
    private readonly RuleRepository _rules;
    private readonly string _source;

    public RuleRepositoryTests()
    {
        _rules = new RuleRepository(_git);
        _source = Path.Join(_temp.Root, "source");
        Directory.CreateDirectory(_source);
        _git.Check(_source, "init", "--quiet", "-b", "main");
        _git.Check(_source, "config", "user.name", "YAAR Test");
        _git.Check(_source, "config", "user.email", "test@example.local");
        _git.Check(_source, "config", "commit.gpgsign", "false");
        Commit("rules v1");
        _git.Check(_source, "branch", "develop");
    }

    public void Dispose() => _temp.Dispose();

    private string Url => new Uri(_source).AbsoluteUri;

    private void Commit(string text)
    {
        File.WriteAllText(Path.Join(_source, "README.md"), text);
        _git.Check(_source, "add", "--all");
        _git.Check(_source, "commit", "--quiet", "-m", text);
    }

    [Fact]
    public void Remote_branches_and_default_branch_are_listed()
    {
        var (defaultBranch, branches) = _rules.RemoteBranches(Url);

        Assert.Equal("main", defaultBranch);
        Assert.Equal(new[] { "develop", "main" }, branches);
    }

    [Fact]
    public void Missing_remote_is_reported()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _rules.RemoteBranches(new Uri(Path.Join(_temp.Root, "nothing")).AbsoluteUri));

        Assert.StartsWith("no access to the rule repository", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Clone_on_a_branch_then_reuse()
    {
        var folder = Path.Join(_temp.Root, "work");

        Assert.Equal("cloned", _rules.CloneOrReuse(Url, "develop", folder));
        Assert.Equal("develop", _rules.CurrentBranch(folder));
        Assert.Equal("reused", _rules.CloneOrReuse(Url, "main", folder));
        Assert.Equal("main", _rules.CurrentBranch(folder));
    }

    [Fact]
    public void Folder_of_another_repository_is_refused()
    {
        var folder = Path.Join(_temp.Root, "other");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Join(folder, "x.txt"), "x");

        Assert.Throws<InvalidOperationException>(() => _rules.CloneOrReuse(Url, "main", folder));
    }

    [Fact]
    public void Wrong_branch_stops_with_the_checkout_hint()
    {
        var folder = Path.Join(_temp.Root, "work");
        _rules.CloneOrReuse(Url, "develop", folder);

        var error = Assert.Throws<InvalidOperationException>(() => _rules.EnsureBranch(folder, "main"));

        Assert.Equal("rule folder is on 'develop', project expects 'main': git checkout main", error.Message);
        _rules.EnsureBranch(folder, "develop");
        _rules.EnsureBranch(Path.Join(_temp.Root, "not-git"), "main");
    }

    [Fact]
    public void Sync_fast_forwards_and_refuses_when_diverged()
    {
        var folder = Path.Join(_temp.Root, "work");
        _rules.CloneOrReuse(Url, "main", folder);
        _git.Check(folder, "config", "user.name", "YAAR Test");
        _git.Check(folder, "config", "user.email", "test@example.local");
        _git.Check(folder, "config", "commit.gpgsign", "false");
        Commit("rules v2");

        Assert.StartsWith("updated ", _rules.Sync(folder, "main"), StringComparison.Ordinal);
        Assert.StartsWith("up to date", _rules.Sync(folder, "main"), StringComparison.Ordinal);

        File.WriteAllText(Path.Join(folder, "local.txt"), "local");
        _git.Check(folder, "add", "--all");
        _git.Check(folder, "commit", "--quiet", "-m", "local");
        Commit("rules v3");
        Assert.Throws<InvalidOperationException>(() => _rules.Sync(folder, "main"));
    }

    [Fact]
    public void Sync_after_published_result_fast_forwards()
    {
        var folder = Path.Join(_temp.Root, "work");
        _rules.CloneOrReuse(Url, "main", folder);
        // The gym wrote a result and changed the rule locally; the same content came back through a pull request.
        Directory.CreateDirectory(Path.Join(folder, "evaluation", "results", "DEMO-001"));
        File.WriteAllText(Path.Join(folder, "evaluation", "results", "DEMO-001", "20261219-080000.json"), "{\"runs\":5}\n");
        File.WriteAllText(Path.Join(folder, "README.md"), "rules v1 released");
        File.WriteAllText(Path.Join(folder, "mine.txt"), "my own draft");
        Directory.CreateDirectory(Path.Join(_source, "evaluation", "results", "DEMO-001"));
        File.WriteAllText(Path.Join(_source, "evaluation", "results", "DEMO-001", "20261219-080000.json"), "{\"runs\":5}\n");
        Commit("rules v1 released");

        Assert.StartsWith("updated ", _rules.Sync(folder, "main"), StringComparison.Ordinal);
        Assert.Equal("rules v1 released", File.ReadAllText(Path.Join(folder, "README.md")));
        Assert.True(File.Exists(Path.Join(folder, "evaluation", "results", "DEMO-001", "20261219-080000.json")));
        Assert.Equal("my own draft", File.ReadAllText(Path.Join(folder, "mine.txt")));
    }

    [Fact]
    public void Sync_keeps_a_local_change_that_differs_and_stops()
    {
        var folder = Path.Join(_temp.Root, "work");
        _rules.CloneOrReuse(Url, "main", folder);
        File.WriteAllText(Path.Join(folder, "README.md"), "my edit");
        Commit("rules v2");

        Assert.Throws<InvalidOperationException>(() => _rules.Sync(folder, "main"));
        Assert.Equal("my edit", File.ReadAllText(Path.Join(folder, "README.md")));
    }

    private string CloneOnDevelop(string name)
    {
        var folder = Path.Join(_temp.Root, name);
        _rules.CloneOrReuse(Url, "develop", folder);
        _git.Check(folder, "config", "user.name", "YAAR Test");
        _git.Check(folder, "config", "user.email", "test@example.local");
        _git.Check(folder, "config", "commit.gpgsign", "false");
        return folder;
    }

    private void CommitIn(string folder, string file, string text)
    {
        File.WriteAllText(Path.Join(folder, file), text);
        _git.Check(folder, "add", "--all");
        _git.Check(folder, "commit", "--quiet", "-m", text);
    }

    [Fact]
    public void State_counts_local_and_server_commits()
    {
        var mine = CloneOnDevelop("mine");
        var other = CloneOnDevelop("other");
        CommitIn(other, "b.md", "from other");
        _rules.Push(other, "develop");
        CommitIn(mine, "a.md", "from me");

        var before = _rules.State(mine, "develop", fetch: false)!;
        var after = _rules.State(mine, "develop", fetch: true)!;

        Assert.Equal(("develop", 1, 0), (before.Branch, before.Ahead, before.Behind));
        Assert.Equal((1, 1), (after.Ahead, after.Behind));
        Assert.False(after.Dirty);
        Assert.Null(after.FetchProblem);
        Assert.Null(_rules.State(_temp.Root, "develop", fetch: false));
    }

    [Fact]
    public void Push_is_a_fast_forward_only()
    {
        var mine = CloneOnDevelop("mine");
        var other = CloneOnDevelop("other");
        CommitIn(other, "b.md", "from other");
        Assert.StartsWith("pushed ", _rules.Push(other, "develop"), StringComparison.Ordinal);
        CommitIn(mine, "a.md", "from me");

        var error = Assert.Throws<InvalidOperationException>(() => _rules.Push(mine, "develop"));

        Assert.StartsWith("push of 'develop' refused", error.Message, StringComparison.Ordinal);
        Assert.Equal("from other", _git.Check(_source, "log", "-1", "--format=%s", "develop"));
    }

    [Fact]
    public void A_push_problem_names_the_reason_and_not_the_warning_before_it()
    {
        const string Error = "warning: ----------------- SECURITY WARNING ----------------\n"
            + "warning: connection is not using a post-quantum key exchange algorithm.\n"
            + "To ssh://example/rules\n"
            + " ! [rejected]        HEAD -> develop (non-fast-forward)\n"
            + "error: failed to push some refs to 'ssh://example/rules'\n";

        Assert.Equal("! [rejected]        HEAD -> develop (non-fast-forward)", RuleRepository.PushProblem(Error, ""));
        Assert.Equal("To ssh://example/rules", RuleRepository.PushProblem("warning: a\nTo ssh://example/rules", ""));
    }

    [Fact]
    public void History_lists_the_commits_of_one_file()
    {
        var mine = CloneOnDevelop("mine");
        CommitIn(mine, "rule.md", "first");
        CommitIn(mine, "other.md", "unrelated");
        CommitIn(mine, "rule.md", "second");

        var history = _rules.History(mine, "rule.md", 10);

        Assert.Equal(new[] { "second", "first" }, history.Select(c => c.Subject));
        Assert.Equal("YAAR Test", history[0].Author);
    }
}
