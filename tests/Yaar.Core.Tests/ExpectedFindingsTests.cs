using Yaar.Core.Gym;

namespace Yaar.Core.Tests;

public class ExpectedFindingsTests
{
    private static readonly string Commit1 = new('1', 40);
    private static readonly string Commit2 = new('2', 40);

    private static ExpectedFindingsFile Parse(string text) => ExpectedFindings.Parse(text.Split('\n'));

    private static string Errors(ExpectedFindingsFile file) => string.Join('\n', file.Errors);

    [Fact]
    public void Dry_run_cases_are_read()
    {
        var file = Parse("""
            # Expected findings

            ## API-001

            ### bad: one
            - expect: finding
            - file: src/A.cs
            - line: 3

            ```csharp
            class A
            {
            }
            ```

            ### good: two
            - expect: clean
            - file: src/B.cs
            - owner: ignored

            ```csharp
            class B { }
            ```
            """);

        Assert.Empty(file.Errors);
        var cases = file.For("API-001");
        Assert.Equal(2, cases.Count);
        Assert.Equal("bad: one", cases[0].Name);
        Assert.Equal(Expectation.Finding, cases[0].Expect);
        Assert.Equal("src/A.cs", cases[0].File);
        Assert.Equal(3, cases[0].Line);
        Assert.Equal("class A\n{\n}\n", Assert.Single(cases[0].Files).Content);
        Assert.True(cases[0].IsDryRun);
        Assert.Equal(Expectation.Clean, cases[1].Expect);
        Assert.Null(cases[1].Line);
    }

    [Fact]
    public void Pull_request_case_is_read()
    {
        var file = Parse($"""
            ## API-001

            ### bad: pull request 12
            - expect: finding
            - repo: https://dev.example.local/org/_git/app
            - ref: refs/pull/12/head
            - base: {Commit1}
            - head: {Commit2}
            - file: src/Orders/Service.cs
            - line: 88
            """);

        Assert.Empty(file.Errors);
        var testCase = Assert.Single(file.For("API-001"));
        Assert.False(testCase.IsDryRun);
        Assert.Equal(new PullRequestRef("https://dev.example.local/org/_git/app", "refs/pull/12/head", Commit1, Commit2), testCase.PullRequest);
        Assert.Empty(testCase.Files);
    }

    [Fact]
    public void Missing_expect_names_file_line_and_case()
    {
        var file = Parse("""
            ## API-001

            ### bad: one
            - file: src/A.cs

            ```csharp
            class A { }
            ```
            """);

        Assert.Equal("evaluation/expected-findings.md:3 case 'bad: one': missing expect", Errors(file));
        Assert.Empty(file.For("API-001"));
    }

    [Theory]
    [InlineData("- expect: maybe\n- file: a.cs\n\n```\nx\n```", "expect: unknown value 'maybe' (expected finding, clean)")]
    [InlineData("- expect: clean\n\n```\nx\n```", "code block without a preceding - file: line")]
    [InlineData("- expect: clean", "needs code blocks or a pull request")]
    [InlineData("- expect: finding\n- repo: https://dev.example.local/r\n- ref: main\n- file: a.cs", "missing base")]
    [InlineData("- expect: finding\n- repo: https://user:secret@dev.example.local/r\n- ref: main\n- base: 1\n- head: 2\n- file: a.cs", "must not contain credentials")]
    [InlineData("- expect: clean\n- file: ../outside.cs\n\n```\nx\n```", "must be a relative path")]
    [InlineData("- expect: finding\n- file: a.cs\n- line: zero\n\n```\nx\n```", "line: expected a whole number")]
    public void Broken_cases_are_reported(string body, string message)
    {
        var file = Parse("## API-001\n\n### case\n" + body);

        Assert.Contains(message, Errors(file), StringComparison.Ordinal);
        Assert.DoesNotContain("secret", Errors(file), StringComparison.Ordinal);
    }

    [Fact]
    public void Case_without_rule_heading_is_reported() =>
        Assert.Contains("is not below a rule heading", Errors(Parse("### lost\n- expect: clean")), StringComparison.Ordinal);

    [Fact]
    public void Unclosed_code_block_is_reported() =>
        Assert.Contains("code block is not closed", Errors(Parse("## A-001\n### c\n- expect: clean\n- file: a.cs\n```\nx")), StringComparison.Ordinal);

    [Fact]
    public void Missing_good_case_is_reported()
    {
        var cases = Parse("## API-001\n### bad\n- expect: finding\n- file: a.cs\n```\nx\n```").For("API-001");

        Assert.Equal(
            "API-001 needs at least 1 bad and 1 good case (found 1 bad, 0 good)",
            ExpectedFindings.CheckMinimum("API-001", cases, GymSettings.Default));
    }

    [Fact]
    public void Raised_minimum_is_used()
    {
        var cases = Parse("## API-001\n### bad\n- expect: finding\n- file: a.cs\n```\nx\n```\n### good\n- expect: clean\n- file: a.cs\n```\ny\n```").For("API-001");

        Assert.Null(ExpectedFindings.CheckMinimum("API-001", cases, GymSettings.Default));
        Assert.StartsWith("API-001 needs at least 2 bad", ExpectedFindings.CheckMinimum("API-001", cases, new GymSettings(2, 1, [])), StringComparison.Ordinal);
    }

    [Fact]
    public void Demo_cases_are_valid()
    {
        var file = ExpectedFindings.Load(Repo.Demo());

        Assert.Empty(file.Errors);
        var cases = file.For("DEMO-001");
        Assert.Equal(3, cases.Count);
        Assert.All(cases, c => Assert.True(c.IsDryRun));
        Assert.Null(ExpectedFindings.CheckMinimum("DEMO-001", cases, GymSettings.Default));
    }

    [Fact]
    public void Missing_file_means_no_cases()
    {
        using var root = new TempRoot();

        var file = ExpectedFindings.Load(root.Root);

        Assert.Empty(file.Errors);
        Assert.Empty(file.For("DEMO-001"));
    }
}
