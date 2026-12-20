using System.Globalization;
using Yaar.Core.Models;
using Yaar.Core.Review;
using Yaar.Core.Stats;

namespace Yaar.Core.Tests;

/// <summary>The cost overview of the team (change add-direct-push, designs D6 to D10). Synthetic numbers only.</summary>
public sealed class CostReportTests
{
    private static readonly DateTimeOffset Today = new(2027, 4, 10, 12, 0, 0, TimeSpan.Zero);

    private static UsageRecord Review(int month, int day, params (string Rule, string Model, decimal? Cost)[] rules) => new(
        Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture), new DateTimeOffset(2027, month, day, 8, 0, 0, TimeSpan.Zero), "local", "0.0.0-test",
        "https://dev.example.local/org/project/_git/rules", "abc", "https://dev.example.local/org/project/_git/app", month * 100 + day, "def",
        rules.Select(r => new UsageEntry(r.Rule, RuleOutcome.Checked, 0, r.Model, 1000, 100, r.Cost)).ToList());

    private static TrainingRun Training(int month, string rule, decimal cost, string model = "model-a", int withoutPrice = 0) =>
        new(rule, new DateTimeOffset(2027, month, 5, 8, 0, 0, TimeSpan.Zero), model, 10, withoutPrice, cost);

    private static RuleLife Created(string rule, int month, int? releasedMonth = null) => new(rule,
        new DateTimeOffset(2027, month, 2, 8, 0, 0, TimeSpan.Zero),
        releasedMonth is { } r ? new DateTimeOffset(2027, r, 2, 8, 0, 0, TimeSpan.Zero) : null);

    /// <summary>January 120, February 150, March 180, April 60 so far; training 6, 9, 6 with 2, 3, 2 new rules.</summary>
    private static CostReport Quarter(int? planned = null) => CostReport.Build(
        [Review(1, 10, ("DEMO-001", "model-a", 120m)), Review(2, 10, ("DEMO-001", "model-a", 150m)),
         Review(3, 10, ("DEMO-001", "model-a", 180m)), Review(4, 5, ("DEMO-001", "model-a", 60m))],
        [Training(1, "DEMO-010", 6m), Training(2, "DEMO-011", 9m), Training(3, "DEMO-012", 6m)],
        [Created("DEMO-010", 1, 2), Created("DEMO-011", 1, 3), Created("DEMO-012", 2, 3), Created("DEMO-013", 2), Created("DEMO-014", 2, 4),
         Created("DEMO-015", 3), Created("DEMO-016", 3)],
        Today, planned);

    [Fact]
    public void Forecast_extrapolates_running_month_and_averages_three_months()
    {
        var report = Quarter();

        var april = report.RunningYear!.Months[^1];
        Assert.True(april.Running);
        Assert.Equal(60m, april.Cost.ExecutionUsd);
        Assert.Equal(180m, april.Expected!.ExecutionUsd);
        Assert.Equal(150m, report.NextMonth!.ExecutionUsd);
        Assert.True(report.EnoughData);
    }

    [Fact]
    public void Year_expected_and_next_year_budget()
    {
        var report = Quarter();

        var year = report.RunningYear!;
        Assert.Equal(510m, year.Actual.ExecutionUsd);
        Assert.Equal(21m, year.Actual.TrainingUsd);
        // Rest: 120 for April plus 8 months × 150; training 8 months × 7 new rules … 7/3 per month × 3.00 USD.
        Assert.Equal(1320m, year.Rest!.ExecutionUsd);
        Assert.Equal(1830m, year.Expected!.ExecutionUsd);
        Assert.Equal(77m, year.Expected.TrainingUsd);
        var next = report.NextYear!;
        Assert.Equal(2028, next.Year);
        Assert.Equal(1800m, next.Expected!.ExecutionUsd);
        Assert.Equal(84m, next.Expected.TrainingUsd);
        Assert.Equal(new[] { 2028, 2027 }, report.Years.Select(y => y.Year));
    }

    [Fact]
    public void Training_budget_from_planned_rules()
    {
        var report = Quarter(planned: 60);

        Assert.Equal(180m, report.NextYear!.Expected!.TrainingUsd);
        Assert.Equal(1980m, report.NextYear.Expected.TotalUsd);
    }

    [Fact]
    public void Mean_training_cost_per_created_and_released_rule()
    {
        var development = Quarter().Development;

        Assert.Equal((7, 4, 21m), (development.Created, development.Released, development.TrainingUsd));
        Assert.Equal(3m, development.PerCreatedRule);
        Assert.Equal(5.25m, development.PerReleasedRule);
        Assert.Equal(3m, development.RecentPerCreatedRule);
        Assert.Equal(7 / 3.0, development.RecentRulesPerMonth, 3);
        Assert.Equal(new[] { "DEMO-014" }, Quarter().RecentlyReleased);
    }

    [Fact]
    public void No_forecast_below_14_days()
    {
        var report = CostReport.Build([Review(4, 2, ("DEMO-001", "model-a", 1m))], [], [], Today);

        Assert.False(report.EnoughData);
        Assert.Null(report.NextMonth);
        Assert.Null(report.NextYear);
        Assert.Null(report.RunningYear!.Expected);
        Assert.Null(report.RunningYear.Months[^1].Expected);
    }

    [Fact]
    public void Cascade_sums_match_on_every_level_and_calls_without_price_are_counted_not_priced()
    {
        var report = CostReport.Build(
            [Review(3, 1, ("DEMO-001", "model-a", 1.5m), ("DEMO-002", "model-b", 0.5m)),
             Review(3, 20, ("DEMO-001", "copilot/model-c", null), ("DEMO-001", "model-a", 1m))],
            [Training(3, "DEMO-001", 2m), Training(3, "DEMO-002", 0m, "copilot/model-c", withoutPrice: 10)],
            [], Today);

        var march = report.RunningYear!.Months.Single(m => m.Month == 3);
        Assert.Equal(2, march.Cost.ReviewedPullRequests);
        Assert.Equal(3m, march.Cost.ExecutionUsd);
        Assert.Equal(2m, march.Cost.TrainingUsd);
        Assert.Equal(11, march.Cost.CallsWithoutPrice);
        Assert.Equal(march.Cost.TotalUsd, march.Rules.Sum(r => r.Cost.TotalUsd));
        var demo1 = march.Rules.Single(r => r.RuleId == "DEMO-001");
        Assert.Equal(2, demo1.Cost.ReviewedPullRequests);
        Assert.Equal(demo1.Cost.TotalUsd, demo1.Models.Sum(m => m.Cost.TotalUsd));
        Assert.Equal(1, demo1.Models.Single(m => m.Model == "copilot/model-c").Cost.CallsWithoutPrice);
        Assert.Equal(1.5m, march.Cost.PerPullRequest);
        Assert.Equal(report.RunningYear.Actual.TotalUsd, report.RunningYear.Months.Sum(m => m.Cost.TotalUsd));
    }

    [Fact]
    public void Past_years_have_actual_cost_only()
    {
        var old = new UsageRecord("old", new DateTimeOffset(2026, 11, 3, 8, 0, 0, TimeSpan.Zero), "local", "0.0.0-test", "https://dev.example.local/org/project/_git/rules",
            "abc", "https://dev.example.local/org/project/_git/app", 1, "def", [new UsageEntry("DEMO-001", RuleOutcome.Checked, 0, "model-a", 1, 1, 4m)]);

        var report = CostReport.Build([old, Review(1, 10, ("DEMO-001", "model-a", 2m))], [], [], Today);

        var past = report.Years.Single(y => y.Year == 2026);
        Assert.False(past.Running);
        Assert.Null(past.Expected);
        Assert.Equal(4m, past.Actual.ExecutionUsd);
        Assert.Equal(new[] { 11, 12 }, past.Months.Select(m => m.Month));
        Assert.Equal(new[] { 2028, 2027, 2026 }, report.Years.Select(y => y.Year));
    }

    // Change fix-costs-count-every-call: every call counts, unknown is never 0.

    [Fact]
    public void Price_added_later_prices_old_calls()
    {
        // 1000 input and 100 output tokens at 2.00 / 10.00 USD per million: 0.003 USD.
        var report = CostReport.Build([Review(3, 1, ("DEMO-001", "model-new", null))], [], [], Today,
            price: model => model == "model-new" ? new ModelPrice(2m, 10m) : null);

        var march = report.RunningYear!.Months.Single(m => m.Month == 3);
        Assert.Equal(0.003m, march.Cost.ExecutionUsd);
        Assert.Equal(0, march.Cost.CallsWithoutPrice);
        Assert.Empty(report.Unpriced);
        Assert.Null(report.UnpricedText);
    }

    [Fact]
    public void Unpriced_calls_are_named_not_zero()
    {
        var report = CostReport.Build(
            [Review(3, 1, ("DEMO-001", "model-a", 1m), ("DEMO-002", "copilot/model-c", null)), Review(3, 2, ("DEMO-002", "copilot/model-c", null))],
            [Training(3, "DEMO-003", 0m, "vendor/model-x", withoutPrice: 4)], [], Today);

        Assert.Equal(new[] { ("vendor/model-x", 4), ("copilot/model-c", 2) }, report.Unpriced);
        Assert.StartsWith("6 calls without price: vendor/model-x (4), copilot/model-c (2)", report.UnpricedText, StringComparison.Ordinal);
        var year = report.RunningYear!.Actual;
        Assert.Equal("1.00 USD + 6 calls without price", CostText.Of(year.TotalUsd, year.CallsWithoutPrice));
        Assert.Contains("6 calls without price", report.ToMarkdown("demo"), StringComparison.Ordinal);
    }

    [Fact]
    public void Observe_rules_cost_money()
    {
        var observe = Review(3, 1, ("DEMO-001", "model-a", 2m)) with
        {
            Rules = [new UsageEntry("DEMO-001", RuleOutcome.Checked, 0, "model-a", 1000, 100, 2m, "observe"), new UsageEntry("DEMO-002", RuleOutcome.Finding, 1, "model-a", 1000, 100, 1m, "released")],
        };
        // Written before the status was kept: the current status counts.
        var old = Review(3, 2, ("DEMO-003", "model-a", 4m));

        var report = CostReport.Build([observe, old], [], [], Today, status: id => id == "DEMO-003" ? "observe" : null);

        var march = report.RunningYear!.Months.Single(m => m.Month == 3).Cost;
        Assert.Equal(7m, march.ExecutionUsd);
        Assert.Equal(6m, march.NotReleasedExecutionUsd);
        Assert.Equal(1m, march.ReleasedExecutionUsd);
    }

    [Fact]
    public void Rule_tests_count_as_execution_but_not_as_reviewed_pull_requests()
    {
        var review = Review(3, 1, ("DEMO-001", "model-a", 1m));
        var test = Review(3, 2, ("DEMO-002", "model-a", 0.5m)) with { Kind = UsageRecord.RuleTestKind };

        var report = CostReport.Build([review, test], [], [], Today);

        var march = report.RunningYear!.Months.Single(m => m.Month == 3);
        Assert.Equal(1.5m, march.Cost.ExecutionUsd);
        Assert.Equal(1, march.Cost.ReviewedPullRequests);
        Assert.Equal(0.5m, march.Rules.Single(r => r.RuleId == "DEMO-002").Cost.ExecutionUsd);
    }

    [Fact]
    public void Gym_run_without_cost_is_priced_from_its_tokens()
    {
        var runs = CostReport.ParseResult("""
            {"rule":"DEMO-001","started":"2027-03-05T08:00:00Z","models":[
              {"model":"model-new","cases":[{"name":"bad","runs":[{"inputTokens":1000,"outputTokens":100},{"inputTokens":1000,"outputTokens":100}]}]}]}
            """, model => model == "model-new" ? new ModelPrice(2m, 10m) : null);

        var run = Assert.Single(runs!);
        Assert.Equal((2, 0, 0.006m), (run.Calls, run.CallsWithoutPrice, run.CostUsd));
    }

    [Fact]
    public void Gym_result_is_read_per_model()
    {
        var runs = CostReport.ParseResult("""
            {"rule":"DEMO-001","started":"2027-03-05T08:00:00Z","models":[
              {"model":"model-a","costUsd":0.5,"cases":[{"name":"bad","runs":[{"costUsd":0.25},{"costUsd":0.25}]}]},
              {"model":"copilot/model-b","cases":[{"name":"bad","runs":[{"costUsd":null},{}]}]}]}
            """);

        Assert.NotNull(runs);
        Assert.Equal(new TrainingRun("DEMO-001", new DateTimeOffset(2027, 3, 5, 8, 0, 0, TimeSpan.Zero), "model-a", 2, 0, 0.5m), runs[0]);
        Assert.Equal((2, 2, 0m), (runs[1].Calls, runs[1].CallsWithoutPrice, runs[1].CostUsd));
        Assert.Null(CostReport.ParseResult("""{"records":[]}"""));
        Assert.Null(CostReport.ParseResult("not json"));
    }

    [Fact]
    public void Export_markdown_and_csv_match()
    {
        var report = Quarter();

        var markdown = report.ToMarkdown("demo");
        var csv = report.ToCsv().Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.Contains("| 2027 (running) | 510.00 (expected 1830.00) | 21.00 (expected 77.00) |", markdown, StringComparison.Ordinal);
        Assert.Contains("| 2028 (projection) | 1800.00 | 84.00 | 1884.00 |", markdown, StringComparison.Ordinal);
        Assert.Contains(CostReport.NotIncluded, markdown, StringComparison.Ordinal);
        Assert.Contains("year-expected,2027,1830.00,77.00,1907.00,4,0,,", csv);
        Assert.Contains("month,2027-03,180.00,6.00,186.00,1,0,2,2", csv);
    }
}
