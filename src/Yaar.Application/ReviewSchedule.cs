using Yaar.Core;
using Yaar.Core.Models;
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

    /// <summary>Automatic runs leave a rule out after this many failed calls that cost something (change rerun-missing-rules).</summary>
    public const int MaxAttempts = 3;

    /// <summary>Which of <paramref name="rules"/> have to run on the pull request (change rerun-missing-rules, design D2): all at a new
    /// commit, else those that are new, changed or failed. An <paramref name="automatic"/> run gives up on a rule that failed
    /// <see cref="MaxAttempts"/> times.</summary>
    public static MissingRules Missing(ReviewResult? saved, PullRequestInfo pullRequest, IReadOnlyList<Rule> rules, bool automatic = false)
    {
        ArgumentNullException.ThrowIfNull(pullRequest);
        ArgumentNullException.ThrowIfNull(rules);
        if (saved is null || !IsCurrent(saved, pullRequest))
        {
            return new MissingRules(rules, 0, 0);
        }

        var runs = ReviewMerge.RunsOf(saved).DistinctBy(r => r.RuleId, StringComparer.Ordinal).ToDictionary(r => r.RuleId, StringComparer.Ordinal);
        var missing = rules.Where(r => !runs.TryGetValue(r.Id, out var run) || !IsValid(run, r)).ToList();
        var givenUp = automatic
            ? missing.RemoveAll(r => runs.TryGetValue(r.Id, out var run) && run.Outcome == RuleOutcome.Error && run.Attempts >= MaxAttempts && SameQuestion(run, r))
            : 0;
        return new MissingRules(missing, rules.Count - missing.Count - givenUp, givenUp);
    }

    /// <summary>The run has a result, and rule text and model are still the same.</summary>
    public static bool IsValid(RuleRun run, Rule rule)
    {
        ArgumentNullException.ThrowIfNull(run);
        return run.Outcome != RuleOutcome.Error && SameQuestion(run, rule);
    }

    /// <summary>Unknown counts as the same: a review saved before versions were recorded stays valid. Models are compared by name, so the
    /// same model of another provider is no change (decision 33).</summary>
    private static bool SameQuestion(RuleRun run, Rule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return (run.RuleVersion is null || rule.Version is null || run.RuleVersion == rule.Version)
            && (run.Model is null || ModelCatalog.Name(run.Model) == ModelCatalog.Name(rule.Model));
    }

    /// <summary>True when <paramref name="interval"/> has passed since <paramref name="last"/>, or nothing ran yet.</summary>
    public static bool IsDue(DateTimeOffset? last, DateTimeOffset now, TimeSpan interval) => last is not { } at || now - at >= interval;
}
