using System.Globalization;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>What planned model calls will cost (change add-web-cost-estimate, design D1): the most calls and an estimate in
/// USD from the project's own earlier calls, never 0 when nothing is known.</summary>
/// <param name="Calls">The most model calls of the planned work.</param>
/// <param name="Usd">Estimate of the priced calls; null when no earlier call gives a basis.</param>
/// <param name="Basis">Earlier calls the estimate rests on; 0 without a basis.</param>
/// <param name="Unpriced">Planned calls of models without a price (counted, never added as 0).</param>
public sealed record CostEstimate(int Calls, decimal? Usd, int Basis, int Unpriced = 0)
{
    /// <summary>The fallback when the project has no priced call yet.</summary>
    public const string NoData = "no cost data yet – the first runs set it";

    /// <summary>"At most 12 model calls · about 0.42 USD", the fallback, or the calls without price.</summary>
    public string Text
    {
        get
        {
            if (Calls == 0)
            {
                return "No model call needed";
            }

            var calls = Calls == 1 ? "At most 1 model call" : string.Create(CultureInfo.InvariantCulture, $"At most {Calls} model calls");
            var unpriced = Unpriced == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{Unpriced} {(Unpriced == 1 ? "call" : "calls")} without price");
            if (Usd is { } usd)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{calls} · about {usd:0.00} USD") + (unpriced.Length == 0 ? "" : " + " + unpriced);
            }

            return calls + " · " + (Unpriced > 0 && Unpriced >= Calls ? unpriced : NoData);
        }
    }

    /// <summary>"From 37 earlier calls of this project", or null without a basis.</summary>
    public string? BasisText => Basis == 0 ? null
        : string.Create(CultureInfo.InvariantCulture, $"From {Basis} earlier {(Basis == 1 ? "call" : "calls")} of this project");

    /// <summary>Calls × the mean cost of the earlier priced calls that reached a model (reviews, the quality report).</summary>
    public static CostEstimate FromMean(int calls, IEnumerable<RuleRun> earlier)
    {
        ArgumentNullException.ThrowIfNull(earlier);
        var costs = earlier.Where(r => r.Outcome != RuleOutcome.NotApplicable && r.CostUsd is not null).Select(r => r.CostUsd!.Value).ToList();
        return new CostEstimate(calls, calls == 0 || costs.Count == 0 ? null : costs.Average() * calls, costs.Count);
    }

    /// <summary>Calls per model × the price of the model × the mean tokens of the earlier calls of that model, or of all
    /// earlier calls when the model has none (the gym). A model without a price makes its calls unpriced.</summary>
    public static CostEstimate ForModels(IReadOnlyDictionary<string, int> callsPerModel, IEnumerable<RuleRun> earlier,
        IReadOnlyDictionary<string, ModelPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(callsPerModel);
        ArgumentNullException.ThrowIfNull(earlier);
        ArgumentNullException.ThrowIfNull(prices);
        var runs = earlier.Where(r => r.Outcome != RuleOutcome.NotApplicable && r.InputTokens + r.OutputTokens > 0).ToList();
        var calls = callsPerModel.Values.Sum();
        var unpriced = 0;
        var basis = 0;
        decimal usd = 0;
        var known = true;
        foreach (var (model, count) in callsPerModel)
        {
            if (count == 0)
            {
                continue;
            }

            if (!prices.TryGetValue(model, out var price))
            {
                unpriced += count;
                continue;
            }

            var own = runs.Where(r => string.Equals(r.Model, model, StringComparison.Ordinal)).ToList();
            var tokens = own.Count > 0 ? own : runs;
            if (tokens.Count == 0)
            {
                known = false;
                continue;
            }

            basis += tokens.Count;
            usd += price.Cost((long)tokens.Average(r => r.InputTokens), (long)tokens.Average(r => r.OutputTokens)) * count;
        }

        var priced = calls - unpriced;
        decimal? total = priced == 0 || !known ? null : usd;
        return new CostEstimate(calls, total, total is null ? 0 : Math.Min(basis, runs.Count), unpriced);
    }
}
