using System.Text.RegularExpressions;

namespace Yaar.Core.Review;

/// <summary>A pull request with its comment threads, as read from Azure DevOps.</summary>
public sealed record PullRequestThreads(PullRequestInfo PullRequest, DateTimeOffset Closed, IReadOnlyList<PullRequestThread> Threads);

/// <summary>A review comment kept for rule discovery: where and when it was written, the thread state and the text. It
/// names no person; the people only choose which comments are read (decision 66).</summary>
public sealed record DiscoveredComment(
    int PullRequest, int Thread, string? File, int? Line, string SourceCommit, string Status, string Text, DateTimeOffset? Published);

/// <summary>What rule discovery reads from review comments (change add-rule-discovery, decision 66): which people opened
/// review threads, and the threads of the chosen people. Without a model; drops YAAR's own comments, bots, system
/// threads, short remarks without content and the author's own threads in their pull request.</summary>
public static partial class ReviewComments
{
    /// <summary>Shorter comments are remarks without a problem ("LGTM", "ok", "+1").</summary>
    public const int MinLength = 15;

    private static readonly string[] Remarks =
    [
        "LGTM", "OK", "OKAY", "+1", "THANKS", "THANK YOU", "DANKE", "PASST", "LOOKS GOOD", "LOOKS GOOD TO ME", "NICE", "DONE", "ERLEDIGT",
    ];

    /// <summary>Everyone who opened at least one review thread, alphabetical by name, without counts (no statistics about
    /// persons). The same identity under several names keeps the first name in alphabetical order.</summary>
    public static IReadOnlyList<DiscoveryReviewer> Reviewers(IEnumerable<PullRequestThreads> pullRequests)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        return
        [
            .. pullRequests
                .SelectMany(p => p.Threads.Where(t => IsReviewThread(t, p.PullRequest)))
                .Select(t => new DiscoveryReviewer(t.Author!.Trim(), Identity(t)))
                .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                .DistinctBy(r => r.Id, StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>The review threads opened by one of <paramref name="reviewers"/>; the person is dropped from the result.</summary>
    public static IReadOnlyList<DiscoveredComment> Collect(IEnumerable<PullRequestThreads> pullRequests, IReadOnlyList<DiscoveryReviewer> reviewers)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        ArgumentNullException.ThrowIfNull(reviewers);
        var chosen = reviewers.Select(r => r.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return
        [
            .. pullRequests.SelectMany(p => p.Threads
                .Where(t => IsReviewThread(t, p.PullRequest) && chosen.Contains(Identity(t)))
                .Select(t => new DiscoveredComment(p.PullRequest.Id, t.Id, t.File, t.Line, p.PullRequest.SourceCommit, t.Status, t.FirstComment.Trim(), t.Published)))
                .OrderBy(c => c.PullRequest).ThenBy(c => c.Thread),
        ];
    }

    /// <summary>A thread a reviewer opened with something to say: a text comment by a person other than the pull
    /// request's author, not written by YAAR, not a bot, not a short remark.</summary>
    public static bool IsReviewThread(PullRequestThread thread, PullRequestInfo pullRequest)
    {
        ArgumentNullException.ThrowIfNull(thread);
        ArgumentNullException.ThrowIfNull(pullRequest);
        if (!thread.IsText || string.IsNullOrWhiteSpace(thread.Author) || IsBot(thread.Author, thread.AuthorId) || IsYaar(thread.FirstComment))
        {
            return false;
        }

        if (thread.Author.Trim().Equals(pullRequest.Author.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !IsRemark(thread.FirstComment);
    }

    /// <summary>Comments YAAR posted end with <c>_YAAR · rule …_</c> or <c>· _YAAR · rules …_</c>; comments from the time
    /// of YADE carry its name (decision 94).</summary>
    public static bool IsYaar(string text) => YaarMark().IsMatch(text ?? "");

    /// <summary>Build and service accounts, and names that say "bot".</summary>
    public static bool IsBot(string name, string? id)
    {
        var text = (name + " " + id).ToUpperInvariant();
        return text.Contains("[BOT]", StringComparison.Ordinal) || BotWord().IsMatch(name ?? "")
            || text.Contains("BUILD SERVICE", StringComparison.Ordinal) || text.Contains("PROJECT COLLECTION", StringComparison.Ordinal)
            || text.Contains("MICROSOFT.VISUALSTUDIO.SERVICES", StringComparison.Ordinal);
    }

    /// <summary>"LGTM", "ok 👍", "+1" and anything shorter than <see cref="MinLength"/> letters.</summary>
    public static bool IsRemark(string text)
    {
        var plain = Words().Replace(text ?? "", " ").Trim().ToUpperInvariant();
        return plain.Length < MinLength || Remarks.Contains(plain, StringComparer.Ordinal);
    }

    /// <summary>Rough tokens for the model: four characters per token.</summary>
    public static int Tokens(IEnumerable<DiscoveredComment> comments)
    {
        ArgumentNullException.ThrowIfNull(comments);
        return comments.Sum(c => c.Text.Length + (c.File?.Length ?? 0) + 20) / 4;
    }

    private static string Identity(PullRequestThread thread) => (thread.AuthorId ?? thread.Author ?? "").Trim();

    [GeneratedRegex(@"_(?:YAAR|YADE) · rules?\b", RegexOptions.CultureInvariant)]
    private static partial Regex YaarMark();

    [GeneratedRegex(@"\bbot\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BotWord();

    [GeneratedRegex(@"[^\p{L}\p{N}+]+", RegexOptions.CultureInvariant)]
    private static partial Regex Words();
}
