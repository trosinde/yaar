using Yaar.Core.Gym;

namespace Yaar.Core.Tests;

public class AddCaseTests
{
    private const string Code = "class Retry\n{\n}\n";

    [Fact]
    public void Case_is_added_to_an_existing_section()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);

        AddCase.Add(root.Root, "DEMO-001", "good: retry", Expectation.Clean, "src/Retry.cs", Code, null);

        var file = ExpectedFindings.Load(root.Root);
        Assert.Empty(file.Errors);
        var added = file.For("DEMO-001").Single(c => c.Name == "good: retry");
        Assert.Equal(Expectation.Clean, added.Expect);
        Assert.Equal(Code, Assert.Single(added.Files).Content);
        Assert.Equal(4, file.For("DEMO-001").Count);
    }

    [Fact]
    public void Case_goes_before_the_next_rule_section()
    {
        using var root = new TempRoot().With("evaluation/expected-findings.md",
            "# Expected findings\n\n## A-001\n\n### old\n- expect: clean\n- file: a.cs\n\n```\nx\n```\n\n## B-001\n\n### other\n- expect: clean\n- file: b.cs\n\n```\ny\n```\n");

        AddCase.Add(root.Root, "A-001", "bad: new", Expectation.Finding, "a.cs", "z\n", 1);

        var file = ExpectedFindings.Load(root.Root);
        Assert.Empty(file.Errors);
        Assert.Equal(new[] { "old", "bad: new" }, file.For("A-001").Select(c => c.Name));
        Assert.Equal(1, file.For("A-001")[1].Line);
        Assert.Single(file.For("B-001"));
    }

    [Fact]
    public void New_rule_section_and_file_are_created()
    {
        using var root = new TempRoot();

        AddCase.Add(root.Root, "C-001", "good: one", Expectation.Clean, "c.cs", Code, null);

        Assert.Single(ExpectedFindings.Load(root.Root).For("C-001"));
    }

    [Fact]
    public void Duplicate_name_is_refused()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);

        var error = Assert.Throws<InvalidOperationException>(() =>
            AddCase.Add(root.Root, "DEMO-001", "good: exception logged", Expectation.Clean, "a.cs", Code, null));

        Assert.Equal("case 'good: exception logged' already exists in DEMO-001", error.Message);
    }

    [Fact]
    public void Code_fence_in_the_content_is_refused()
    {
        using var root = new TempRoot();

        Assert.Throws<InvalidOperationException>(() =>
            AddCase.Add(root.Root, "C-001", "x", Expectation.Clean, "c.md", "text\n```\nmore\n", null));
    }

    [Fact]
    public void Pull_request_case_is_added_without_code()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        var pr = new PullRequestRef("https://devops.example.local/tfs/C/Demo/_git/app", "refs/heads/feature", new string('1', 40), new string('2', 40));

        AddCase.AddPullRequest(root.Root, "DEMO-001", "good: false positive in pull request 42", Expectation.Clean, pr, "src/A.cs", null);

        var added = ExpectedFindings.Load(root.Root).For("DEMO-001").Single(c => c.Name == "good: false positive in pull request 42");
        Assert.Equal(pr, added.PullRequest);
        Assert.Empty(added.Files);
    }

    [Fact]
    public void Feedback_is_a_file_of_its_own_per_decision_and_counts_as_a_case()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        var before = ExpectedFindings.Load(root.Root).For("DEMO-001").Count;
        var pr = new PullRequestRef("https://devops.example.local/tfs/C/Demo/_git/app", "refs/heads/feature", new string('1', 40), new string('2', 40));
        string Add(string reason) => AddCase.AddFeedback(root.Root, "DEMO-001", "good: false positive in pull request 42 src/A.cs:3", Expectation.Clean, pr, 42,
            "src/A.cs", null, "Exception is\nswallowed.", reason);

        var first = Add("Logged by\r\nthe caller.");
        var second = Add("Expected during shutdown.");

        Assert.StartsWith("evaluation/feedback/DEMO-001/pr42-", first, StringComparison.Ordinal);
        Assert.NotEqual(first, second);
        var file = ExpectedFindings.Load(root.Root);
        Assert.Empty(file.Errors);
        Assert.Equal(before + 1, file.For("DEMO-001").Count); // the same finding counts once, both comments stay
        var added = file.For("DEMO-001")[^1];
        Assert.Equal("Exception is swallowed.", added.Reported);
        Assert.Contains(added.Reason, new[] { "Logged by\nthe caller.", "Expected during shutdown." });
    }

    [Fact]
    public void Comment_of_several_lines_keeps_its_lines_and_nothing_in_it_is_read_as_a_rule_case_or_field()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        var pr = new PullRequestRef("https://devops.example.local/tfs/C/Demo/_git/app", "refs/heads/feature", new string('1', 40), new string('2', 40));
        const string comment = "The caller logs it:\n- `OrderWorker.Run` catches the exception\n- see [the guideline](https://dev.example.local/wiki/logging)\n\n"
            + "```csharp\nlogger.LogError(ex, \"failed\");\n```\n## DEMO-002\n### good: injected\n- reason: not a field\n- expect: finding";

        var relative = AddCase.AddFeedback(root.Root, "DEMO-001", "good: false positive in pull request 42 src/A.cs:3", Expectation.Clean, pr, 42,
            "src/A.cs", 3, "Exception is swallowed.", comment);

        var text = File.ReadAllText(Path.Join(root.Root, relative));
        Assert.Contains("- reason: |\n    The caller logs it:\n    - `OrderWorker.Run`", text, StringComparison.Ordinal);
        var file = ExpectedFindings.Load(root.Root);
        Assert.Empty(file.Errors);
        var added = Assert.Single(file.For("DEMO-001"), c => c.Name.StartsWith("good: false positive", StringComparison.Ordinal));
        Assert.Equal(comment, added.Reason);
        Assert.Equal(Expectation.Clean, added.Expect);
        Assert.Equal("Exception is swallowed.", added.Reported);
        Assert.DoesNotContain(file.For("DEMO-002"), c => c.Name == "good: injected");
    }

    [Fact]
    public void Comment_of_one_line_is_written_as_before()
    {
        using var root = new TempRoot();
        var pr = new PullRequestRef("https://devops.example.local/tfs/C/Demo/_git/app", "refs/heads/feature", new string('1', 40), new string('2', 40));

        var relative = AddCase.AddFeedback(root.Root, "DEMO-001", "bad: missed in pull request 42 src/A.cs", Expectation.Finding, pr, 42,
            "src/A.cs", null, null, "  The exception   is swallowed.\n");

        Assert.EndsWith("- file: src/A.cs\n- reason: The exception is swallowed.\n", File.ReadAllText(Path.Join(root.Root, relative)), StringComparison.Ordinal);
    }

    [Fact]
    public void Existing_demo_cases_read_as_before()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);

        var file = ExpectedFindings.Load(root.Root);

        Assert.Empty(file.Errors);
        Assert.All(file.Cases.Values.SelectMany(c => c), c => Assert.DoesNotContain('\n', c.Reason ?? ""));
    }

    [Fact]
    public void Broken_feedback_names_its_file()
    {
        using var root = new TempRoot().With("evaluation/feedback/DEMO-001/pr1-x.md", "## DEMO-001\n\n### good: one\n- file: a.cs\n");

        Assert.All(ExpectedFindings.Load(root.Root).Errors, e => Assert.Equal("evaluation/feedback/DEMO-001/pr1-x.md", e.File));
        Assert.NotEmpty(ExpectedFindings.Load(root.Root).Errors);
    }
}
