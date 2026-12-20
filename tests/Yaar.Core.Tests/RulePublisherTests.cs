using Yaar.Core.Cache;
using Yaar.Core.Gym;

namespace Yaar.Core.Tests;

/// <summary>Gym results go to a branch of their own from a clone of its own (change add-direct-push, design D2).</summary>
public sealed class RulePublisherTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 8, 0, 0, TimeSpan.Zero);
    private readonly TempRoot _temp = new();
    private readonly GitRunner _git = new();
    private readonly string _bare;
    private readonly string _rules;

    public RulePublisherTests()
    {
        _bare = Path.Join(_temp.Root, "rules.git");
        _git.Check(null, "init", "--quiet", "--bare", "-b", "main", _bare);
        _rules = Path.Join(_temp.Root, "rules");
        _git.Check(null, "clone", "--quiet", _bare, _rules);
        _git.Check(_rules, "config", "user.name", "YAAR Test");
        _git.Check(_rules, "config", "user.email", "test@example.local");
        _git.Check(_rules, "config", "commit.gpgsign", "false");
        File.WriteAllText(Path.Join(_rules, "rule.md"), "rule v1\n");
        _git.Check(_rules, "add", "--all");
        _git.Check(_rules, "commit", "--quiet", "-m", "rules");
        _git.Check(_rules, "push", "--quiet", "origin", "HEAD:refs/heads/main");
    }

    public void Dispose() => _temp.Dispose();

    private string Url => new Uri(_bare).AbsoluteUri;

    private RulePublisher Publisher() => new(_git, Path.Join(_temp.Root, "stats"));

    private const string Result = "evaluation/results/DEMO-001/20261219-080000.json";

    [Fact]
    public void Results_go_on_a_new_branch_and_the_rule_folder_stays()
    {
        // An unpushed commit and an uncommitted edit of the user stay where they are.
        File.WriteAllText(Path.Join(_rules, "draft.md"), "draft\n");
        _git.Check(_rules, "add", "--all");
        _git.Check(_rules, "commit", "--quiet", "-m", "my draft");
        File.WriteAllText(Path.Join(_rules, "rule.md"), "rule v2, not committed\n");
        Directory.CreateDirectory(Path.Join(_rules, "evaluation", "results", "DEMO-001"));
        File.WriteAllText(Path.Join(_rules, Result), "{\"runs\":5}\n");
        var head = _git.Check(_rules, "rev-parse", "HEAD");

        var pushed = Publisher().Push(_rules, Url, "main", [Result, "evaluation/results/DEMO-001/missing.json"], "yaar gym: DEMO-001", Now);

        Assert.NotNull(pushed);
        Assert.StartsWith("yaar-gym/20261219-080000-", pushed.Branch, StringComparison.Ordinal);
        Assert.Equal(new[] { Result }, pushed.Files);
        var files = _git.Check(_bare, "ls-tree", "-r", "--name-only", pushed.Branch).Split('\n');
        Assert.Equal(new[] { Result, "rule.md" }, files.Order(StringComparer.Ordinal));
        Assert.Equal("rule v1", _git.Check(_bare, "show", pushed.Branch + ":rule.md"));
        Assert.Equal("yaar gym: DEMO-001", _git.Check(_bare, "log", "-1", "--format=%s", pushed.Branch));
        Assert.Equal(head, _git.Check(_rules, "rev-parse", "HEAD"));
        Assert.Equal("rule v2, not committed\n", File.ReadAllText(Path.Join(_rules, "rule.md")));
        Assert.DoesNotContain("draft.md", _git.Check(_bare, "ls-tree", "-r", "--name-only", "main"), StringComparison.Ordinal);
    }

    [Fact]
    public void Files_already_on_the_rule_branch_are_left_out()
    {
        Directory.CreateDirectory(Path.Join(_rules, "evaluation", "results", "DEMO-001"));
        File.WriteAllText(Path.Join(_rules, Result), "{\"runs\":5}\n");
        _git.Check(_rules, "add", "--all");
        _git.Check(_rules, "commit", "--quiet", "-m", "result");
        _git.Check(_rules, "push", "--quiet", "origin", "HEAD:refs/heads/main");

        Assert.Null(Publisher().Push(_rules, Url, "main", [Result], "yaar gym: DEMO-001", Now));
    }

    [Fact]
    public void Refused_push_keeps_results_local()
    {
        Directory.CreateDirectory(Path.Join(_rules, "evaluation", "results", "DEMO-001"));
        File.WriteAllText(Path.Join(_rules, Result), "{\"runs\":5}\n");
        var hooks = Path.Join(_bare, "hooks");
        File.WriteAllText(Path.Join(hooks, "pre-receive"), "#!/bin/sh\necho 'no rights to create branches' >&2\nexit 1\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Join(hooks, "pre-receive"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var error = Assert.Throws<InvalidOperationException>(() => Publisher().Push(_rules, Url, "main", [Result], "yaar gym: DEMO-001", Now));

        Assert.Contains("refused", error.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(_rules, Result)));
    }

    [Fact]
    public void A_path_outside_the_rule_folder_is_refused() =>
        Assert.Throws<ArgumentException>(() => Publisher().Push(_rules, Url, "main", ["../outside.json"], "x", Now));
}
