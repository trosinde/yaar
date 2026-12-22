using System.Globalization;
using System.Text;
using Yaar.Core.Review;

namespace Yaar.Core.Stats;

/// <summary>Reviews of one period ending now: how many, how many pull requests, how long they took, what they cost.</summary>
/// <param name="Timed">Reviews with a recorded time; older records have none.</param>
public sealed record PerformancePeriod(string Name, int Days, int Reviews, int PullRequests, int Timed, double? MeanSeconds, double? LongestSeconds,
    decimal? CostUsd);

/// <summary>One rule over the last year: runs with a model call, time, cost per run, findings and the marks.</summary>
/// <param name="Share">Part of the time of all rules, 0 to 1; null without recorded times.</param>
/// <param name="RunsSinceFinding">Runs since the newest finding; all runs when it never found anything.</param>
public sealed record RulePerformance(
    string RuleId, int Runs, int Timed, double? MeanSeconds, double? LongestSeconds, double? Share, decimal? CostPerRun, int Findings,
    DateTimeOffset? LastFinding, int RunsSinceFinding, bool RemovalCandidate, bool Expensive);

/// <summary>Performance next to cost (change add-performance-reporting): reviews per day, week, month and year with their time,
/// and per rule time, cost, findings and the marks "removal candidate" and "expensive". Computed from the usage records,
/// costs nothing. A record without time says so and counts for the numbers it has. Reviews with the statistics switched off
/// count for the periods, not for the rules (they keep no outcome).</summary>
public sealed record PerformanceReport(DateTimeOffset At, IReadOnlyList<PerformancePeriod> Periods, IReadOnlyList<RulePerformance> Rules,
    int Records, int WithoutTime)
{
    /// <summary>A rule that found nothing in at least this many runs is a removal candidate.</summary>
    public const int RemovalRuns = 50;

    /// <summary>The most expensive or slowest tenth of the rules (at least one) is marked "expensive".</summary>
    public const double ExpensiveShare = 0.1;

    private static readonly (string Name, int Days)[] Windows = [("Day", 1), ("Week", 7), ("Month", 30), ("Year", 365)];

    /// <summary>The report of <paramref name="records"/> as of <paramref name="now"/>; rule tests are left out, records counted once.</summary>
    public static PerformanceReport Build(IEnumerable<UsageRecord> records, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(records);
        var reviews = records
            .Where(r => r.CountsForUsage || r.Kind == UsageRecord.CostOnlyKind)
            .Where(r => r.Rules.Count > 0)
            .DistinctBy(r => r.Id, StringComparer.Ordinal)
            .Where(r => r.Time <= now && r.Time > now.AddDays(-365))
            .OrderBy(r => r.Time)
            .ToList();

        var periods = Windows.Select(w =>
        {
            var inside = reviews.Where(r => r.Time > now.AddDays(-w.Days)).ToList();
            var timed = inside.Where(r => r.Seconds is not null).Select(r => r.Seconds!.Value).ToList();
            var priced = inside.SelectMany(r => r.Grouping is { } grouping ? r.Rules.Append(grouping) : r.Rules).Where(e => e.CostUsd is not null).ToList();
            return new PerformancePeriod(w.Name, w.Days, inside.Count, inside.Select(r => (r.Repository, r.PullRequest)).Distinct().Count(), timed.Count,
                timed.Count == 0 ? null : Math.Round(timed.Average(), 1), timed.Count == 0 ? null : timed.Max(),
                priced.Count == 0 ? null : priced.Sum(e => e.CostUsd!.Value));
        }).ToList();

        var runs = reviews
            .Where(r => r.CountsForUsage)
            .SelectMany(r => r.Rules.Where(e => e.Outcome != RuleOutcome.NotApplicable).Select(e => (r.Time, Entry: e)))
            .GroupBy(x => x.Entry.Id, StringComparer.Ordinal)
            .ToList();
        var allSeconds = runs.SelectMany(g => g).Where(x => x.Entry.Seconds is not null).Sum(x => x.Entry.Seconds!.Value);
        var rows = runs.Select(g =>
        {
            var list = g.OrderByDescending(x => x.Time).ToList();
            var seconds = list.Where(x => x.Entry.Seconds is not null).Select(x => x.Entry.Seconds!.Value).ToList();
            var priced = list.Where(x => x.Entry.CostUsd is not null).Select(x => x.Entry.CostUsd!.Value).ToList();
            var newest = list.FindIndex(x => x.Entry.Findings > 0 || x.Entry.Outcome == RuleOutcome.Finding);
            var since = newest < 0 ? list.Count : newest;
            return new RulePerformance(g.Key, list.Count, seconds.Count,
                seconds.Count == 0 ? null : Math.Round(seconds.Average(), 1), seconds.Count == 0 ? null : seconds.Max(),
                seconds.Count == 0 || allSeconds <= 0 ? null : Math.Round(seconds.Sum() / allSeconds, 3),
                priced.Count == 0 ? null : Math.Round(priced.Average(), 4), list.Sum(x => x.Entry.Findings),
                newest < 0 ? null : list[newest].Time, since, since >= RemovalRuns, false);
        }).ToList();

        var top = Math.Max(1, (int)Math.Ceiling(rows.Count * ExpensiveShare));
        var byCost = rows.Where(r => r.CostPerRun is not null).OrderByDescending(r => r.CostPerRun).Take(top).Select(r => r.RuleId);
        var bySeconds = rows.Where(r => r.MeanSeconds is not null).OrderByDescending(r => r.MeanSeconds).Take(top).Select(r => r.RuleId);
        var expensive = byCost.Concat(bySeconds).ToHashSet(StringComparer.Ordinal);
        rows = [.. rows.Select(r => r with { Expensive = rows.Count > 1 && expensive.Contains(r.RuleId) })
            .OrderByDescending(r => r.MeanSeconds ?? -1).ThenBy(r => r.RuleId, StringComparer.Ordinal)];
        return new PerformanceReport(now, periods, rows, reviews.Count, reviews.Count(r => r.Seconds is null));
    }

    /// <summary>The report as Markdown, as the command line prints it.</summary>
    public string ToMarkdown()
    {
        var text = new StringBuilder("# Performance\n\n| Period | Reviews | Pull requests | Mean time | Longest | Cost |\n|---|---|---|---|---|---|\n");
        foreach (var p in Periods)
        {
            text.Append(string.Create(CultureInfo.InvariantCulture,
                $"| {p.Name} | {p.Reviews} | {p.PullRequests} | {Seconds(p.MeanSeconds)} | {Seconds(p.LongestSeconds)} | {Usd(p.CostUsd)} |\n"));
        }

        if (WithoutTime > 0)
        {
            text.Append(string.Create(CultureInfo.InvariantCulture, $"\n{WithoutTime} of {Records} reviews were recorded before times were measured: no time recorded.\n"));
        }

        text.Append("\n## Rules (last year)\n\n| Rule | Runs | Mean time | Longest | Share of time | Cost per run | Findings | Runs since a finding | Mark |\n|---|---|---|---|---|---|---|---|---|\n");
        foreach (var r in Rules)
        {
            text.Append(string.Create(CultureInfo.InvariantCulture,
                $"| {r.RuleId} | {r.Runs} | {Seconds(r.MeanSeconds)} | {Seconds(r.LongestSeconds)} | {(r.Share is { } s ? (s * 100).ToString("0", CultureInfo.InvariantCulture) + " %" : "–")} | {Usd(r.CostPerRun)} | {r.Findings} | {r.RunsSinceFinding} | {Mark(r)} |\n"));
        }

        text.Append(string.Create(CultureInfo.InvariantCulture,
            $"\nRemoval candidate: no finding in the last {RemovalRuns} runs. Expensive: the costliest or slowest tenth of the rules. Marks are hints; the rule stays as it is.\n"));
        return text.ToString();
    }

    /// <summary>"removal candidate", "expensive", both or "".</summary>
    public static string Mark(RulePerformance rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return string.Join(" · ", new[] { rule.RemovalCandidate ? "removal candidate" : null, rule.Expensive ? "expensive" : null }.OfType<string>());
    }

    /// <summary>"12.5 s", "2.1 min" or "no time recorded".</summary>
    public static string Seconds(double? seconds) => seconds switch
    {
        null => "no time recorded",
        >= 120 => (seconds.Value / 60).ToString("0.0", CultureInfo.InvariantCulture) + " min",
        _ => seconds.Value.ToString("0.0", CultureInfo.InvariantCulture) + " s",
    };

    private static string Usd(decimal? usd) => usd is { } value ? value.ToString("0.00##", CultureInfo.InvariantCulture) + " USD" : "–";
}
