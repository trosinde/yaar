using Yaar.Core.Stats;

namespace Yaar.Core.Review;

/// <summary>Cost of a saved review split into the priced part and the calls without a price (change
/// fix-costs-count-every-call): one call without a price (a GitHub Copilot model) no longer hides the cost of the others.</summary>
public static class ReviewCost
{
    /// <summary>Sum of the priced calls of <paramref name="rules"/> (all rules when null).</summary>
    public static decimal Priced(ReviewResult review, IReadOnlySet<string>? rules = null)
    {
        ArgumentNullException.ThrowIfNull(review);
        // A review whose every call had a price carries the whole sum.
        return rules is null && review.CostUsd is { } total ? total
            : review.Runs is { } runs ? Called(runs, rules).Sum(r => r.CostUsd ?? 0m) + (rules is null ? review.Grouping?.CostUsd ?? 0m : 0m)
            : review.CostUsd ?? 0m;
    }

    /// <summary>Calls of <paramref name="rules"/> (all rules when null) that reached a model and have no price; a review saved
    /// before the runs were kept counts as one when its cost is unknown.</summary>
    public static int Unpriced(ReviewResult review, IReadOnlySet<string>? rules = null)
    {
        ArgumentNullException.ThrowIfNull(review);
        return rules is null && review.CostUsd is not null ? 0
            : review.Runs is { } runs ? Called(runs, rules).Count(IsUnpriced) + (rules is null && review.Grouping is { Calls: > 0, CostUsd: null } grouping ? grouping.Calls : 0)
            : review.CostUsd is null ? 1 : 0;
    }

    /// <summary>"0.412 USD" or "0.412 USD + 2 calls without price".</summary>
    public static string Text(ReviewResult review, string format = "0.000") => CostText.Of(Priced(review), Unpriced(review), format);

    /// <summary>A call that reached a model and has no price; an error without tokens never reached it.</summary>
    public static bool IsUnpriced(RuleRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return run.Outcome != RuleOutcome.NotApplicable && run.CostUsd is null && run.Model is not null
            && !(run.Outcome == RuleOutcome.Error && run.InputTokens + run.OutputTokens == 0);
    }

    private static IEnumerable<RuleRun> Called(IEnumerable<RuleRun> runs, IReadOnlySet<string>? rules) =>
        runs.Where(r => r.Outcome != RuleOutcome.NotApplicable && (rules is null || rules.Contains(r.RuleId)));
}
