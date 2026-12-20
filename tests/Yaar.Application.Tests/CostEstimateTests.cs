using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Application.Tests;

/// <summary>The estimate before paid work (change add-web-cost-estimate, design D1 and D2).</summary>
public sealed class CostEstimateTests
{
    private static RuleRun Run(string? model, decimal? cost, long input = 1000, long output = 100, RuleOutcome outcome = RuleOutcome.Checked) =>
        new("DEMO-001", outcome, 0, model, input, output, cost);

    [Fact]
    public void Mean_of_the_priced_calls_times_the_calls()
    {
        var estimate = CostEstimate.FromMean(10, [Run("m", 0.01m), Run("m", 0.03m), Run(null, null, 0, 0, RuleOutcome.NotApplicable)]);

        Assert.Equal(0.2m, estimate.Usd);
        Assert.Equal(2, estimate.Basis);
        Assert.Equal("At most 10 model calls · about 0.20 USD", estimate.Text);
        Assert.Equal("From 2 earlier calls of this project", estimate.BasisText);
    }

    [Fact]
    public void Without_a_priced_call_there_is_no_usd_and_never_zero()
    {
        var estimate = CostEstimate.FromMean(3, []);

        Assert.Null(estimate.Usd);
        Assert.Null(estimate.BasisText);
        Assert.Equal("At most 3 model calls · " + CostEstimate.NoData, estimate.Text);
        Assert.DoesNotContain("0.00", estimate.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Gym_prices_each_model_with_its_own_tokens()
    {
        var prices = new Dictionary<string, ModelPrice>(StringComparer.Ordinal)
        {
            ["cheap"] = new(1m, 2m),
            ["dear"] = new(10m, 20m),
        };
        var calls = new Dictionary<string, int>(StringComparer.Ordinal) { ["cheap"] = 10, ["dear"] = 5 };

        // cheap: 1000 in, 100 out → 0.0012 per call; dear has no own calls and takes the mean of all (1000 / 100) → 0.012.
        var estimate = CostEstimate.ForModels(calls, [Run("cheap", 0.0012m)], prices);

        Assert.Equal(15, estimate.Calls);
        Assert.Equal(0.072m, estimate.Usd);
        Assert.Equal(0, estimate.Unpriced);
    }

    [Fact]
    public void A_model_without_price_is_counted_not_added()
    {
        var prices = new Dictionary<string, ModelPrice>(StringComparer.Ordinal) { ["cheap"] = new(1m, 2m) };
        var calls = new Dictionary<string, int>(StringComparer.Ordinal) { ["cheap"] = 10, ["copilot/x"] = 5 };

        var estimate = CostEstimate.ForModels(calls, [Run("cheap", 0.0012m)], prices);

        Assert.Equal(0.012m, estimate.Usd);
        Assert.Equal(5, estimate.Unpriced);
        Assert.Equal("At most 15 model calls · about 0.01 USD + 5 calls without price", estimate.Text);
    }

    [Fact]
    public void Only_unpriced_models_name_the_calls_without_price()
    {
        var calls = new Dictionary<string, int>(StringComparer.Ordinal) { ["copilot/x"] = 5 };

        var estimate = CostEstimate.ForModels(calls, [Run("copilot/x", null)], new Dictionary<string, ModelPrice>(StringComparer.Ordinal));

        Assert.Null(estimate.Usd);
        Assert.Equal("At most 5 model calls · 5 calls without price", estimate.Text);
    }

    [Fact]
    public void Gym_without_earlier_tokens_has_no_usd()
    {
        var prices = new Dictionary<string, ModelPrice>(StringComparer.Ordinal) { ["cheap"] = new(1m, 2m) };
        var calls = new Dictionary<string, int>(StringComparer.Ordinal) { ["cheap"] = 10 };

        var estimate = CostEstimate.ForModels(calls, [], prices);

        Assert.Null(estimate.Usd);
        Assert.Equal("At most 10 model calls · " + CostEstimate.NoData, estimate.Text);
    }
}
