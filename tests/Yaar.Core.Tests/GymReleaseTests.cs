using Yaar.Core.Cache;
using Yaar.Core.Gym;

namespace Yaar.Core.Tests;

public sealed class GymReleaseTests : IDisposable
{
    private readonly TempRoot _root = new();
    private readonly GitRunner _git = new();

    public GymReleaseTests()
    {
        GymTestData.CopyDemo(_root.Root);
        _git.Check(_root.Root, "init", "--quiet", "-b", "main");
        _git.Check(_root.Root, "config", "user.name", "YAAR Test");
        _git.Check(_root.Root, "config", "user.email", "test@example.local");
        _git.Check(_root.Root, "config", "commit.gpgsign", "false");
        _git.Check(_root.Root, "add", "--all");
        _git.Check(_root.Root, "commit", "--quiet", "-m", "Demo rules");
    }

    public void Dispose() => _root.Dispose();

    private string RuleFile => File.ReadAllText(Path.Join(_root.Root, "rules", "code", "no-silent-catch.md"));

    [Fact]
    public void Release_as_observe_writes_the_rule_and_commits_rule_and_result()
    {
        var result = GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 5, model: "model-b"));

        var outcome = new GymRelease(_git).Release(_root.Root, "DEMO-001", RuleStatus.Observe, null, "L3", Severity.Critical, commit: true);

        Assert.True(outcome.Committed);
        Assert.Equal("Release DEMO-001 as observe with model-b (gate 1 5/5, gate 2 0 false positives)", outcome.Message);
        Assert.Contains("status: observe\n", RuleFile, StringComparison.Ordinal);
        Assert.Contains("model: model-b\n", RuleFile, StringComparison.Ordinal);
        Assert.Contains("level: L3\n", RuleFile, StringComparison.Ordinal);
        Assert.Contains("severity: critical\n", RuleFile, StringComparison.Ordinal);
        Assert.Equal(outcome.Message, _git.Check(_root.Root, "log", "-1", "--format=%s"));
        var files = _git.Check(_root.Root, "show", "--name-only", "--format=", "HEAD").Split('\n');
        Assert.Equal(new[] { result, "rules/code/no-silent-catch.md" }, files.Order(StringComparer.Ordinal));
        Assert.Empty(_git.Check(_root.Root, "status", "--porcelain"));
    }

    [Fact]
    public void Release_as_observe_then_released_needs_no_new_measurement()
    {
        GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 5, model: "model-b"));
        var release = new GymRelease(_git);
        release.Release(_root.Root, "DEMO-001", RuleStatus.Observe, null, null, null, commit: true);

        var outcome = release.Release(_root.Root, "DEMO-001", RuleStatus.Released, null, null, null, commit: true);

        Assert.StartsWith("Release DEMO-001 as released", outcome.Message, StringComparison.Ordinal);
        Assert.Contains("status: released\n", RuleFile, StringComparison.Ordinal);
    }

    [Fact]
    public void Released_rule_can_always_go_back_to_observe()
    {
        GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 5, model: "model-b"));
        var release = new GymRelease(_git);
        release.Release(_root.Root, "DEMO-001", RuleStatus.Released, null, null, null, commit: true);
        File.AppendAllText(Path.Join(_root.Root, "rules", "code", "no-silent-catch.md"), "\nEdited after the release.\n");
        _git.Check(_root.Root, "commit", "--quiet", "-am", "Edit rule text");

        var outcome = release.Release(_root.Root, "DEMO-001", RuleStatus.Observe, null, null, null, commit: true);

        Assert.Equal("Demote DEMO-001 to observe", outcome.Message);
        Assert.Contains("status: observe\n", RuleFile, StringComparison.Ordinal);
        Assert.Contains("model: model-b\n", RuleFile, StringComparison.Ordinal);
        Assert.Equal("rules/code/no-silent-catch.md", _git.Check(_root.Root, "show", "--name-only", "--format=", "HEAD"));
        Assert.Empty(_git.Check(_root.Root, "status", "--porcelain"));
    }

    [Theory]
    [InlineData(RuleStatus.Observe)]
    [InlineData(RuleStatus.Released)]
    public void A_running_rule_can_always_go_back_to_draft(RuleStatus from)
    {
        GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 5, model: "model-b"));
        var release = new GymRelease(_git);
        release.Release(_root.Root, "DEMO-001", from, null, null, null, commit: true);
        File.AppendAllText(Path.Join(_root.Root, "rules", "code", "no-silent-catch.md"), "\nEdited after the release.\n");

        var outcome = release.Release(_root.Root, "DEMO-001", RuleStatus.Draft, null, null, null, commit: false);

        Assert.Equal("Demote DEMO-001 to draft", outcome.Message);
        Assert.False(outcome.Committed);
        Assert.Contains("status: draft\n", RuleFile, StringComparison.Ordinal);
        Assert.Contains("model: model-b\n", RuleFile, StringComparison.Ordinal);
        Assert.Contains("Edited after the release.", RuleFile, StringComparison.Ordinal);
        Assert.Contains("nothing to take back", Assert.Throws<InvalidOperationException>(() =>
            release.Release(_root.Root, "DEMO-001", RuleStatus.Draft, null, null, null, commit: false)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_reason_for_going_back_stands_in_the_commit_message()
    {
        GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 5, model: "model-b"));
        var release = new GymRelease(_git);
        Assert.Throws<ArgumentException>(() =>
            release.Release(_root.Root, "DEMO-001", RuleStatus.Released, null, null, null, commit: true, reason: "because"));
        release.Release(_root.Root, "DEMO-001", RuleStatus.Released, null, null, null, commit: true);

        release.Release(_root.Root, "DEMO-001", RuleStatus.Draft, null, null, null, commit: true, reason: "the model\n cannot see the callers ");

        Assert.Equal("Demote DEMO-001 to draft: the model cannot see the callers", _git.Check(_root.Root, "log", "-1", "--format=%s"));
        Assert.Empty(_git.Check(_root.Root, "status", "--porcelain"));
    }

    [Fact]
    public void Old_result_without_fingerprint_ignores_release_commits()
    {
        var relative = GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 5, model: "model-b", started: DateTimeOffset.UtcNow.AddSeconds(2)));
        var resultFile = Path.Join(_root.Root, relative);
        File.WriteAllText(resultFile, File.ReadAllText(resultFile).Replace("\"ruleFingerprint\"", "\"oldField\"", StringComparison.Ordinal));
        _git.Check(_root.Root, "add", "--all");
        _git.Check(_root.Root, "commit", "--quiet", "-m", "Older measurement");
        var file = Path.Join(_root.Root, "rules", "code", "no-silent-catch.md");
        File.WriteAllText(file, RuleFileWriter.SetFields(File.ReadAllText(file), [("status", "observe"), ("model", "model-b")]));
        _git.Check(_root.Root, "commit", "--quiet", "-am", "Release DEMO-001 as observe with model-b (gate 1 5/5, gate 2 0 false positives)");

        var outcome = new GymRelease(_git).Release(_root.Root, "DEMO-001", RuleStatus.Released, null, null, null, commit: true);

        Assert.StartsWith("Release DEMO-001 as released", outcome.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Gate_failure_changes_nothing()
    {
        GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 3));
        var before = RuleFile;

        var error = Assert.Throws<InvalidOperationException>(() =>
            new GymRelease(_git).Release(_root.Root, "DEMO-001", RuleStatus.Released, null, null, null, commit: true));

        Assert.StartsWith("gate 1 failed", error.Message, StringComparison.Ordinal);
        Assert.Equal(before, RuleFile);
    }

    [Fact]
    public void Other_staged_changes_stop_the_release()
    {
        GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 5));
        File.WriteAllText(Path.Join(_root.Root, "notes.txt"), "x");
        _git.Check(_root.Root, "add", "notes.txt");
        var before = RuleFile;

        var error = Assert.Throws<InvalidOperationException>(() =>
            new GymRelease(_git).Release(_root.Root, "DEMO-001", RuleStatus.Observe, null, null, null, commit: true));

        Assert.StartsWith("other changes are staged", error.Message, StringComparison.Ordinal);
        Assert.Equal(before, RuleFile);
    }

    [Fact]
    public void No_commit_only_changes_the_rule_file()
    {
        GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 4));
        var head = _git.Check(_root.Root, "rev-parse", "HEAD");

        var outcome = new GymRelease(_git).Release(_root.Root, "DEMO-001", RuleStatus.Released, null, null, null, commit: false);

        Assert.False(outcome.Committed);
        Assert.Contains("status: released\n", RuleFile, StringComparison.Ordinal);
        Assert.Equal(head, _git.Check(_root.Root, "rev-parse", "HEAD"));
    }

    [Fact]
    public void Unknown_level_is_refused()
    {
        GymReport.WriteResult(_root.Root, GymTestData.Result(_root.Root, 5));

        var error = Assert.Throws<InvalidOperationException>(() =>
            new GymRelease(_git).Release(_root.Root, "DEMO-001", RuleStatus.Observe, null, "L9", null, commit: false));

        Assert.Equal("unknown level 'L9'; configured: L1, L2, L3, L4", error.Message);
    }
}
