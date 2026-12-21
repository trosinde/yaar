using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Stats;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>A period of the performance page: reviews, pull requests, mean and longest time, cost.</summary>
public sealed record PerformancePeriodRow(string Period, string Reviews, string PullRequests, string MeanTime, string Longest, string Cost);

/// <summary>A rule of the performance page; <paramref name="Bar"/> is its mean time as part of the slowest rule's (0 to 1).</summary>
public sealed record PerformanceRuleRow(string RuleId, string Runs, string MeanTime, string Longest, string Share, string CostPerRun, string Findings,
    string LastFinding, string Mark, double Bar, bool Flagged);

/// <summary>Reporting › Performance (change add-performance-reporting, decision 122): reviews per day, week, month and year
/// with their time, and per rule time, cost per run and findings with the marks "removal candidate" and "expensive".
/// Read from the usage records the cost page counts; costs nothing.</summary>
public sealed class PerformancePageViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private readonly Project _project;
    private readonly Action? _open;
    private PerformanceReport? _report;
    private string? _problem;

    public PerformancePageViewModel(ManagerContext context, Project project, Action? open = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _project = project;
        _open = open;
        RefreshCommand = new RelayCommand(() => Reload(refresh: true));
        Reload(refresh: false);
    }

    public RelayCommand RefreshCommand { get; }

    public string? Problem { get => _problem; private set => Set(ref _problem, value); }

    public bool HasReport => _report is not null;

    /// <summary>"Data of 2026-12-21 10:05 · 412 reviews in the last year · 30 without time".</summary>
    public string DataText { get; private set; } = "";

    public IReadOnlyList<ReportCard> Cards { get; private set; } = [];

    public ObservableCollection<PerformancePeriodRow> Periods { get; } = [];

    public ObservableCollection<PerformanceRuleRow> Rules { get; } = [];

    /// <summary>How the marks are set, in words.</summary>
    public static string MarksText => string.Create(CultureInfo.InvariantCulture,
        $"Removal candidate: no finding in the last {PerformanceReport.RemovalRuns} runs. Expensive: the costliest or slowest tenth of the rules. Marks are hints; nothing changes by itself.");

    /// <summary>Reads the records; <paramref name="refresh"/> fetches the rule repository at once. Fetching runs as a job
    /// (decision 68); data read in the last minutes is shown without one.</summary>
    public void Reload(bool refresh)
    {
        Problem = null;
        var performance = _context.Performance;
        var project = _project;
        if (!refresh && CostService.IsFresh(project, DateTimeOffset.Now))
        {
            Loading = LoadLatest("Reading performance …", () => performance.Report(project, refresh: false, DateTimeOffset.Now), Show);
            return;
        }

        Loading = LoadAsJob(_context.Jobs, "Read performance of " + project.Name,
            (_, cancel) => performance.Report(project, refresh, DateTimeOffset.Now, cancel: cancel),
            Show, problem => Problem = problem, canStop: true, _open);
    }

    private void Show(PerformanceReport report)
    {
        _report = report;
        var c = CultureInfo.InvariantCulture;
        var week = report.Periods.First(p => p.Days == 7);
        var month = report.Periods.First(p => p.Days == 30);
        var candidates = report.Rules.Count(r => r.RemovalCandidate);
        var expensive = report.Rules.Count(r => r.Expensive);
        Cards =
        [
            new("Reviews this week", week.Reviews.ToString(c), string.Create(c, $"{week.PullRequests} pull requests · {month.Reviews} in 30 days")),
            new("Mean time of a review", PerformanceReport.Seconds(month.MeanSeconds), "last 30 days · longest " + PerformanceReport.Seconds(month.LongestSeconds)),
            new("Removal candidates", candidates.ToString(c), string.Create(c, $"of {report.Rules.Count} rules that ran")),
            new("Expensive rules", expensive.ToString(c), "costliest or slowest tenth"),
        ];
        DataText = string.Create(c, $"Data of {report.At.ToLocalTime():yyyy-MM-dd HH:mm} · {report.Records} reviews in the last year")
            + (report.WithoutTime > 0 ? string.Create(c, $" · {report.WithoutTime} recorded before times were measured") : "");

        Periods.Clear();
        foreach (var p in report.Periods)
        {
            Periods.Add(new PerformancePeriodRow(p.Name, p.Reviews.ToString(c), p.PullRequests.ToString(c), PerformanceReport.Seconds(p.MeanSeconds),
                PerformanceReport.Seconds(p.LongestSeconds), p.CostUsd is { } cost ? cost.ToString("0.00", c) + " USD" : "–"));
        }

        Rules.Clear();
        var slowest = report.Rules.Select(r => r.MeanSeconds ?? 0).DefaultIfEmpty(0).Max();
        foreach (var r in report.Rules)
        {
            Rules.Add(new PerformanceRuleRow(r.RuleId, r.Runs.ToString(c), PerformanceReport.Seconds(r.MeanSeconds), PerformanceReport.Seconds(r.LongestSeconds),
                r.Share is { } share ? (share * 100).ToString("0", c) + " %" : "–", r.CostPerRun is { } per ? per.ToString("0.0000", c) + " USD" : "–",
                r.Findings.ToString(c), r.LastFinding is { } last ? last.ToLocalTime().ToString("yyyy-MM-dd", c) : string.Create(c, $"none in {r.Runs} runs"),
                PerformanceReport.Mark(r), slowest <= 0 ? 0 : (r.MeanSeconds ?? 0) / slowest, r.RemovalCandidate || r.Expensive));
        }

        OnPropertyChanged(nameof(Cards));
        OnPropertyChanged(nameof(DataText));
        OnPropertyChanged(nameof(HasReport));
    }
}
