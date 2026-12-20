using Yaar.Core.Stats;

namespace Yaar.Application.Tests;

/// <summary>Costs of all projects of YAAR Web (change add-web-costs, design D2): a rule repository counts once.</summary>
public sealed class CostSumTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static CostReport Report(decimal month, decimal year, decimal? expected, int unpriced = 0)
    {
        var running = new MonthCost(2026, 12, new CostLine(month, 0m, 3, unpriced), 0, 0, [], true, null);
        var current = new YearCost(2026, new CostLine(year, 0m, 10, unpriced), null, expected is { } e ? new Projection(e, 0m) : null, true, false, [running]);
        return new CostReport([current], null, new DevelopmentCost(0, 0, 0m, null, null, 0, null), true, null, [], Now);
    }

    [Fact]
    public void Projects_of_one_rule_repository_count_once_and_are_marked()
    {
        var sum = CostSum.Of([
            ("alpha", "https://dev.example.local/org/rules", Report(2m, 20m, 30m)),
            ("beta", "https://dev.example.local/org/rules/", Report(2m, 20m, 30m)),
            ("gamma", "https://dev.example.local/org/other-rules", Report(1m, 5m, 8m, unpriced: 2)),
        ]);

        Assert.Equal(3m, sum.MonthUsd);
        Assert.Equal(25m, sum.YearUsd);
        Assert.Equal(38m, sum.ExpectedYearUsd);
        Assert.Equal(2, sum.CallsWithoutPrice);
        Assert.Equal(new[] { "beta" }, sum.Rows.Single(r => r.Project == "alpha").SharedWith);
        Assert.Empty(sum.Rows.Single(r => r.Project == "gamma").SharedWith);
    }

    [Fact]
    public void Without_a_projection_the_expected_sum_is_unknown_not_zero()
    {
        var sum = CostSum.Of([("alpha", "https://dev.example.local/org/rules", Report(2m, 20m, null))]);

        Assert.Null(sum.ExpectedYearUsd);
        Assert.Null(sum.Rows[0].ExpectedYearUsd);
    }

    [Fact]
    public void No_project_is_an_empty_sum()
    {
        var sum = CostSum.Of([]);

        Assert.Empty(sum.Rows);
        Assert.Equal(0m, sum.YearUsd);
    }
}
