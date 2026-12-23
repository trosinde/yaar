using System.Globalization;
using Yaar.Core;
using Yaar.Core.Cache;
using Yaar.Core.Gym;
using Yaar.Core.Review;

namespace Yaar.Spike.Knowledge;

/// <summary>Completed pull requests, their threads and their commits.</summary>
internal interface IPullRequestSource : IDisposable
{
    GitRunner Git { get; }

    IReadOnlyList<CompletedPullRequest> Completed(DateTimeOffset from, DateTimeOffset to);

    IReadOnlyList<PullRequestThread> Threads(int pullRequest);

    /// <summary>The git folder that holds the commits of the pull request.</summary>
    string Repository(PullRequestInfo pullRequest);
}

internal sealed record CollectRequest(DateTimeOffset From, DateTimeOffset To, bool Other, IReadOnlyList<DiscoveryReviewer> Reviewers, int ComponentDepth = 2);

internal interface ICollector
{
    /// <summary>The pull requests of the period that are not known yet.</summary>
    IReadOnlyList<CollectedPullRequest> Collect(CollectRequest request, IReadOnlySet<int> known, Action<string> progress);
}

/// <summary>Finds the threads of the trusted people and the code before and after, without a model (design D3).</summary>
internal sealed class Collector(IPullRequestSource source) : ICollector
{
    /// <summary>Lines around the commented one that count as its place.</summary>
    public const int Around = 30;

    /// <summary>A comment of YAAR this close to the thread may be the reason for the rework.</summary>
    private const int YaarAround = 10;

    public IReadOnlyList<CollectedPullRequest> Collect(CollectRequest request, IReadOnlySet<int> known, Action<string> progress)
    {
        var chosen = request.Reviewers.Select(r => r.Id.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var completed = source.Completed(request.From, request.To).Where(p => !known.Contains(p.PullRequest.Id)).OrderBy(p => p.Closed).ToList();
        var result = new List<CollectedPullRequest>();
        for (var i = 0; i < completed.Count; i++)
        {
            progress(string.Create(CultureInfo.InvariantCulture, $"pull request {i + 1} of {completed.Count}"));
            result.Add(One(completed[i], request, chosen));
        }

        return result;
    }

    public static string Component(string file, int depth)
    {
        var folders = file.Replace('\\', '/').Trim('/').Split('/')[..^1];
        return folders.Length == 0 ? "(root)" : string.Join('/', folders.Take(depth));
    }

    private CollectedPullRequest One(CompletedPullRequest completed, CollectRequest request, HashSet<string> chosen)
    {
        var pr = completed.PullRequest;
        var threads = source.Threads(pr.Id);
        var yaar = threads.Where(t => ReviewComments.IsYaar(t.FirstComment)).ToList();
        var trusted = threads
            .Where(t => ReviewComments.IsReviewThread(t, pr) && chosen.Contains((t.AuthorId ?? t.Author ?? "").Trim()))
            .ToList();
        var placed = trusted.Where(t => t is { File.Length: > 0, Line: > 0 }).OrderBy(t => t.Published).ThenBy(t => t.Id).ToList();
        var collected = new CollectedPullRequest(pr.Id, pr.Title, completed.Closed, request.Other, pr.CloneUrl, pr.SourceRef, pr.TargetRef,
            pr.SourceCommit, pr.TargetCommit, null, null, [], trusted.Count - placed.Count);
        if (placed.Count == 0)
        {
            return collected;
        }

        string repository, mergeBase;
        try
        {
            repository = source.Repository(pr);
            mergeBase = source.Git.Check(repository, "merge-base", pr.TargetCommit, pr.SourceCommit);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or TimeoutException)
        {
            return collected with
            {
                Threads = [.. placed.Select(t => Candidate(t, request, ThreadState.CannotTell))],
                Problem = "commits not found: " + ex.Message,
            };
        }

        var candidates = placed.Select(t => Read(t, pr, repository, mergeBase, yaar, request)).ToList();
        // The state the reviewers saw: the commit before the first comment.
        var first = candidates.FirstOrDefault(c => c.CommentCommit is not null)?.CommentCommit;
        return collected with
        {
            Threads = candidates,
            ReviewedCommit = first,
            BaseCommit = first is null ? null : source.Git.Check(repository, "merge-base", pr.TargetCommit, first),
        };
    }

    private Candidate Read(PullRequestThread thread, PullRequestInfo pr, string repository, string mergeBase, List<PullRequestThread> yaar, CollectRequest request)
    {
        var git = source.Git;
        if (thread.Published is not { } published)
        {
            return Candidate(thread, request, ThreadState.CannotTell);
        }

        // Only commits of the pull request itself; the commit time stands for the time of the push.
        var found = git.Run(repository, "rev-list", "-1", "--first-parent", "--before=" + published.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            mergeBase + ".." + pr.SourceCommit);
        if (!found.Succeeded || found.Output.Length == 0)
        {
            return Candidate(thread, request, ThreadState.CannotTell);
        }

        var commit = found.Output;
        var file = thread.File!.Replace('\\', '/').TrimStart('/');
        string? content;
        try
        {
            content = new CommitFiles(git, repository, commit).Read(file);
        }
        catch (ArgumentException)
        {
            content = null;
        }

        var lines = content?.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        if (lines is null || thread.Line > lines.Length)
        {
            return Candidate(thread, request, ThreadState.CannotTell);
        }

        var (from, to) = (Math.Max(1, thread.Line!.Value - Around), Math.Min(lines.Length, thread.Line.Value + Around));
        var before = string.Concat(Enumerable.Range(from, to - from + 1).Select(n => string.Create(CultureInfo.InvariantCulture, $"{n}: {lines[n - 1]}\n")));
        var diff = git.RunUntrimmed(repository, "diff", "--no-color", "--no-renames", "--unified=0", commit, pr.SourceCommit, "--", file);
        var after = diff.Succeeded ? Diffs.Touching(diff.Output, from, to) : "";
        var state = after.Length == 0 ? ThreadState.NotChanged
            : yaar.Any(y => y.Line is { } line && Math.Abs(line - thread.Line.Value) <= YaarAround
                && string.Equals(y.File?.TrimStart('/'), file, StringComparison.OrdinalIgnoreCase)) ? ThreadState.YaarToo
            : ThreadState.Changed;
        var others = state == ThreadState.Changed
            ? git.Check(repository, "diff", "--name-only", "--no-renames", commit, pr.SourceCommit)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(f => f != file).Take(20).ToList()
            : null;
        return Candidate(thread, request, state) with { CommentCommit = commit, Before = before, After = after.Length == 0 ? null : after, OtherChangedFiles = others };
    }

    private static Candidate Candidate(PullRequestThread thread, CollectRequest request, string state)
    {
        var file = thread.File!.Replace('\\', '/').TrimStart('/');
        return new Candidate(thread.Id, file, thread.Line!.Value, Component(file, request.ComponentDepth), thread.FirstComment.Trim(), thread.Published, state);
    }
}
