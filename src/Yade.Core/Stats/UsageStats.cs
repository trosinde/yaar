using Yade.Core.Review;

namespace Yade.Core.Stats;

/// <summary>Usage of one rule over the counted reviews (change add-rule-usage-stats, design D5).</summary>
/// <param name="Applicable">Reviews in which the model was asked (outcome checked or finding).</param>
/// <param name="CostUsd">Summed cost; null when no call had a price.</param>
/// <param name="CostComplete">False when some calls had no price, so <paramref name="CostUsd"/> is a lower bound.</param>
/// <param name="Mark"><c>never applicable</c>, <c>no finding</c> or null.</param>
/// <param name="TrainingUsd">Cost of the rule's gym measurements (change add-direct-push).</param>
public sealed record RuleUsage(
    string RuleId, int Reviews, int Applicable, int CheckedWithoutFinding, int WithFinding, int Findings, int Errors,
    long InputTokens, long OutputTokens, decimal? CostUsd, bool CostComplete, DateTimeOffset? LastApplied, string? Mark,
    decimal TrainingUsd = 0m);

/// <summary>The usage view: one row per rule in review, plus the sum over rules that are no longer in review.</summary>
public sealed record UsageReport(IReadOnlyList<RuleUsage> Rules, int ReviewCount, int OtherRuleEntries, long OtherRuleTokens);

public static class UsageStats
{
    public const int DefaultMinReviews = 20;
    public const string NeverApplicable = "never applicable";
    public const string NoFinding = "no finding";

    /// <summary>Counts per rule in <paramref name="rulesInReview"/>; records before <paramref name="since"/> and records
    /// that count for the cost only (single-rule runs, statistics switched off) are left out, a record that appears twice
    /// (same id) counts once.</summary>
    public static UsageReport Aggregate(
        IEnumerable<UsageRecord> records, IReadOnlyList<string> rulesInReview, DateTimeOffset? since, int minReviews)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(rulesInReview);
        var counted = records
            .Where(r => r.CountsForUsage && (since is null || r.Time >= since))
            .DistinctBy(r => r.Id, StringComparer.Ordinal)
            .ToList();
        var inReview = rulesInReview.ToHashSet(StringComparer.Ordinal);
        var entries = counted.SelectMany(r => r.Rules.Select(e => (Record: r, Entry: e))).ToList();
        var rows = rulesInReview
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(id => Row(id, entries.Where(e => e.Entry.Id == id).ToList(), minReviews))
            .ToList();
        var others = entries.Where(e => !inReview.Contains(e.Entry.Id)).ToList();
        return new UsageReport(rows, counted.Count, others.Count, others.Sum(e => e.Entry.InputTokens + e.Entry.OutputTokens));
    }

    private static RuleUsage Row(string id, List<(UsageRecord Record, UsageEntry Entry)> entries, int minReviews)
    {
        var applied = entries.Where(e => e.Entry.Outcome is RuleOutcome.Checked or RuleOutcome.Finding).ToList();
        var withFinding = applied.Count(e => e.Entry.Outcome == RuleOutcome.Finding);
        var priced = entries.Where(e => e.Entry.CostUsd is not null).ToList();
        string? mark = null;
        if (entries.Count >= minReviews)
        {
            mark = entries.All(e => e.Entry.Outcome == RuleOutcome.NotApplicable) ? NeverApplicable
                : applied.Count > 0 && withFinding == 0 ? NoFinding
                : null;
        }

        return new RuleUsage(
            id,
            entries.Count,
            applied.Count,
            applied.Count - withFinding,
            withFinding,
            entries.Sum(e => e.Entry.Findings),
            entries.Count(e => e.Entry.Outcome == RuleOutcome.Error),
            entries.Sum(e => e.Entry.InputTokens),
            entries.Sum(e => e.Entry.OutputTokens),
            priced.Count == 0 ? null : priced.Sum(e => e.Entry.CostUsd!.Value),
            applied.All(e => e.Entry.CostUsd is not null),
            applied.Count == 0 ? null : applied.Max(e => e.Record.Time),
            mark);
    }
}
