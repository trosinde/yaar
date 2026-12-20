using System.Collections.ObjectModel;
using System.Globalization;
using Yade.Application;
using Yade.Core;
using Yade.Core.Stats;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>A year of the cost overview as the table shows it.</summary>
public sealed record CostYearRow(string Year, string Execution, string Training, string Total, string PullRequests, string Note, YearCost Source);

/// <summary>A month of the selected year.</summary>
public sealed record CostMonthRow(string Month, string Execution, string Training, string Total, string PullRequests, string PerPullRequest,
    string Created, string Released, string WithoutPrice, MonthCost Source);

/// <summary>A month in the chart (board "Reporting · Costs", change fix-costs-count-every-call): execution and training as
/// parts of the widest bar (0 to 1), the expected total of the running month as an outline, a mark for calls without price.</summary>
/// <param name="Value">"143.63 + 21.10 = 164.73 USD", with "→ 380.00 expected" for the running month.</param>
public sealed record CostBarRow(string Label, string Value, double Execution, double Training, double Expected, bool Unpriced, string Tooltip, MonthCost? Source)
{
    /// <summary>True for the forecast of the next month: drawn as outline only.</summary>
    public bool Forecast => Source is null;

    /// <summary>"+ 15 calls without price" next to the bar, empty when every call has a price.</summary>
    public string UnpricedText => Source is { Cost.CallsWithoutPrice: > 0 } m ? CostText.Rest(m.Cost.CallsWithoutPrice).Trim() : "";
}

/// <summary>A rule of the selected month with its models.</summary>
public sealed record CostRuleRow(string RuleId, string Execution, string Training, string Total, string PullRequests, string Models);

