using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>When automatic work is due and what it has to review (change unify-review-schedule): the same answer for the manager, the
/// command line and YAAR Web. What a client does with it – a run with a budget, a job in the queue – stays its own.</summary>
public static class ReviewSchedule
{
    /// <summary>The saved review is of this commit of the pull request, so it does not need to be reviewed again.</summary>
    public static bool IsCurrent(ReviewResult? saved, PullRequestInfo pullRequest)
    {
        ArgumentNullException.ThrowIfNull(pullRequest);
        return IsCurrent(saved?.SourceCommit, pullRequest);
    }

    /// <summary>The same question for a list that knows only the commit of the saved review; null without one.</summary>
    public static bool IsCurrent(string? reviewedCommit, PullRequestInfo pullRequest)
    {
        ArgumentNullException.ThrowIfNull(pullRequest);
        return !string.IsNullOrEmpty(reviewedCommit) && reviewedCommit.Equals(pullRequest.SourceCommit, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when <paramref name="interval"/> has passed since <paramref name="last"/>, or nothing ran yet.</summary>
    public static bool IsDue(DateTimeOffset? last, DateTimeOffset now, TimeSpan interval) => last is not { } at || now - at >= interval;
}
