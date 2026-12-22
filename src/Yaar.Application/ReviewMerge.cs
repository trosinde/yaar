using System.Globalization;
using Yaar.Core;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>Joins a run with the saved review of the same commit (change rerun-missing-rules, design D3): the rules that ran
/// bring new results, the others keep theirs.</summary>
public static class ReviewMerge
{
    /// <summary>The review to save. <paramref name="rules"/> are the rules as they are now; <paramref name="saved"/> counts
    /// only at the commit of <paramref name="run"/>.</summary>
    public static ReviewResult Merge(ReviewResult? saved, ReviewResult run, IReadOnlyList<Rule> rules)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(rules);
        var now = rules.DistinctBy(r => r.Id, StringComparer.Ordinal).ToDictionary(r => r.Id, StringComparer.Ordinal);
        var same = saved is not null && saved.SourceCommit.Equals(run.SourceCommit, StringComparison.OrdinalIgnoreCase) ? saved : null;
        var before = same is null ? [] : RunsOf(same).DistinctBy(r => r.RuleId, StringComparer.Ordinal).ToDictionary(r => r.RuleId, StringComparer.Ordinal);
        var ran = RunsOf(run).Select(r => Counted(r, before.GetValueOrDefault(r.RuleId))).ToList();
        if (same is null)
        {
            return run with { Runs = ran };
        }

        // A run that failed says nothing: a valid result of the same rule stays.
        var lost = ran.Where(r => r.Outcome == RuleOutcome.Error && before.TryGetValue(r.RuleId, out var old) && now.TryGetValue(r.RuleId, out var rule)
            && ReviewSchedule.IsValid(old, rule)).Select(r => r.RuleId).ToHashSet(StringComparer.Ordinal);
        ran.RemoveAll(r => lost.Contains(r.RuleId));
        var fresh = ran.Select(r => r.RuleId).ToHashSet(StringComparer.Ordinal);
        // Rules that are gone, switched off or back in draft no longer review anything.
        var kept = before.Values.Where(r => !fresh.Contains(r.RuleId) && (lost.Contains(r.RuleId)
            || (now.TryGetValue(r.RuleId, out var rule) && rule is { Enabled: true, Status: RuleStatus.Observe or RuleStatus.Released }))).ToList();
        if (same.Imported is not null)
        {
            // Paid on the computer that ran them: without a time they count for no day here.
            kept = [.. kept.Select(r => r with { At = null })];
        }

        var keptIds = kept.Select(r => r.RuleId).ToHashSet(StringComparer.Ordinal);
        List<RuleRun> runs = [.. kept.Concat(ran).OrderBy(r => r.RuleId, StringComparer.Ordinal)];
        var findings = same.Findings.Where(f => keptIds.Contains(f.RuleId)).Select(f => AsNow(f, now))
            .Concat(run.Findings.Where(f => fresh.Contains(f.RuleId)))
            .OrderBy(f => f.Severity)
            .ThenBy(f => f.RuleId, StringComparer.Ordinal)
            .ThenBy(f => f.File, StringComparer.Ordinal)
            .ThenBy(f => f.Line)
            .Select((f, i) => f with { Number = i + 1 })
            .ToList();
        return run with
        {
            Rules = [.. runs.Select(r => r.RuleId)],
            Skipped = [.. same.Skipped.Where(s => keptIds.Any(id => s.StartsWith(id + " ", StringComparison.Ordinal)))
                .Concat(run.Skipped).Order(StringComparer.Ordinal)],
            Errors = [.. same.Errors.Where(e => RuleOf(e, keptIds) is not null).Concat(run.Errors.Where(e => RuleOf(e, lost) is null))],
            Findings = findings,
            Runs = runs,
            CostUsd = same.Runs is null ? same.CostUsd + run.CostUsd : runs.Any(ReviewCost.IsUnpriced) ? null : runs.Sum(r => r.CostUsd ?? 0m),
            Selection = SelectionOf(same.Selection, run.Selection, kept.Count),
            Imported = null,
        };
    }

    /// <summary>Failed calls that cost something count up while rule text and model stay (design D4).</summary>
    private static RuleRun Counted(RuleRun run, RuleRun? before)
    {
        if (run.Outcome != RuleOutcome.Error)
        {
            return run;
        }

        var earlier = before is { Outcome: RuleOutcome.Error } && before.RuleVersion == run.RuleVersion && before.Model == run.Model ? before.Attempts : 0;
        return run with { Attempts = earlier + (run.InputTokens + run.OutputTokens > 0 ? 1 : 0) };
    }

    /// <summary>The rule runs of a review; for one saved before they were recorded, from its rules, findings and errors.</summary>
    internal static IReadOnlyList<RuleRun> RunsOf(ReviewResult review) => review.Runs ?? [.. review.Rules.Select(id =>
    {
        var findings = review.Findings.Count(f => f.RuleId == id);
        var outcome = review.Errors.Any(e => e.StartsWith(id + ":", StringComparison.Ordinal)) ? RuleOutcome.Error
            : findings > 0 ? RuleOutcome.Finding
            : review.Skipped.Any(s => s.StartsWith(id + " ", StringComparison.Ordinal)) ? RuleOutcome.NotApplicable
            : RuleOutcome.Checked;
        return new RuleRun(id, outcome, findings, null, 0, 0, null);
    })];

    /// <summary>Severity, level and status do not change what the model was asked: they come from the rule as it is now.</summary>
    private static ReviewFinding AsNow(ReviewFinding finding, Dictionary<string, Rule> rules) => rules.TryGetValue(finding.RuleId, out var rule)
        ? finding with { RuleTitle = rule.Title, Level = rule.Level, Severity = rule.Severity, Status = rule.Status }
        : finding;

    private static string? RuleOf(string error, IReadOnlySet<string> rules) =>
        rules.FirstOrDefault(id => error.StartsWith(id + ":", StringComparison.Ordinal));

    /// <summary>What the review holds now. A single rule added to a review does not change its selection.</summary>
    private static string? SelectionOf(string? before, string? run, int kept)
    {
        const string single = "rule ";
        return kept == 0 || before is null || run is null || before == run || before.StartsWith(single, StringComparison.Ordinal) ? run ?? before
            : run.StartsWith(single, StringComparison.Ordinal) || before.Split(" + ").Contains(run) ? before
            : before + " + " + run;
    }
}

/// <summary>What a repeated review has to do (change rerun-missing-rules): the rules to run, how many keep their result, and how
/// many an automatic run leaves out because they failed too often.</summary>
public sealed record MissingRules(IReadOnlyList<Rule> Rules, int Kept, int GivenUp)
{
    /// <summary>" · 3 rules run, 38 kept · 1 rule failed 3 times, left out"; empty for a review that ran everything.</summary>
    public string Note => (Kept == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $" · {Rules.Count} {Word(Rules.Count)} run, {Kept} kept")) + GivenUpNote;

    /// <summary>" · 1 rule failed 3 times, left out", or empty.</summary>
    public string GivenUpNote => GivenUp == 0 ? ""
        : string.Create(CultureInfo.InvariantCulture, $" · {GivenUp} {Word(GivenUp)} failed {ReviewSchedule.MaxAttempts} times, left out");

    private static string Word(int count) => count == 1 ? "rule" : "rules";
}
