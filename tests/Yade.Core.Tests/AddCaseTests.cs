using Yade.Core.Gym;

namespace Yade.Core.Tests;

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
}