/// <summary>Reporting › Costs (change add-direct-push, designs D6 to D10): execution and training of the whole team,
/// year → month → rule → model, projections for the running year and the next year, and rule development.</summary>
public sealed class CostsPageViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private readonly Project _project;
    private readonly Action? _open;
    private CostOverview? _overview;
    private CostYearRow? _selectedYear;
    private CostMonthRow? _selectedMonth;
    private string _plannedRules = "";
    private string? _problem;
    private string? _message;

    public CostsPageViewModel(ManagerContext context, Project project, Action? open = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _project = project;
        _open = open;
        RefreshCommand = new RelayCommand(() => Reload(refresh: true));
        PlanCommand = new RelayCommand(() => Reload(refresh: false));
        ExportCommand = new RelayCommand(Export, () => _overview is not null);
        SelectBarCommand = new RelayCommand(bar =>
        {
            if (bar is CostBarRow { Source: { } month })
            {
                SelectedMonth = Months.FirstOrDefault(m => m.Source == month) ?? SelectedMonth;
            }
        });
        Reload(refresh: false);
    }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand PlanCommand { get; }

    public RelayCommand ExportCommand { get; }

    /// <summary>A click on a bar of the chart selects its month in the tables.</summary>
    public RelayCommand SelectBarCommand { get; }

    /// <summary>One bar per month of the selected year, oldest first, and the forecast of the next month in the running year.</summary>
    public ObservableCollection<CostBarRow> Bars { get; } = [];

    /// <summary>"37 calls without price: … – …", or empty when every call has a price.</summary>
    public string UnpricedText => _overview?.Report.UnpricedText ?? "";

    public string? Problem { get => _problem; private set => Set(ref _problem, value); }

    public string? Message { get => _message; private set => Set(ref _message, value); }

    public bool HasReport => _overview is not null;

    /// <summary>"Data of 2026-12-19 14:05 · all users · …", or the warning that the rule repository was not reachable.</summary>
    public string DataText => _overview is not { } o ? "" : o.Warning ?? o.DataText;

    public string EstimateText => _overview is null ? "" : CostReport.Estimate;

    public string NotIncludedText => _overview is null ? "" : CostReport.NotIncluded;

    /// <summary>New rules planned for the next year; empty takes the history (design D10).</summary>
    public string PlannedRules
    {
        get => _plannedRules;
        set => Set(ref _plannedRules, value ?? "");
    }

    public IReadOnlyList<ReportCard> Cards { get; private set; } = [];

    public ObservableCollection<CostYearRow> Years { get; } = [];

    public ObservableCollection<CostMonthRow> Months { get; } = [];

    public ObservableCollection<CostRuleRow> Rules { get; } = [];

    /// <summary>How the next year is projected, in words.</summary>
    public string ProjectionText { get; private set; } = "";

    /// <summary>Rule development: rules created and released, means per rule.</summary>
    public string DevelopmentText { get; private set; } = "";

    public CostYearRow? SelectedYear
    {
        get => _selectedYear;
        set
        {
            if (Set(ref _selectedYear, value))
            {
                FillMonths();
            }
        }
    }

    public CostMonthRow? SelectedMonth
    {
        get => _selectedMonth;
        set
        {
            if (Set(ref _selectedMonth, value))
            {
                FillRules();
            }
        }
    }

    /// <summary>Reads the overview; <paramref name="refresh"/> fetches the rule repository at once. Fetching runs as a job
    /// (decision 68); data read in the last minutes is shown without one.</summary>
    public void Reload(bool refresh)
    {
        Problem = null;
        int? planned = null;
        if (_plannedRules.Trim().Length > 0)
        {
            if (!int.TryParse(_plannedRules.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                Problem = "Planned rules: a whole number, or empty for the history.";
                return;
            }

            planned = number;
        }

        var costs = _context.Costs;
        var project = _project;
        if (!refresh && CostService.IsFresh(project, DateTimeOffset.Now))
        {
            Loading = LoadLatest("Reading costs …", () => costs.Overview(project, refresh: false, planned, DateTimeOffset.Now), Show);
            return;
        }

        Loading = LoadAsJob(_context.Jobs, "Read costs of " + project.Name,
            (step, cancel) => costs.Overview(project, refresh, planned, DateTimeOffset.Now, steps: new StepSink(s => step.Report(s.Text, s.Fraction)), cancel: cancel),
            Show, problem => Problem = problem, canStop: true, _open);
    }

    private void Show(CostOverview overview)
    {
        _overview = overview;
        var report = overview.Report;
        var c = CultureInfo.InvariantCulture;
        var running = report.RunningYear;
        var next = report.NextYear;
        var lastFull = running?.Months.LastOrDefault(m => !m.Running);
        Cards =
        [
            new(string.Create(c, $"{running?.Year ?? report.Today.Year} · cost so far"),
                CostText.Of(running?.Actual.TotalUsd ?? 0m, running?.Actual.CallsWithoutPrice ?? 0),
                $"execution {Amount(running?.Actual.ExecutionUsd ?? 0m)} (released {Amount(running?.Actual.ReleasedExecutionUsd ?? 0m)} · observe and draft {Amount(running?.Actual.NotReleasedExecutionUsd ?? 0m)}) · training {Amount(running?.Actual.TrainingUsd ?? 0m)}"),
            new(string.Create(c, $"{running?.Year ?? report.Today.Year} · expected total"), running?.Expected is { } e ? Usd(e.TotalUsd) : "–",
                running?.Rest is { } rest ? $"+ {Amount(rest.TotalUsd)} projected for the rest of the year" : "not enough data yet (14 days)"),
            new(string.Create(c, $"{report.Today.Year + 1} · projection"), next?.Expected is { } n ? Usd(n.TotalUsd) : "–",
                next?.Expected is { } p ? $"execution {Amount(p.ExecutionUsd)} · training {Amount(p.TrainingUsd)}" : "not enough data yet (14 days)"),
            new("Execution per reviewed PR", lastFull?.Cost.PerPullRequest is { } per ? Usd(per) : "–",
                lastFull is null ? "no full month yet" : string.Create(c, $"{lastFull.Label} · {lastFull.Cost.ReviewedPullRequests} PRs")),
        ];
        OnPropertyChanged(nameof(Cards));

        Years.Clear();
        foreach (var year in report.Years)
        {
            Years.Add(new CostYearRow(
                year.Year.ToString(c) + (year.Projected ? " · projection" : year.Running ? " · running year" : ""),
                YearAmount(year, p => p.ExecutionUsd, a => a.ExecutionUsd),
                YearAmount(year, p => p.TrainingUsd, a => a.TrainingUsd),
                YearAmount(year, p => p.TotalUsd, a => a.TotalUsd),
                year.Projected ? "–" : year.Actual.ReviewedPullRequests.ToString(c),
                year.Projected ? "projection" : year.Running ? "actual + projection = expected" : "actual",
                year));
        }

        var training = report.PlannedRules is { } planned && report.Development.RecentPerCreatedRule is { } perRule
            ? string.Create(c, $"{planned} planned rules × {perRule:0.00} USD per created rule")
            : report.Development.RecentPerCreatedRule is { } recent
                ? string.Create(c, $"{report.Development.RecentRulesPerMonth:0.#} new rules per month × {recent:0.00} USD per created rule × 12")
                : "mean training of the last three full months × 12";
        ProjectionText = $"Execution: mean of the last three full months × 12. Training: {training}."
            + (report.RecentlyReleased.Count == 0 ? "" : " Released in the last 30 days, raising the next months: " + string.Join(", ", report.RecentlyReleased) + ".");
        var d = report.Development;
        DevelopmentText = string.Create(c,
            $"{d.Created} rules created, {d.Released} released, training {d.TrainingUsd:0.00} USD · per created rule {Usd(d.PerCreatedRule)}, per released rule {Usd(d.PerReleasedRule)} · last three full months: {d.RecentRulesPerMonth:0.#} new rules per month, {Usd(d.RecentPerCreatedRule)} per created rule");
        OnPropertyChanged(nameof(ProjectionText));
        OnPropertyChanged(nameof(DevelopmentText));
        OnPropertyChanged(nameof(DataText));
        OnPropertyChanged(nameof(EstimateText));
        OnPropertyChanged(nameof(NotIncludedText));
        OnPropertyChanged(nameof(UnpricedText));
        OnPropertyChanged(nameof(HasReport));
        ExportCommand.Refresh();
        SelectedYear = Years.FirstOrDefault(y => y.Source.Running) ?? Years.FirstOrDefault(y => !y.Source.Projected);
        FillMonths();
    }

    private void FillBars()
    {
        Bars.Clear();
        var year = _selectedYear?.Source;
        var months = year?.Months ?? [];
        Projection? next = year is { Running: true } && _overview?.Report.NextMonth is { } n && months.Count > 0 && months[^1].Month < 12 ? n : null;
        var widest = months.Select(m => Math.Max(m.Cost.TotalUsd, m.Expected?.TotalUsd ?? 0m)).Append(next?.TotalUsd ?? 0m).DefaultIfEmpty(0m).Max();
        double Part(decimal value) => widest <= 0m ? 0d : (double)(value / widest);
        var c = CultureInfo.InvariantCulture;
        foreach (var month in months)
        {
            var value = string.Create(c, $"{Amount(month.Cost.ExecutionUsd)} + {Amount(month.Cost.TrainingUsd)} = {Usd(month.Cost.TotalUsd)}")
                + (month.Expected is { } e ? " → " + Amount(e.TotalUsd) + " expected" : "");
            var tip = string.Create(c, $"{month.Label}: execution {Amount(month.Cost.ExecutionUsd)} USD, training {Amount(month.Cost.TrainingUsd)} USD, {month.Cost.ReviewedPullRequests} reviewed PRs")
                + CostText.Rest(month.Cost.CallsWithoutPrice);
            Bars.Add(new CostBarRow(month.Label, value, Part(month.Cost.ExecutionUsd), Part(month.Cost.TrainingUsd),
                Part(month.Expected?.TotalUsd ?? 0m), month.Cost.CallsWithoutPrice > 0, tip, month));
        }

        if (next is not null && months.Count > 0)
        {
            var label = new DateTime(months[^1].Year, months[^1].Month + 1, 1, 0, 0, 0, DateTimeKind.Unspecified).ToString("MMM yyyy", c) + " (forecast)";
            Bars.Add(new CostBarRow(label, Amount(next.ExecutionUsd) + " + " + Amount(next.TrainingUsd) + " = " + Usd(next.TotalUsd) + " forecast",
                0d, 0d, Part(next.TotalUsd), false, "Forecast: mean of the last three full months", null));
        }
    }

    private void FillMonths()
    {
        FillBars();
        Months.Clear();
        var c = CultureInfo.InvariantCulture;
        foreach (var month in (_selectedYear?.Source.Months ?? []).AsEnumerable().Reverse())
        {
            Months.Add(new CostMonthRow(
                month.Label,
                Amount(month.Cost.ExecutionUsd) + (month.Expected is { } e ? " → " + Amount(e.ExecutionUsd) : ""),
                Amount(month.Cost.TrainingUsd) + (month.Expected is { } t ? " → " + Amount(t.TrainingUsd) : ""),
                Amount(month.Cost.TotalUsd) + (month.Expected is { } x ? " → " + Amount(x.TotalUsd) : ""),
                month.Cost.ReviewedPullRequests.ToString(c),
                month.Cost.PerPullRequest is { } per ? Amount(per) : "–",
                month.RulesCreated.ToString(c),
                month.RulesReleased.ToString(c),
                month.Cost.CallsWithoutPrice.ToString(c),
                month));
        }

        SelectedMonth = Months.FirstOrDefault();
        FillRules();
    }

    private void FillRules()
    {
        Rules.Clear();
        var c = CultureInfo.InvariantCulture;
        foreach (var rule in _selectedMonth?.Source.Rules ?? [])
        {
            Rules.Add(new CostRuleRow(rule.RuleId, Amount(rule.Cost.ExecutionUsd), Amount(rule.Cost.TrainingUsd), Amount(rule.Cost.TotalUsd),
                rule.Cost.ReviewedPullRequests.ToString(c),
                string.Join(" · ", rule.Models.Select(m => m.Model + " " + (m.Cost.TotalUsd > 0 || m.Cost.CallsWithoutPrice == 0
                    ? Amount(m.Cost.TotalUsd)
                    : m.Cost.CallsWithoutPrice.ToString(c) + " calls without price")))));
        }
    }

    private void Export()
    {
        if (_overview is not { } overview)
        {
            return;
        }

        var folder = Path.Join(Path.GetDirectoryName(_context.ProjectsFile) ?? ".", "reports");
        Directory.CreateDirectory(folder);
        var name = $"{_project.Name}-costs-{overview.Report.Today:yyyy-MM-dd}".Replace(' ', '-');
        var markdown = Path.Join(folder, name + ".md");
        File.WriteAllText(markdown, overview.Report.ToMarkdown(_project.Name));
        File.WriteAllText(Path.Join(folder, name + ".csv"), overview.Report.ToCsv());
        _context.Log.Info("report", "exported " + markdown);
        Message = "Exported: " + markdown + " and .csv";
        _context.Shell.OpenUrl(markdown);
    }

    private static string YearAmount(YearCost year, Func<Projection, decimal> projected, Func<CostLine, decimal> actual) =>
        year.Projected ? Amount(projected(year.Expected!))
        : year.Expected is { } e ? Amount(actual(year.Actual)) + " → " + Amount(projected(e))
        : Amount(actual(year.Actual));

    private static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Usd(decimal value) => Amount(value) + " USD";

    private static string Usd(decimal? value) => value is { } v ? Usd(v) : "–";

    private sealed class StepSink(Action<CostStep> report) : IProgress<CostStep>
    {
        public void Report(CostStep value) => report(value);
    }
}
