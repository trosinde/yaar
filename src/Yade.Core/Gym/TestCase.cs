namespace Yade.Core.Gym;

/// <summary>What a case expects: a finding (bad case) or none (good case).</summary>
public enum Expectation
{
    Finding,
    Clean,
}

/// <summary>A synthetic file of a dry-run case, written into <c>expected-findings.md</c>.</summary>
public sealed record CaseFile(string Path, string Content);

/// <summary>A real pull request: the change is <c>git diff Base Head</c> from the repository cache.</summary>
public sealed record PullRequestRef(string Repo, string Ref, string Base, string Head);

/// <summary>One test case of a rule (design D1).</summary>
/// <param name="File">Expected file of the finding; for a dry run the first file.</param>
/// <param name="Line">Expected line; a finding within ±3 lines counts.</param>
/// <param name="SourceLine">Line of the <c>###</c> heading in its file.</param>
/// <param name="Reason">Why a finding was wrong, in the words of the person who reviewed it (field <c>reason</c>).</param>
/// <param name="Reported">What the rule had reported there (field <c>finding</c>).</param>
public sealed record TestCase(
    string RuleId,
    string Name,
    Expectation Expect,
    string? File,
    int? Line,
    IReadOnlyList<CaseFile> Files,
    PullRequestRef? PullRequest,
    int SourceLine,
    string? Reason = null,
    string? Reported = null)
{
    public bool IsDryRun => PullRequest is null;
}
