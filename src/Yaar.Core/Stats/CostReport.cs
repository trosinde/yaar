using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Core.Stats;

/// <summary>The model calls of one model in one gym result: when it ran, how many calls, how many without a price, and
/// what the priced ones cost (change add-direct-push, design D6).</summary>
public sealed record TrainingRun(string RuleId, DateTimeOffset Started, string Model, int Calls, int CallsWithoutPrice, decimal CostUsd);

/// <summary>When a rule file first appeared on the rule branch and when it was first <c>released</c> (design D10).</summary>
public sealed record RuleLife(string RuleId, DateTimeOffset? Created, DateTimeOffset? Released);

/// <summary>Cost of rule execution and training of one period, rule or model.</summary>
/// <param name="ReviewedPullRequests">Reviews (usage records); for a rule the reviews it applied to.</param>
/// <param name="CallsWithoutPrice">Model calls counted but not priced, such as GitHub Copilot models.</param>
/// <param name="NotReleasedExecutionUsd">The part of <paramref name="ExecutionUsd"/> spent on rules that were
/// <c>observe</c> or <c>draft</c> when they ran (change fix-costs-count-every-call).</param>
public sealed record CostLine(decimal ExecutionUsd, decimal TrainingUsd, int ReviewedPullRequests, int CallsWithoutPrice, decimal NotReleasedExecutionUsd = 0m)
{
    public static readonly CostLine Zero = new(0m, 0m, 0, 0);

    /// <summary>Execution on rules that were <c>released</c> when they ran.</summary>
    public decimal ReleasedExecutionUsd => ExecutionUsd - NotReleasedExecutionUsd;

    public decimal TotalUsd => ExecutionUsd + TrainingUsd;

    /// <summary>Execution cost per reviewed pull request; null without reviews.</summary>
    public decimal? PerPullRequest => ReviewedPullRequests == 0 ? null : decimal.Round(ExecutionUsd / ReviewedPullRequests, 4);

    public CostLine Plus(CostLine other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new(ExecutionUsd + other.ExecutionUsd, TrainingUsd + other.TrainingUsd, ReviewedPullRequests + other.ReviewedPullRequests,
            CallsWithoutPrice + other.CallsWithoutPrice, NotReleasedExecutionUsd + other.NotReleasedExecutionUsd);
    }
}

/// <summary>Execution and training of a projection; marked as forecast wherever it is shown.</summary>
public sealed record Projection(decimal ExecutionUsd, decimal TrainingUsd)
{
    public decimal TotalUsd => ExecutionUsd + TrainingUsd;
}

public sealed record ModelCost(string Model, CostLine Cost);

public sealed record RuleCost(string RuleId, CostLine Cost, IReadOnlyList<ModelCost> Models);

/// <summary>A month: cost, rules created and released in it, and its rules. <paramref name="Running"/> is the month of
/// today; <paramref name="Expected"/> its projection to the month's end.</summary>
public sealed record MonthCost(int Year, int Month, CostLine Cost, int RulesCreated, int RulesReleased, IReadOnlyList<RuleCost> Rules, bool Running, Projection? Expected)
{
    public string Label => new DateTime(Year, Month, 1, 0, 0, 0, DateTimeKind.Unspecified).ToString("MMM yyyy", CultureInfo.InvariantCulture) + (Running ? "*" : "");
}

/// <summary>A year: past years carry actual cost only; the running year also the projection of the remaining months and
/// the expected total; the next year only a projection (design D9).</summary>
public sealed record YearCost(int Year, CostLine Actual, Projection? Rest, Projection? Expected, bool Running, bool Projected, IReadOnlyList<MonthCost> Months);

/// <summary>Rule development: rules created and released, training cost and the means per rule (design D10).</summary>
/// <param name="RecentRulesPerMonth">New rules per month in the last three full months.</param>
/// <param name="RecentPerCreatedRule">Training cost per created rule in the last three full months.</param>
public sealed record DevelopmentCost(int Created, int Released, decimal TrainingUsd, decimal? PerCreatedRule, decimal? PerReleasedRule,
    double RecentRulesPerMonth, decimal? RecentPerCreatedRule);

