using Yade.Core.Cache;
using Yade.Core.Stats;

namespace Yade.Core.Tests;

/// <summary>Created and released dates of all rules from two git commands (change polish-manager-second-test).</summary>
public sealed class RuleHistoryTests : IDisposable
{
    private readonly TempRoot _temp = new();
    private readonly List<IReadOnlyList<string>> _commands = [];
    private readonly GitRunner _git;

    public RuleHistoryTests()
    {
        _git = new GitRunner(_commands.Add);
        _git.Check(_temp.Root, "init", "--quiet", "-b", "main");
        _git.Check(_temp.Root, "config", "user.name", "YADE Test");
        _git.Check(_temp.Root, "config", "user.email", "test@example.local");
        _git.Check(_temp.Root, "config", "commit.gpgsign", "false");
    }

    public void Dispose() => _temp.Dispose();

    private void Commit(string date)
    {
        _git.Check(_temp.Root, "add", "--all");
        _git.Check(_temp.Root, "commit", "--quiet", "--date", date, "-m", "synthetic");
    }

    [Fact]
    public void First_commit_and_first_release_of_every_rule()
    {
        _temp.With("rules/code/one.md", "id: ONE\nstatus: draft\n").With("rules/code/zwei-ü.md", "id: TWO\nstatus: released\n").With("README.md", "status: released\n");
        Commit("2026-03-01T08:00:00+00:00");
        _temp.With("rules/code/one.md", "id: ONE\nstatus: released\n").With("rules/new/three.md", "id: THREE\nstatus: draft\n");
        Commit("2026-04-02T08:00:00+00:00");
        _temp.With("rules/code/one.md", "id: ONE\nstatus: released\ntext\n");
        Commit("2026-05-03T08:00:00+00:00");
        _commands.Clear();

        var history = RuleHistory.Read(_git, _temp.Root, "main");

        Assert.Equal(2, _commands.Count);
        Assert.Equal(new[] { "rules/code/one.md", "rules/code/zwei-ü.md", "rules/new/three.md" }, history.Keys.Order(StringComparer.Ordinal));
        Assert.Equal((Day(3, 1), Day(4, 2)), history["rules/code/one.md"]);
        Assert.Equal((Day(3, 1), Day(3, 1)), history["rules/code/zwei-ü.md"]);
        Assert.Equal((Day(4, 2), null), history["rules/new/three.md"]);
    }

    [Fact]
    public void Moved_rule_counts_from_its_new_place_and_an_unknown_branch_is_empty()
    {
        _temp.With("rules/code/one.md", "id: ONE\nstatus: draft\nmany\nlines\nto\nmove\n");
        Commit("2026-03-01T08:00:00+00:00");
        Directory.CreateDirectory(Path.Join(_temp.Root, "rules", "api"));
        _git.Check(_temp.Root, "mv", "rules/code/one.md", "rules/api/one.md");
        Commit("2026-04-02T08:00:00+00:00");

        Assert.Equal((Day(4, 2), null), RuleHistory.Read(_git, _temp.Root, "main")["rules/api/one.md"]);
        Assert.Empty(RuleHistory.Read(_git, _temp.Root, "refs/remotes/origin/none"));
    }

    private static DateTimeOffset? Day(int month, int day) => new DateTimeOffset(2026, month, day, 8, 0, 0, TimeSpan.Zero);
}
