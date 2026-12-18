using System.Text.Json;
using Yade.Core.Cache;
using Yade.Core.Gym;

namespace Yade.Core.Tests;

public class CaseInputTests
{
    private static TestCase DryRun(params CaseFile[] files) =>
        new("API-001", "bad", Expectation.Finding, files[0].Path, null, files, null, 1);

    private static JsonElement Args(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    [Fact]
    public void Dry_run_files_are_new_files_in_the_diff()
    {
        using var input = CaseInput.DryRun(DryRun(new CaseFile("src/A.cs", "line one\nline two\n")), []);

        Assert.Equal("--- /dev/null\n+++ b/src/A.cs\n@@ -0,0 +1,2 @@\n+line one\n+line two\n", input.Diff);
    }

    [Fact]
    public void Applies_to_filters_files()
    {
        using var input = CaseInput.DryRun(DryRun(new CaseFile("src/A.cs", "a\n"), new CaseFile("docs/B.md", "b\n")), ["**/*.cs"]);

        Assert.Contains("src/A.cs", input.Diff, StringComparison.Ordinal);
        Assert.DoesNotContain("docs/B.md", input.Diff, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_tool_returns_numbered_lines()
    {
        using var input = CaseInput.DryRun(DryRun(new CaseFile("src/A.cs", "a\nb\nc\n")), []);

        Assert.Equal("2: b\n3: c\n", input.ReadTool.Execute(Args("""{"path":"./src/A.cs","startLine":2,"endLine":3}""")));
        Assert.Throws<ArgumentException>(() => input.ReadTool.Execute(Args("""{"path":"src/Other.cs"}""")));
    }

    [Theory]
    [InlineData("**/*.cs", "src/A.cs", true)]
    [InlineData("**/*.cs", "A.cs", true)]
    [InlineData("src/*.cs", "src/sub/A.cs", false)]
    [InlineData("src/**", "src/sub/A.cs", true)]
    [InlineData("*.md", "src/A.cs", false)]
    public void Globs_match(string glob, string path, bool expected) => Assert.Equal(expected, Glob.Matches([glob], path));

    [Fact]
    public void Pull_request_case_diffs_base_and_head_from_the_cache()
    {
        using var source = new SourceRepo();
        using var cacheRoot = new TempRoot();
        var baseCommit = source.Commit();
        var head = source.Commit();
        var testCase = new TestCase("API-001", "pr", Expectation.Finding, "file.txt", 1, [],
            new PullRequestRef(source.Url, "main", baseCommit, head), 1);
        var git = new GitRunner();

        using var input = CaseInput.PullRequest(testCase, [], new RepoCache(new CacheLayout(cacheRoot.Root), git), git);

        Assert.Contains("-change 1", input.Diff, StringComparison.Ordinal);
        Assert.Contains("+change 2", input.Diff, StringComparison.Ordinal);
        Assert.Equal("1: change 2\n", input.ReadTool.Execute(Args("""{"path":"file.txt"}""")));
        Assert.Throws<ArgumentException>(() => input.ReadTool.Execute(Args("""{"path":"../outside.txt"}""")));
        Assert.False(Directory.Exists(Path.Join(cacheRoot.Root, "worktrees")), "no working copy is checked out");
    }

    [Fact]
    public void Commit_files_read_single_files_and_refuse_paths_outside()
    {
        using var source = new SourceRepo();
        var commit = source.Commit();
        var git = new GitRunner();

        var files = new CommitFiles(git, source.Folder, commit);

        Assert.Equal("change 1", files.Read("./file.txt"));
        Assert.Null(files.Read("missing.txt"));
        Assert.Throws<ArgumentException>(() => files.Read("../file.txt"));
        Assert.Throws<ArgumentException>(() => files.Read("a/../../file.txt"));
    }
}