/// <summary>The cost overview of the team (change add-direct-push, designs D6 to D10): execution and training apart,
/// years → months → rules → models, projections and rule development.</summary>
/// <param name="EnoughData">At least 14 days of records: below, no projection is shown.</param>
/// <param name="PlannedRules">New rules planned for the next year, when the owner entered a number.</param>
public sealed record CostReport(
    IReadOnlyList<YearCost> Years, Projection? NextMonth, DevelopmentCost Development, bool EnoughData, int? PlannedRules,
    IReadOnlyList<string> RecentlyReleased, DateTimeOffset Today)
{
    /// <summary>What the overview does not contain (owner decision 19.12.2026).</summary>
    public const string NotIncluded =
        "Not included: grouping review comments into rule candidates in OpenCode (Train › New rules) runs outside YAAR; only measuring the drafts in the gym is counted.";

    public const string Estimate = "Estimates: tokens × price list of models.json, also for calls that ran before their model had a price. Calls without a price (GitHub Copilot models, models missing in the list) are counted, never added as 0.";

    /// <summary>Calls without a price per model over the whole data, the most first (change fix-costs-count-every-call).</summary>
    public IReadOnlyList<(string Model, int Calls)> Unpriced { get; init; } = [];

    /// <summary>"37 calls without price: vendor/model-x (30), copilot/gpt-5 (7) – set prices in Settings › Models › Update
    /// pricing", or null when every call has a price.</summary>
    public string? UnpricedText => Unpriced.Count == 0 ? null : string.Create(CultureInfo.InvariantCulture,
        $"{CostText.Rest(Unpriced.Sum(u => u.Calls))[3..]}: {string.Join(", ", Unpriced.Select(u => u.Model + " (" + u.Calls.ToString(CultureInfo.InvariantCulture) + ")"))} – GitHub Copilot calls are billed by the plan; other models get a price in Settings › Models › Update pricing.");

    public YearCost? RunningYear => Years.FirstOrDefault(y => y.Running);

    public YearCost? NextYear => Years.FirstOrDefault(y => y.Projected);

    /// <summary>Builds the overview from the usage records, the gym runs and the rule lives, as of <paramref name="today"/>.
    /// Every call counts, whatever its kind and the status of its rule. <paramref name="price"/> prices a call that has no
    /// stored cost from its tokens; <paramref name="status"/> gives the current status of a rule for entries written
    /// without one (change fix-costs-count-every-call).</summary>
    public static CostReport Build(
        IEnumerable<UsageRecord> records, IEnumerable<TrainingRun> trainings, IEnumerable<RuleLife> rules, DateTimeOffset today, int? plannedRules = null,
        Func<string, ModelPrice?>? price = null, Func<string, string?>? status = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(trainings);
        ArgumentNullException.ThrowIfNull(rules);
        var reviews = records.GroupBy(r => r.Id, StringComparer.Ordinal).Select(g => g.First()).ToList();
        var unpricedModels = new Dictionary<string, int>(StringComparer.Ordinal);
        var runs = trainings.ToList();
        var lives = rules.ToList();
        var todayMonth = (today.Year, today.Month);

        // Rows of one month: (rule, model) → cost.
        var cells = new Dictionary<(int Year, int Month), Dictionary<(string Rule, string Model), CostLine>>();
        var reviewCount = new Dictionary<(int, int), int>();
        var ruleReviews = new Dictionary<(int, int, string), int>();
        void Add((int, int) month, string rule, string model, CostLine line)
        {
            if (!cells.TryGetValue(month, out var map))
            {
                cells[month] = map = new();
            }

            map[(rule, model)] = map.TryGetValue((rule, model), out var old) ? old.Plus(line) : line;
        }

        foreach (var review in reviews)
        {
            var month = (review.Time.Year, review.Time.Month);
            // A single-rule run is a rule test, not a reviewed pull request; its cost still counts below.
            // Neither is a record without rules: findings grouped afterwards (change add-finding-groups).
            if (review.Kind != UsageRecord.RuleTestKind && review.Rules.Count > 0)
            {
                reviewCount[month] = reviewCount.GetValueOrDefault(month) + 1;
                foreach (var id in review.Rules.Where(e => e.Outcome != RuleOutcome.NotApplicable).Select(e => e.Id).Distinct(StringComparer.Ordinal))
                {
                    ruleReviews[(month.Year, month.Month, id)] = ruleReviews.GetValueOrDefault((month.Year, month.Month, id)) + 1;
                }
            }

            foreach (var entry in review.Rules.Where(e => e.Outcome != RuleOutcome.NotApplicable).Concat(review.Grouping is { } grouping ? [grouping] : []))
            {
                var cost = entry.CostUsd ?? PriceOf(entry.Model, entry.InputTokens, entry.OutputTokens, price);
                // An error without tokens never reached the model: nothing to pay, nothing to price.
                var unpriced = cost is null && entry.Model is not null && !(entry.Outcome == RuleOutcome.Error && entry.InputTokens + entry.OutputTokens == 0);
                if (unpriced)
                {
                    unpricedModels[entry.Model!] = unpricedModels.GetValueOrDefault(entry.Model!) + 1;
                }

                var wasReleased = string.Equals(entry.Status ?? status?.Invoke(entry.Id), "released", StringComparison.OrdinalIgnoreCase);
                Add(month, entry.Id, entry.Model ?? "none", new CostLine(cost ?? 0m, 0m, 0, unpriced ? 1 : 0, wasReleased ? 0m : cost ?? 0m));
            }
        }

        foreach (var run in runs)
        {
            if (run.CallsWithoutPrice > 0)
            {
                unpricedModels[run.Model] = unpricedModels.GetValueOrDefault(run.Model) + run.CallsWithoutPrice;
            }

            Add((run.Started.Year, run.Started.Month), run.RuleId, run.Model, new CostLine(0m, run.CostUsd, 0, run.CallsWithoutPrice));
        }

        var created = lives.Select(l => l.Created).OfType<DateTimeOffset>().GroupBy(d => (d.Year, d.Month)).ToDictionary(g => g.Key, g => g.Count());
        var released = lives.Select(l => l.Released).OfType<DateTimeOffset>().GroupBy(d => (d.Year, d.Month)).ToDictionary(g => g.Key, g => g.Count());

        var first = reviews.Select(r => r.Time).Concat(runs.Select(r => r.Started)).DefaultIfEmpty(today).Min();
        var enough = (today - first).TotalDays >= 14;
        var months = new List<MonthCost>();
        for (var m = new DateTime(first.Year, first.Month, 1, 0, 0, 0, DateTimeKind.Unspecified); m <= new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Unspecified); m = m.AddMonths(1))
        {
            var key = (m.Year, m.Month);
            var map = cells.GetValueOrDefault(key) ?? new Dictionary<(string Rule, string Model), CostLine>();
            var ruleCosts = map.GroupBy(c => c.Key.Rule, StringComparer.Ordinal)
                .Select(g =>
                {
                    var models = g.Select(c => new ModelCost(c.Key.Model, c.Value)).OrderByDescending(x => x.Cost.TotalUsd).ToList();
                    var sum = models.Aggregate(CostLine.Zero, (a, x) => a.Plus(x.Cost));
                    return new RuleCost(g.Key, sum with { ReviewedPullRequests = ruleReviews.GetValueOrDefault((m.Year, m.Month, g.Key)) }, models);
                })
                .OrderByDescending(r => r.Cost.TotalUsd).ThenBy(r => r.RuleId, StringComparer.Ordinal)
                .ToList();
            var total = ruleCosts.Aggregate(CostLine.Zero, (a, r) => a.Plus(r.Cost with { ReviewedPullRequests = 0 })) with { ReviewedPullRequests = reviewCount.GetValueOrDefault(key) };
            var running = key == todayMonth;
            months.Add(new MonthCost(m.Year, m.Month, total, created.GetValueOrDefault(key), released.GetValueOrDefault(key), ruleCosts, running, null));
        }

        // The last three full months (only months since the first record count).
        var full = months.Where(x => !x.Running).TakeLast(3).ToList();
        var executionMean = full.Count == 0 ? 0m : full.Average(x => x.Cost.ExecutionUsd);
        var trainingMean = full.Count == 0 ? 0m : full.Average(x => x.Cost.TrainingUsd);
        var recentCreated = full.Sum(x => x.RulesCreated);
        var recentRulesPerMonth = full.Count == 0 ? 0 : (double)recentCreated / full.Count;
        decimal? recentPerRule = recentCreated == 0 ? null : decimal.Round(full.Sum(x => x.Cost.TrainingUsd) / recentCreated, 4);
        var trainingPerMonth = recentPerRule is { } per ? per * (decimal)recentRulesPerMonth : trainingMean;

        Projection? nextMonth = enough ? new(Round(executionMean), Round(trainingPerMonth)) : null;
        if (enough && months.Count > 0 && months[^1].Running)
        {
            var current = months[^1];
            var days = DateTime.DaysInMonth(today.Year, today.Month);
            var factor = (decimal)days / Math.Max(1, today.Day);
            months[^1] = current with { Expected = new(Round(current.Cost.ExecutionUsd * factor), Round(current.Cost.TrainingUsd * factor)) };
        }

        var years = new List<YearCost>();
        foreach (var group in months.GroupBy(x => x.Year))
        {
            var list = group.ToList();
            var actual = list.Aggregate(CostLine.Zero, (a, x) => a.Plus(x.Cost));
            var isRunning = group.Key == today.Year;
            Projection? rest = null;
            Projection? expected = null;
            if (isRunning && enough)
            {
                var current = list.FirstOrDefault(x => x.Running);
                var remainingMonths = 12 - today.Month;
                var restExecution = (current?.Expected?.ExecutionUsd ?? 0m) - (current?.Cost.ExecutionUsd ?? 0m) + remainingMonths * executionMean;
                var restTraining = (current?.Expected?.TrainingUsd ?? 0m) - (current?.Cost.TrainingUsd ?? 0m) + remainingMonths * trainingPerMonth;
                rest = new(Round(restExecution), Round(restTraining));
                expected = new(Round(actual.ExecutionUsd + restExecution), Round(actual.TrainingUsd + restTraining));
            }

            years.Add(new YearCost(group.Key, actual, rest, expected, isRunning, false, list));
        }

        if (enough)
        {
            var nextTraining = plannedRules is { } planned && recentPerRule is { } perRule ? planned * perRule : 12 * trainingPerMonth;
            years.Add(new YearCost(today.Year + 1, CostLine.Zero, null, new(Round(12 * executionMean), Round(nextTraining)), false, true, []));
        }

        var trainingTotal = runs.Sum(r => r.CostUsd);
        var createdCount = lives.Count(l => l.Created is not null);
        var releasedCount = lives.Count(l => l.Released is not null);
        var development = new DevelopmentCost(createdCount, releasedCount, trainingTotal,
            createdCount == 0 ? null : decimal.Round(trainingTotal / createdCount, 4),
            releasedCount == 0 ? null : decimal.Round(trainingTotal / releasedCount, 4),
            recentRulesPerMonth, recentPerRule);
        var recentlyReleased = lives.Where(l => l.Released is { } r && today - r <= TimeSpan.FromDays(30)).Select(l => l.RuleId).Order(StringComparer.Ordinal).ToList();
        years.Reverse();
        return new CostReport(years, nextMonth, development, enough, plannedRules, recentlyReleased, today)
        {
            Unpriced = [.. unpricedModels.OrderByDescending(u => u.Value).ThenBy(u => u.Key, StringComparer.Ordinal).Select(u => (u.Key, u.Value))],
        };
    }

    private static decimal Round(decimal value) => decimal.Round(value, 2);

    /// <summary>The cost of a call from its tokens with today's price list; null without model, tokens or price.</summary>
    private static decimal? PriceOf(string? model, long input, long output, Func<string, ModelPrice?>? price) =>
        model is not null && input + output > 0 && price?.Invoke(model) is { } p ? p.Cost(input, output) : null;

    /// <summary>The cost of the model calls of one gym result file, one entry per model; null for a file that is not a
    /// result.</summary>
    /// <param name="price">Prices a run without stored cost from its tokens (change fix-costs-count-every-call).</param>
    public static IReadOnlyList<TrainingRun>? ParseResult(string json, Func<string, ModelPrice?>? price = null)
    {
        try
        {
            var node = JsonNode.Parse(json);
            if (node is null)
            {
                return null;
            }

            var rule = node["rule"]?.GetValue<string>();
            if (string.IsNullOrEmpty(rule)
                || !DateTimeOffset.TryParse(node["started"]?.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var started))
            {
                return null;
            }

            var list = new List<TrainingRun>();
            foreach (var model in node["models"]?.AsArray().OfType<JsonNode>() ?? [])
            {
                var runs = (model["cases"]?.AsArray().OfType<JsonNode>() ?? []).SelectMany(c => c["runs"]?.AsArray().OfType<JsonNode>() ?? []).ToList();
                var id = model["model"]?.GetValue<string>() ?? "unknown";
                var cost = 0m;
                var withoutPrice = 0;
                foreach (var run in runs)
                {
                    if (run["costUsd"] is JsonValue value && value.TryGetValue<decimal>(out var usd))
                    {
                        cost += usd;
                    }
                    else if (PriceOf(id, Tokens(run, "inputTokens"), Tokens(run, "outputTokens"), price) is { } later)
                    {
                        cost += later;
                    }
                    else
                    {
                        withoutPrice++;
                    }
                }

                list.Add(new TrainingRun(rule, started, id, runs.Count, withoutPrice, cost));
            }

            return list;
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static long Tokens(JsonNode run, string name) =>
        run[name] is JsonValue value && value.TryGetValue<long>(out var tokens) ? tokens : 0;

    /// <summary>The overview as Markdown: years, months with rules, rule development, the notes.</summary>
    public string ToMarkdown(string project)
    {
        var c = CultureInfo.InvariantCulture;
        var md = new StringBuilder();
        md.Append(c, $"# Costs · {project}\n\n").Append(c, $"As of {Today:yyyy-MM-dd}. {Estimate}\n\n");
        md.Append("| Year | Execution USD | Training USD | Total USD | Reviewed PRs | Calls without price |\n|---|---:|---:|---:|---:|---:|\n");
        foreach (var year in Years)
        {
            md.Append(c, $"| {YearLabel(year)} | {Amount(year, y => y.ExecutionUsd, l => l.ExecutionUsd)} | {Amount(year, y => y.TrainingUsd, l => l.TrainingUsd)} | {Amount(year, y => y.TotalUsd, l => l.TotalUsd)} | {(year.Projected ? "–" : year.Actual.ReviewedPullRequests.ToString(c))} | {(year.Projected ? "–" : year.Actual.CallsWithoutPrice.ToString(c))} |\n");
        }

        foreach (var year in Years.Where(y => !y.Projected))
        {
            md.Append(c, $"\n## {year.Year}\n\n| Month | Execution USD | Training USD | Total USD | Reviewed PRs | USD per PR | Rules created | Rules released |\n|---|---:|---:|---:|---:|---:|---:|---:|\n");
            foreach (var month in year.Months.AsEnumerable().Reverse())
            {
                var expectedExecution = month.Expected is { } e ? " (expected " + e.ExecutionUsd.ToString("0.00", c) + ")" : "";
                var expectedTraining = month.Expected is { } t ? " (expected " + t.TrainingUsd.ToString("0.00", c) + ")" : "";
                md.Append(c, $"| {month.Label} | {month.Cost.ExecutionUsd:0.00}{expectedExecution} | {month.Cost.TrainingUsd:0.00}{expectedTraining} | {month.Cost.TotalUsd:0.00} | {month.Cost.ReviewedPullRequests} | {(month.Cost.PerPullRequest is { } p ? p.ToString("0.00", c) : "–")} | {month.RulesCreated} | {month.RulesReleased} |\n");
            }
        }

        md.Append(c, $"\n## Rule development\n\n{Development.Created} rules created, {Development.Released} released, training {Development.TrainingUsd:0.00} USD. ")
            .Append(c, $"Per created rule {Usd(Development.PerCreatedRule)}, per released rule {Usd(Development.PerReleasedRule)}. ")
            .Append(c, $"Last three full months: {Development.RecentRulesPerMonth:0.#} new rules per month, {Usd(Development.RecentPerCreatedRule)} per created rule.\n\n");
        if (UnpricedText is { } unpriced)
        {
            md.Append(unpriced).Append("\n\n");
        }

        md.Append(NotIncluded).Append('\n');
        return md.ToString();
    }

    /// <summary>The overview as CSV: one line per year and per month, execution and training apart.</summary>
    public string ToCsv()
    {
        var c = CultureInfo.InvariantCulture;
        var csv = new StringBuilder("kind,period,execution_usd,training_usd,total_usd,reviewed_prs,calls_without_price,rules_created,rules_released\n");
        foreach (var year in Years)
        {
            var line = year.Expected ?? new Projection(year.Actual.ExecutionUsd, year.Actual.TrainingUsd);
            csv.Append(c, $"{(year.Projected ? "year-projection" : year.Running ? "year-expected" : "year")},{year.Year},{line.ExecutionUsd:0.00},{line.TrainingUsd:0.00},{line.TotalUsd:0.00},{year.Actual.ReviewedPullRequests},{year.Actual.CallsWithoutPrice},,\n");
            foreach (var month in year.Months)
            {
                csv.Append(c, $"month,{month.Year:0000}-{month.Month:00},{month.Cost.ExecutionUsd:0.00},{month.Cost.TrainingUsd:0.00},{month.Cost.TotalUsd:0.00},{month.Cost.ReviewedPullRequests},{month.Cost.CallsWithoutPrice},{month.RulesCreated},{month.RulesReleased}\n");
            }
        }

        return csv.ToString();
    }

    private static string YearLabel(YearCost year) => year.Year.ToString(CultureInfo.InvariantCulture) + (year.Projected ? " (projection)" : year.Running ? " (running)" : "");

    private static string Amount(YearCost year, Func<Projection, decimal> projected, Func<CostLine, decimal> actual)
    {
        var c = CultureInfo.InvariantCulture;
        return year.Projected ? projected(year.Expected!).ToString("0.00", c)
            : year.Expected is { } e ? actual(year.Actual).ToString("0.00", c) + " (expected " + projected(e).ToString("0.00", c) + ")"
            : actual(year.Actual).ToString("0.00", c);
    }

    private static string Usd(decimal? value) => value is { } v ? v.ToString("0.00", CultureInfo.InvariantCulture) + " USD" : "–";
}
