using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>A card on top of a report.</summary>
public sealed record ReportCard(string Title, string Value, string Note);

/// <summary>A bar of a chart: label, value text and parts of the full width (0 to 1).</summary>
public sealed record BarRow(string Label, string Value, double Part1, double Part2 = 0, double Part3 = 0, double Part4 = 0);

/// <summary>Period fields shared by the reports: "from" and "to" as yyyy-MM-dd.</summary>
public abstract class ReportPageViewModel : BusyViewModel
{
    private string _from;
    private string _to;
    private string? _problem;

    /// <param name="open">Shows this page again; the link of its jobs (decision 68).</param>
    protected ReportPageViewModel(ManagerContext context, Project project, int days, Action? open)
    {
        ArgumentNullException.ThrowIfNull(context);
        Context = context;
        Project = project;
        OpenPage = open;
        var today = Today;
        _from = today.AddDays(-days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        _to = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ApplyCommand = new RelayCommand(() => Reload());
    }

    protected ManagerContext Context { get; }

    /// <summary>Whether a model can be called; what starts a review or a measurement is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => Context.Access;

    protected Project Project { get; }

    protected Action? OpenPage { get; }

    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public string From
    {
        get => _from;
        set
        {
            if (Set(ref _from, value ?? ""))
            {
                OnPropertyChanged(nameof(FromDate));
            }
        }
    }

    public string To
    {
        get => _to;
        set
        {
            if (Set(ref _to, value ?? ""))
            {
                OnPropertyChanged(nameof(ToDate));
            }
        }
    }

    /// <summary>The start for a date picker (owner test 19.12.2026: dates were typed as text); a new date reads again.</summary>
    public DateTime? FromDate
    {
        get => AsDate(_from);
        set
        {
            if (value != AsDate(_from))
            {
                PickDate(value, d => From = d);
            }
        }
    }

    /// <summary>The end for a date picker.</summary>
    public DateTime? ToDate
    {
        get => AsDate(_to);
        set
        {
            if (value != AsDate(_to))
            {
                PickDate(value, d => To = d);
            }
        }
    }

    private static DateTime? AsDate(string text) =>
        DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private void PickDate(DateTime? value, Action<string> set)
    {
        if (value is { } date)
        {
            set(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            Reload();
        }
    }

    public string? Problem { get => _problem; protected set => Set(ref _problem, value); }

    public RelayCommand ApplyCommand { get; }

    public abstract void Reload();

    /// <summary>The period of the fields; sets <see cref="Problem"/> and returns null when a date is not valid.</summary>
    protected ReportPeriod? Period()
    {
        if (DateOnly.TryParseExact(_from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)
            && DateOnly.TryParseExact(_to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var to) && from <= to)
        {
            return new ReportPeriod(from, to);
        }

        Problem = "Dates as yyyy-MM-dd, from before to.";
        return null;
    }

    protected static bool Expected(Exception ex) =>
        ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException or TaskCanceledException;
}

/// <summary>Reporting › Quality report (design board "Quality report"): the rules in scope (released, or released and
/// observe), no comments, no gate.</summary>
public sealed class QualityReportViewModel : ReportPageViewModel
{
    private readonly ITrainNavigator _navigator;
    private bool _includeOpen = true;
    private bool _mine;
    private string? _me;
    private string _groupBy = "path";
    private bool _compare;
    private QualityPlan? _plan;
    private QualityReport? _report;
    private QualityComparison? _comparison;
    private string? _message;
    private QualityScope? _scope;

    public QualityReportViewModel(ManagerContext context, Project project, ITrainNavigator navigator, Action? open = null) : base(context, project, 90, open)
    {
        _navigator = navigator;
        ReviewNewCommand = new AsyncCommand(ReviewNewAsync, () => _plan is { New.Count: > 0 } && !IsBusy);
        ExportCommand = new RelayCommand(Export, () => _report is not null);
        OpenRuleCommand = new RelayCommand(r => _navigator.OpenRule((string)r!), r => r is string);
        Reload();
    }

    public bool IncludeOpen { get => _includeOpen; set => Set(ref _includeOpen, value); }

    /// <summary>"Rules": released, or released and observe (change fix-quality-report-rule-scope).</summary>
    public static IReadOnlyList<string> ScopeOptions { get; } = ["released", "released and observe"];

    /// <summary>The scope chosen, or the one the report took (observe too when no rule is released).</summary>
    public string ScopeChoice
    {
        get => _scope is { } scope ? Text(scope) : _plan?.ScopeText ?? ScopeOptions[0];
        set
        {
            var chosen = value == ScopeOptions[1] ? QualityScope.ReleasedAndObserve : QualityScope.Released;
            if (_scope != chosen)
            {
                _scope = chosen;
                OnPropertyChanged();
                Reload();
            }
        }
    }

    /// <summary>Why the report counts observe rules, or why it shows no number; null otherwise.</summary>
    public string? ScopeNotice => _plan switch
    {
        { NoRuleInScope: true } => "No released rule in this project. Choose \"released and observe\" or release a rule.",
        { HasReleased: false, Scope: QualityScope.ReleasedAndObserve } => "No released rule yet – showing observe rules. Observe findings are not posted.",
        _ => null,
    };

    /// <summary>Why "Hotspots", "By rule" or "Most notable pull requests" are empty.</summary>
    public string EmptyText => _report?.EmptyText ?? "";

    public bool GroupsEmpty => _report is not null && Groups.Count == 0;

    public bool NotableEmpty => _report is { Notable.Count: 0 };

    private static string Text(QualityScope scope) => scope == QualityScope.Released ? ScopeOptions[0] : ScopeOptions[1];

    /// <summary>"Mine": only the pull requests of the person signed in to Azure DevOps (change add-report-mine).</summary>
    public bool Mine
    {
        get => _mine;
        set
        {
            if (Set(ref _mine, value))
            {
                Reload();
            }
        }
    }

    /// <summary>"Group by": path or team; team only when <c>reporting.teams</c> has teams (change add-report-grouping).</summary>
    public static IReadOnlyList<string> GroupOptions { get; } = ["path", "team"];

    public string GroupBy
    {
        get => _groupBy;
        set
        {
            if (Set(ref _groupBy, value == "team" ? "team" : "path"))
            {
                OnPropertyChanged(nameof(Groups));
                OnPropertyChanged(nameof(GroupTitle));
            }
        }
    }

    /// <summary>"Compare periods": the report also reads the period of the same length before (saved reviews only) and
    /// shows the change per card and the trend per rule (change add-report-period-compare).</summary>
    public bool Compare
    {
        get => _compare;
        set
        {
            if (Set(ref _compare, value))
            {
                Reload();
            }
        }
    }

    /// <summary>"Only pull requests of Ada Example", or null without "Mine".</summary>
    public string? MineText => _mine && _me is { } me ? "Only pull requests of " + me : null;

    public bool HasTeams => _report is { Teams.Count: > 0 };

    public string GroupTitle => _groupBy == "team" && HasTeams ? "Findings by team" : "Hotspots by path";

    public IReadOnlyList<CountRow> Groups => _report is not { } r ? [] : _groupBy == "team" && r.Teams.Count > 0 ? r.Teams : r.Hotspots;

    public QualityComparison? Comparison { get => _comparison; private set => Set(ref _comparison, value); }

    /// <summary>"Compared with 2026-09-01 – 2026-11-30 · saved reviews only", or null without a comparison.</summary>
    public string? ComparisonText => _comparison is { } c ? "Compared with " + c.Before.Period + " · saved reviews only" : null;

    /// <summary>Commits of the rule repository that changed a rule in the period: "2026-12-03 · DEMO-001 · Narrow applies_to".</summary>
    public IReadOnlyList<string> RuleChanges => _comparison is { } c
        ? [.. c.Changes.Select(x => string.Create(CultureInfo.InvariantCulture, $"{x.Day:yyyy-MM-dd} · {x.RuleId} · {x.Subject}"))]
        : [];

    public bool HasRuleChanges => RuleChanges.Count > 0;

    public QualityReport? Report
    {
        get => _report;
        private set
        {
            Set(ref _report, value);
            OnPropertyChanged(nameof(HasReport));
            OnPropertyChanged(nameof(Months));
            OnPropertyChanged(nameof(Levels));
            OnPropertyChanged(nameof(Cards));
            OnPropertyChanged(nameof(HasTeams));
            OnPropertyChanged(nameof(Groups));
            OnPropertyChanged(nameof(GroupTitle));
            OnPropertyChanged(nameof(EmptyText));
            OnPropertyChanged(nameof(GroupsEmpty));
            OnPropertyChanged(nameof(NotableEmpty));
            ExportCommand.Refresh();
        }
    }

    public bool HasReport => _report is not null;

    /// <summary>"136 PRs · 124 reviewed · 12 new · 1 reviewed at an older commit": reviewed means covered by the rules in
    /// scope at the current commit, as in the cards.</summary>
    public string PlanText => _plan is null ? "" : string.Create(CultureInfo.InvariantCulture,
        $"{_plan.PullRequests.Count} PRs · {(_plan.NoRuleInScope ? 0 : _plan.Covered)} reviewed · {_plan.New.Count} new")
        + (_plan.OlderCount > 0 ? string.Create(CultureInfo.InvariantCulture, $" · {_plan.OlderCount} reviewed at an older commit") : "");

    /// <summary>"Review 12 new PRs · ≈ 0.31 USD", or the number of model calls without prices.</summary>
    public string ReviewNewLabel => _plan is not { New.Count: > 0 } ? "Nothing new to review"
        : string.Create(CultureInfo.InvariantCulture, $"Review {_plan.New.Count} new PRs · ≈ ") + Estimate(_plan);

    public string? Message { get => _message; private set => Set(ref _message, value); }

    /// <summary>The four cards: share with critical or major, findings per PR, cost, not done.</summary>
    public IReadOnlyList<ReportCard> Cards => _report is not { } r ? [] : r.NoRuleInScope
        ? [new("PRs with critical or major", "–", "no rule in scope"), new("Findings per reviewed PR", "–", "no rule in scope"),
           new("Fixed before merge", "–", "no rule in scope"), new("Cost of the report", r.CostText, "nothing reviewed")]
        :
    [
        new("PRs with critical or major", r.SevereShare.ToString("P0", CultureInfo.InvariantCulture), string.Create(CultureInfo.InvariantCulture, $"{r.WithSevere} of {r.Reviewed} reviewed")
            + (_comparison is { } c ? " · " + c.SevereText(r) : "")),
        new("Findings per reviewed PR", r.FindingsPerPullRequest.ToString("0.0", CultureInfo.InvariantCulture), string.Create(CultureInfo.InvariantCulture, $"critical {r.Critical} · major {r.Major} · minor {r.Minor}")
            + (r.ObserveFindings > 0 ? string.Create(CultureInfo.InvariantCulture, $" · {r.ObserveFindings} of {r.Critical + r.Major + r.Minor} from observe rules") : "")
            + (_comparison is { Before.Reviewed: > 0 } b ? string.Create(CultureInfo.InvariantCulture, $" · before {b.Before.FindingsPerPullRequest:0.0}") : "")),
        new("Fixed before merge", r.Fixed.Total.Share is { } share ? share.ToString("P0", CultureInfo.InvariantCulture) : "–",
            r.Fixed.Total.Share is null ? "no completed PR was reviewed at an earlier commit"
                : string.Create(CultureInfo.InvariantCulture, $"gone in a later commit · {r.Fixed.Total.Gone} of {r.Fixed.Total.Earlier} · {r.Fixed.PullRequests} PRs")),
        new("Cost of the report", r.CostText, r.NotDone > 0 ? string.Create(CultureInfo.InvariantCulture, $"{r.NotDone} runs not done") : "all runs done"),
    ];

    /// <summary>Pull requests per month by worst finding: critical, major, minor, clean as parts of the biggest month.</summary>
    public IReadOnlyList<BarRow> Months
    {
        get
        {
            if (_report is not { } r || r.Months.Count == 0)
            {
                return [];
            }

            double max = r.Months.Max(m => m.Total);
            return [.. r.Months.Select(m => new BarRow(m.Month + (m.Partial ? "*" : ""),
                string.Create(CultureInfo.InvariantCulture, $"{m.Total} · {m.SevereShare:P0}"),
                m.Critical / max, m.Major / max, m.Minor / max, m.Clean / max))];
        }
    }

    public IReadOnlyList<BarRow> Levels
    {
        get
        {
            if (_report is not { } r)
            {
                return [];
            }

            double max = Math.Max(1, r.Levels.Max(l => l.Count));
            return [.. r.Levels.Select(l => new BarRow(l.Name, l.Count.ToString(CultureInfo.InvariantCulture), l.Count / max))];
        }
    }

    public AsyncCommand ReviewNewCommand { get; }

    public RelayCommand ExportCommand { get; }

    public RelayCommand OpenRuleCommand { get; }

    public override void Reload()
    {
        Problem = null;
        if (Period() is not { } period)
        {
            return;
        }

        var reporting = Context.Reporting;
        var mine = _mine;
        var (project, includeOpen, compare, scope) = (Project, _includeOpen, _compare, _scope);
        Loading = LoadAsJob(Context.Jobs, "Read quality report of " + project.Name, (step, cancel) =>
        {
            step.Report("reading the pull requests of the period …");
            var plan = reporting.PlanQuality(project, period, includeOpen, scope);
            string? me = null;
            if (mine)
            {
                me = reporting.Me(project);
                plan = ReportingService.Mine(plan, me);
            }

            _me = me;

            cancel.ThrowIfCancellationRequested();
            step.Report("evaluating the saved reviews …");
            var report = reporting.Quality(project, plan, Today);
            QualityComparison? comparison = null;
            if (compare)
            {
                cancel.ThrowIfCancellationRequested();
                step.Report("reading the period before …");
                var compared = reporting.Compare(project, report, includeOpen, Today, me);
                report = report with { Rules = [.. report.Rules.Select(r => r with { Trend = compared.TrendOf(r.RuleId) })] };
                comparison = compared;
            }

            return (plan, report, comparison);
        }, loaded => Apply(loaded.plan, loaded.report, loaded.comparison, null), problem => Apply(null, null, null, problem), canStop: true, OpenPage);
    }

    private void Apply(QualityPlan? plan, QualityReport? report, QualityComparison? comparison, string? problem)
    {
        _plan = plan;
        OnPropertyChanged(nameof(MineText));
        Comparison = comparison;
        OnPropertyChanged(nameof(ComparisonText));
        OnPropertyChanged(nameof(RuleChanges));
        OnPropertyChanged(nameof(HasRuleChanges));
        Report = report;
        Problem = problem;
        OnPropertyChanged(nameof(PlanText));
        OnPropertyChanged(nameof(ReviewNewLabel));
        OnPropertyChanged(nameof(ScopeChoice));
        OnPropertyChanged(nameof(ScopeNotice));
        ReviewNewCommand.Refresh();
    }

    private static string Estimate(QualityPlan plan) => plan.EstimatedUsd is { } usd
        ? usd.ToString("0.00", CultureInfo.InvariantCulture) + " USD"
        : plan.Calls.ToString(CultureInfo.InvariantCulture) + " model calls";

    private async Task ReviewNewAsync()
    {
        if (_plan is not { } plan || !Context.Shell.Confirm(string.Create(CultureInfo.InvariantCulture,
            $"Review {plan.New.Count} pull requests with the {plan.ScopeText} rules? About {Estimate(plan)}. Nothing is posted.")))
        {
            return;
        }

        var reporting = Context.Reporting;
        var project = Project;
        var parallel = (Context.Settings.Automation ?? new()).Parallel;
        try
        {
            var lines = await Context.Jobs.Run(string.Create(CultureInfo.InvariantCulture, $"Quality report: review {plan.New.Count} PRs"), (step, token) =>
                reporting.RunQuality(project, plan, parallel, typeof(QualityReportViewModel).Assembly.GetName().Version?.ToString() ?? "0.0.0",
                    new StepSink(s => step.Report(s.Text, s.Fraction)), token), canStop: true);
            Message = string.Create(CultureInfo.InvariantCulture, $"{lines.Count(l => !l.Skipped && !l.Failed)} reviewed, {lines.Count(l => l.Failed)} not done.");
        }
        catch (OperationCanceledException)
        {
            Message = "Stopped. The next run continues where it stopped.";
        }
        catch (Exception ex) when (Expected(ex))
        {
            Message = "Failed: " + ex.Message;
        }

        Reload();
    }

    private void Export()
    {
        var folder = Path.Join(Path.GetDirectoryName(Context.ProjectsFile) ?? ".", "reports");
        Directory.CreateDirectory(folder);
        var file = Path.Join(folder, $"{Project.Name}-quality-{_report!.Period.From:yyyy-MM-dd}-{_report.Period.To:yyyy-MM-dd}.md".Replace(' ', '-'));
        File.WriteAllText(file, _report.ToMarkdown() + (_comparison?.ToMarkdown(_report) ?? ""));
        var html = Path.ChangeExtension(file, ".html");
        File.WriteAllText(html, _report.ToHtml());
        Context.Log.Info("report", "exported " + file + " and " + html);
        Message = "Exported: " + file + " and .html (print it to PDF from the browser)";
        Context.Shell.OpenUrl(file);
    }

    private sealed class StepSink(Action<ReviewStep> report) : IProgress<ReviewStep>
    {
        public void Report(ReviewStep value) => report(value);
    }
}

/// <summary>A row of "Rule effectiveness" for display.</summary>
public sealed class EffectivenessRowViewModel(EffectivenessRow row)
{
    public EffectivenessRow Row { get; } = row;

    public string Status => Row.Status == RuleStatus.Released ? "released" : "observe";

    public string Applicable => Row.Reviews == 0 ? "–" : ((double)Row.Applicable / Row.Reviews).ToString("P0", CultureInfo.InvariantCulture);

    public string Decisions => Row.Posted + Row.Wrong + Row.Skipped == 0 ? "–"
        : string.Create(CultureInfo.InvariantCulture, $"{Row.Posted} posted · {Row.Wrong} wrong · {Row.Skipped} skip");

    public string Precision => Row.Precision is { } p ? "precision " + p.ToString("P0", CultureInfo.InvariantCulture) : "";

    public string Threads => Row.Threads?.ToString() is { Length: > 0 } t ? t : "–";

    public string Cost => Row.CostUsd.ToString("0.00", CultureInfo.InvariantCulture);

    public string Mark => Row.Mark ?? "";

    public bool IsNoisy => Row.Mark?.StartsWith("noisy", StringComparison.Ordinal) == true;

    public bool IsReady => Row.Ready;
}

/// <summary>Reporting › Rule effectiveness (design board): reviews, decisions and comment threads per rule; the
/// readiness of an observe rule for released, with "Release as released" and "Back to gym".</summary>
public sealed class EffectivenessViewModel : ReportPageViewModel
{
    private readonly ITrainNavigator _navigator;
    private EffectivenessRowViewModel? _selected;
    private string _summary = "";
    private string? _message;
    private int _pending;

    public EffectivenessViewModel(ManagerContext context, Project project, ITrainNavigator navigator, Action? open = null) : base(context, project, 60, open)
    {
        _navigator = navigator;
        ThreadsCommand = new RelayCommand(() => Load(threads: true));
        ReleaseCommand = new RelayCommand(() => _navigator.OpenRule(_selected!.Row.RuleId, release: true), () => _selected is { Row.Status: RuleStatus.Observe });
        GymCommand = new RelayCommand(() => _navigator.Measure([_selected!.Row.RuleId]), () => _selected is not null);
        CollectCommand = new AsyncCommand(CollectAsync, () => !IsBusy);
        Reload();
    }

    public ObservableCollection<EffectivenessRowViewModel> Rows { get; } = [];

    public EffectivenessRowViewModel? Selected
    {
        get => _selected;
        set
        {
            Set(ref _selected, value);
            OnPropertyChanged(nameof(HasSelected));
            ReleaseCommand.Refresh();
            GymCommand.Refresh();
        }
    }

    public bool HasSelected => _selected is not null;

    /// <summary>"From 12 reviews on this computer since 2026-10-20 · marks from 20 reviews on".</summary>
    public string Summary { get => _summary; private set => Set(ref _summary, value); }

    public RelayCommand ThreadsCommand { get; }

    /// <summary>"Collect statistics now": the usage records of this computer into the branch yaar-stats (as
    /// <c>yaar stats collect</c>), then the report again (change polish-reporting).</summary>
    public AsyncCommand CollectCommand { get; }

    public string? Message { get => _message; private set => Set(ref _message, value); }

    public RelayCommand ReleaseCommand { get; }

    public RelayCommand GymCommand { get; }

    public override void Reload() => Load(threads: false);

    private void Load(bool threads)
    {
        Problem = null;
        if (Period() is not { } period)
        {
            return;
        }

        var reporting = Context.Reporting;
        var project = Project;
        if (threads)
        {
            // One request per pull request: a job (decision 68); the saved reviews alone are read from this computer.
            Loading = LoadAsJob(Context.Jobs, "Read comment threads of " + project.Name, (step, cancel) =>
            {
                step.Report("reading the comment threads from Azure DevOps …");
                return reporting.Effectiveness(project, period.Start, threads: true, cancel);
            }, report => Apply(report, null), problem => Problem = problem, canStop: true, OpenPage);
            return;
        }

        var stats = Context.Stats;
        Loading = LoadLatest("Reading saved reviews and decisions …", (EffectivenessReport? report, string? problem) () =>
        {
            try
            {
                var report = reporting.Effectiveness(project, period.Start);
                _pending = stats.Pending(project.Rules, null);
                return (report, null);
            }
            catch (Exception ex) when (Expected(ex))
            {
                Context.Log.Warning("report", "rule effectiveness not built", ex);
                return (null, ex.Message);
            }
        }, loaded => Apply(loaded.report, loaded.problem));
    }

    /// <summary>"3 usage records of this computer not collected yet", or null when all are collected.</summary>
    public string? PendingText => _pending switch
    {
        0 => null,
        1 => "1 usage record of this computer not collected yet",
        var n => string.Create(CultureInfo.InvariantCulture, $"{n} usage records of this computer not collected yet"),
    };

    private async Task CollectAsync()
    {
        var stats = Context.Stats;
        var project = Project;
        try
        {
            var result = await Context.Jobs.Run("Collect usage statistics of " + project.Name, (step, _) =>
            {
                step.Report("into the branch yaar-stats of the rule repository …");
                return stats.Collect(project.Rules, null);
            }).ConfigureAwait(true);
            Message = result.Failed
                ? "Not collected: " + string.Join("; ", result.Problems.Concat(result.Repositories.Select(r => r.Error).OfType<string>()))
                : string.Create(CultureInfo.InvariantCulture, $"Collected: {result.Repositories.Sum(r => r.Stored)} usage records stored.");
        }
        catch (Exception ex) when (Expected(ex))
        {
            Message = "Not collected: " + ex.Message;
        }

        Reload();
    }

    private void Apply(EffectivenessReport? report, string? problem)
    {
        OnPropertyChanged(nameof(PendingText));
        var keep = _selected?.Row.RuleId;
        Rows.Clear();
        foreach (var row in report?.Rules ?? [])
        {
            Rows.Add(new EffectivenessRowViewModel(row));
        }

        Problem = problem;
        Summary = report is { } r ? string.Create(CultureInfo.InvariantCulture,
            $"From {r.Reviews} reviews and {(r.Shared ? "the decisions of the team" : "your decisions on this computer")} since {From} · marks from {r.MinReviews} reviews on") : "";
        Selected = Rows.FirstOrDefault(x => x.Row.RuleId == keep) ?? Rows.FirstOrDefault(x => x.IsReady) ?? Rows.FirstOrDefault(x => x.Row.Status == RuleStatus.Observe) ?? Rows.FirstOrDefault();
    }
}

/// <summary>Reporting › Review coverage (design board): completed pull requests with and without a review of the
/// reviewer group, grouped by path – no ranking of persons.</summary>
public sealed class CoverageViewModel : ReportPageViewModel
{
    private string _group;
    private CoverageReport? _report;
    private bool _mine;
    private string? _me;

    public CoverageViewModel(ManagerContext context, Project project, Action? open = null) : base(context, project, 90, open)
    {
        _group = context.Settings.CoverageGroups is { } groups && groups.TryGetValue(project.Name, out var g) ? g : "";
        Reload();
    }

    /// <summary>Display name of the reviewer group in Azure DevOps, for example "[Demo]\Architecture"; empty counts any
    /// person other than the author.</summary>
    public string Group
    {
        get => _group;
        set
        {
            if (Set(ref _group, value ?? ""))
            {
                OnPropertyChanged(nameof(ShareTitle));
                OnPropertyChanged(nameof(ShareNote));
            }
        }
    }

    /// <summary>Reviewer groups that voted in the period, to pick from.</summary>
    public ObservableCollection<string> Groups { get; } = [];

    /// <summary>"Mine": only the pull requests of the person signed in to Azure DevOps (change add-report-mine).</summary>
    public bool Mine
    {
        get => _mine;
        set
        {
            if (Set(ref _mine, value))
            {
                Reload();
            }
        }
    }

    /// <summary>"Only pull requests of Ada Example", or null without "Mine".</summary>
    public string? MineText => _mine && _me is { } me ? "Only pull requests of " + me : null;

    /// <summary>"With a human review" without a group (anyone but the author counts), else "With a review of &lt;group&gt;"
    /// (owner test 19.12.2026: "of the group" with no group was confusing).</summary>
    public string ShareTitle => _report?.Group is { } g ? "With a review of " + g : "With a human review";

    public string ShareNote => _report?.Group is null ? "a vote by someone other than the author" : "a vote of the group or for it";

    public CoverageReport? Report
    {
        get => _report;
        private set
        {
            Set(ref _report, value);
            OnPropertyChanged(nameof(Months));
            OnPropertyChanged(nameof(HasReport));
        }
    }

    public bool HasReport => _report is not null;

    /// <summary>Per month: with a review of the group (part 1) and YAAR only (part 2).</summary>
    public IReadOnlyList<BarRow> Months => _report is not { } r || r.Months.Count == 0 ? [] :
        [.. r.Months.Select(m =>
        {
            double total = Math.Max(1, m.WithReview + m.YaarOnly);
            return new BarRow(m.Month + (m.Partial ? "*" : ""), (m.WithReview + m.YaarOnly).ToString(CultureInfo.InvariantCulture), m.WithReview / total, m.YaarOnly / total);
        })];

    public override void Reload()
    {
        Problem = null;
        if (Period() is not { } period)
        {
            return;
        }

        var group = _group.Trim();
        var groups = new Dictionary<string, string>(Context.Settings.CoverageGroups ?? new Dictionary<string, string>(), StringComparer.Ordinal)
        {
            [Project.Name] = group,
        };
        Context.Settings = Context.Settings with { CoverageGroups = groups };
        var reporting = Context.Reporting;
        var project = Project;
        var mine = _mine;
        Loading = LoadAsJob(Context.Jobs, "Read review coverage of " + project.Name, (step, _) =>
        {
            step.Report("reading the completed pull requests and their votes …");
            var me = mine ? reporting.Me(project) : null;
            _me = me;
            return reporting.Coverage(project, period, group, Today, me);
        }, report => Apply(report, null), problem => Apply(null, problem), open: OpenPage);
    }

    private void Apply(CoverageReport? report, string? problem)
    {
        Report = report;
        Problem = problem;
        if (report is not null)
        {
            Groups.Clear();
            foreach (var name in report.Groups)
            {
                Groups.Add(name);
            }
        }

        OnPropertyChanged(nameof(ShareTitle));
        OnPropertyChanged(nameof(ShareNote));
        OnPropertyChanged(nameof(MineText));
    }
}
