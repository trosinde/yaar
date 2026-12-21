using Yaar.Core.Review;
using Yaar.Core.Stats;

namespace Yaar.Core.Tests;

/// <summary>Performance of reviews and rules from the usage records (change add-performance-reporting).</summary>
public sealed class PerformanceReportTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    private static UsageRecord Record(int number, DateTimeOffset time, double? seconds, params UsageEntry[] rules) =>
        new(number.ToString(System.Globalization.CultureInfo.InvariantCulture), time, "local", "1.0.0", "https://dev.example.local/rules", null,
            "https://dev.example.local/app", 100 + (number % 3), "abc", rules) { Seconds = seconds };

    private static UsageEntry Run(string id, double? seconds, decimal cost, int findings = 0) =>
        new(id, findings > 0 ? RuleOutcome.Finding : RuleOutcome.Checked, findings, "model-a", 1000, 100, cost, "released", seconds);

    [Fact]
    public void Periods_count_reviews_pull_requests_and_times()
    {
        UsageRecord[] records =
        [
            Record(1, Now.AddHours(-2), 30, Run("DEMO-001", 10, 0.01m)),
            Record(2, Now.AddDays(-3), 60, Run("DEMO-001", 20, 0.01m)),
            Record(3, Now.AddDays(-20), null, Run("DEMO-001", null, 0.01m)),
            Record(4, Now.AddDays(-400), 99, Run("DEMO-001", 50, 0.01m)),
            Record(5, Now.AddDays(-10), 5) with { Kind = UsageRecord.RuleTestKind },
        ];

        var report = PerformanceReport.Build(records, Now);

        Assert.Equal(new[] { "Day", "Week", "Month", "Year" }, report.Periods.Select(p => p.Name));
        Assert.Equal((1, 1, 30.0, 30.0), (report.Periods[0].Reviews, report.Periods[0].PullRequests, report.Periods[0].MeanSeconds, report.Periods[0].LongestSeconds));
        Assert.Equal((2, 2, 45.0, 60.0), (report.Periods[1].Reviews, report.Periods[1].PullRequests, report.Periods[1].MeanSeconds, report.Periods[1].LongestSeconds));
        Assert.Equal((3, 2), (report.Periods[2].Reviews, report.Periods[2].Timed));
        Assert.Equal((3, 1), (report.Records, report.WithoutTime));
        var rule = Assert.Single(report.Rules);
        Assert.Equal((3, 2, 15.0, 20.0, 1.0), (rule.Runs, rule.Timed, rule.MeanSeconds, rule.LongestSeconds, rule.Share));
        Assert.Contains("no time recorded", report.ToMarkdown(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_rule_without_findings_in_many_runs_is_a_removal_candidate_and_the_slowest_tenth_is_expensive()
    {
        var records = Enumerable.Range(0, PerformanceReport.RemovalRuns).Select(i => Record(i, Now.AddHours(-i - 1), 60,
            Run("DEMO-001", 5, 0.001m, findings: i == PerformanceReport.RemovalRuns - 1 ? 1 : 0),
            Run("DEMO-002", 40, 0.05m, findings: i % 2),
            Run("DEMO-003", 4, 0.001m))).ToList();

        var report = PerformanceReport.Build(records, Now);

        var rules = report.Rules.ToDictionary(r => r.RuleId, StringComparer.Ordinal);
        Assert.Equal(new[] { "DEMO-002", "DEMO-001", "DEMO-003" }, report.Rules.Select(r => r.RuleId));
        Assert.True(rules["DEMO-003"].RemovalCandidate);
        Assert.Null(rules["DEMO-003"].LastFinding);
        Assert.False(rules["DEMO-001"].RemovalCandidate);
        Assert.Equal(PerformanceReport.RemovalRuns - 1, rules["DEMO-001"].RunsSinceFinding);
        Assert.True(rules["DEMO-002"].Expensive);
        Assert.False(rules["DEMO-001"].Expensive);
        Assert.Equal("removal candidate", PerformanceReport.Mark(rules["DEMO-003"]));
        Assert.Equal(0.05m, rules["DEMO-002"].CostPerRun);
    }

    [Fact]
    public void Rules_not_asked_do_not_count_as_runs()
    {
        var notAsked = new UsageEntry("DEMO-009", RuleOutcome.NotApplicable, 0, null, 0, 0, 0m);

        var report = PerformanceReport.Build([Record(1, Now.AddHours(-1), 10, Run("DEMO-001", 3, 0.01m), notAsked)], Now);

        Assert.Equal("DEMO-001", Assert.Single(report.Rules).RuleId);
        Assert.False(report.Rules[0].Expensive);
    }
}
