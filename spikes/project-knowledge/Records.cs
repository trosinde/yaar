using System.Text.Json.Serialization;

namespace Yaar.Spike.Knowledge;

/// <summary>The three runs of a replay (design D6).</summary>
internal static class Runs
{
    public const string None = "none";
    public const string All = "all";
    public const string Before = "before";

    /// <summary>Runs of a pull request: the knowledge "from before" makes no sense for pull requests of another period.</summary>
    public static IReadOnlyList<string> Of(bool other) => other ? [None, All] : [None, All, Before];
}

/// <summary>What the collector says about a thread.</summary>
internal static class ThreadState
{
    public const string Changed = "changed";
    public const string NotChanged = "not changed";
    public const string CannotTell = "cannot tell";

    /// <summary>YAAR commented the same place: the rework may have followed YAAR, so it is no evidence (design D3).</summary>
    public const string YaarToo = "yaar commented too";
}

/// <summary>A thread of a trusted person at a code line. It names nobody.</summary>
internal sealed record Candidate(
    int Thread, string File, int Line, string Component, string Text, DateTimeOffset? Published, string State,
    string? CommentCommit = null, string? Before = null, string? After = null, IReadOnlyList<string>? OtherChangedFiles = null);

/// <summary>A completed pull request with the threads of the trusted people.</summary>
/// <param name="Other">True for the other period: it is replayed, but nothing is learned from it.</param>
/// <param name="ReviewedCommit">The commit the reviewers saw at the first comment; null when it cannot be told.</param>
internal sealed record CollectedPullRequest(
    int Id, string Title, DateTimeOffset Closed, bool Other, string CloneUrl, string SourceRef, string TargetRef, string SourceCommit,
    string TargetCommit, string? BaseCommit, string? ReviewedCommit, IReadOnlyList<Candidate> Threads, int WithoutPlace, string? Problem = null)
{
    [JsonIgnore]
    public IEnumerable<Candidate> Changed => Threads.Where(t => t.State == ThreadState.Changed);
}

/// <summary>The text of an entry of the project knowledge.</summary>
/// <param name="Added">What the model wrote that the comment does not say.</param>
internal sealed record EntryText(
    string Title, string When, IReadOnlyList<string> Terms, string Decision, string? Why, string? DoesNotApply, string? Added);

/// <summary>Where an entry comes from.</summary>
internal sealed record Evidence(int PullRequest, int Thread, DateTimeOffset At, string Component);

/// <summary>One line of the event log, the source of the knowledge (design D5).</summary>
/// <param name="Kind">new | confirm | replaced | contradicted.</param>
/// <param name="Other">The entry that replaces or contradicts this one.</param>
internal sealed record KnowledgeEvent(string Kind, string Entry, Evidence Evidence, EntryText? Text = null, string? Other = null);

/// <summary>An entry as it stood at some time.</summary>
internal sealed record Entry(string Id, EntryText Text, IReadOnlyList<Evidence> Evidence, string? ReplacedBy, IReadOnlyList<string> Contradicts)
{
    /// <summary>Several threads of one pull request are one evidence.</summary>
    [JsonIgnore]
    public int PullRequests => Evidence.Select(e => e.PullRequest).Distinct().Count();

    [JsonIgnore]
    public DateTimeOffset LastConfirmed => Evidence.Max(e => e.At);
}

/// <summary>What capture said about one thread.</summary>
/// <param name="Outcome">asked | differently | cannot tell.</param>
internal sealed record ThreadResult(int Thread, string Outcome, bool General, string Event, string? Entry)
{
    /// <summary>A place the replay is measured on: changed as asked, and it holds beyond this pull request.</summary>
    [JsonIgnore]
    public bool IsTarget => Outcome == "asked" && General;
}

internal sealed record CapturedPullRequest(int Id, DateTimeOffset Closed, bool Other, IReadOnlyList<ThreadResult> Threads, string? Problem = null);

/// <summary>A finding of a replay.</summary>
internal sealed record ReplayFinding(string Id, string File, int Line, string Message, string? Fix, IReadOnlyList<string> Entries);

/// <summary>One run over one pull request.</summary>
/// <param name="Reused">The run had no knowledge to offer, so it is the run without knowledge; nothing was called.</param>
internal sealed record ReplayRun(
    int PullRequest, string Run, string Model, int Offered, IReadOnlyList<string> Read, IReadOnlyList<ReplayFinding> Findings,
    long InputTokens, long OutputTokens, decimal? Usd, double Seconds, bool Reused = false, string? Skipped = null);

/// <summary>A finding and a target place in the same file, judged.</summary>
/// <param name="Verdict">yes | partly | no.</param>
internal sealed record Judged(string Run, string Finding, int Thread, string Verdict);

internal sealed record PullRequestScore(int PullRequest, string Key, IReadOnlyList<Judged> Pairs);

/// <summary>One model call (design D8).</summary>
internal sealed record ModelCall(
    string Step, int PullRequest, string Model, long InputTokens, long OutputTokens, decimal? Usd, double Seconds, bool Failed = false, bool UsageMissing = false);

/// <summary>What stays the same over all steps, so that runs can be compared.</summary>
internal sealed record SpikeSettings(string? CaptureModel = null, string? ReplayModel = null);
