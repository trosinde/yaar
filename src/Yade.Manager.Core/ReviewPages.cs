using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Yade.Application;
using Yade.Core;
using Yade.Core.Gym;
using Yade.Core.Review;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>An open pull request as the pages show it.</summary>
public sealed class PullRequestItem(PullRequestRow row) : ObservableObject
{
    private bool _isSelected;

    public PullRequestRow Row { get; } = row;

    public int Id => Row.PullRequest.Id;

    public string Title => Row.PullRequest.Title;

    public string Author => Row.PullRequest.Author;

    public string Branch => Row.PullRequest.SourceRef.Replace("refs/heads/", "", StringComparison.Ordinal);

    /// <summary>"07:10 · 4 rules", "not reviewed".</summary>
    public string LastReview => Row.Review is { } review
        ? string.Create(CultureInfo.InvariantCulture, $"{review.Rules.Count} rules · {review.Selection ?? "selection unknown"}")
        : "not reviewed";

    public DateTimeOffset Created => Row.PullRequest.Created;

    /// <summary>"today", "1 day ago", "12 days ago" (owner test 19.12.2026: the age of a pull request was missing).</summary>
    public string Age => AgeText(Created, DateTimeOffset.Now);

    /// <summary>"2026-12-07 14:20" for the tooltip.</summary>
    public string CreatedText => Created.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public static string AgeText(DateTimeOffset created, DateTimeOffset now)
    {
        var days = (int)Math.Floor((now - created).TotalDays);
        return days switch
        {
            <= 0 => "today",
            1 => "1 day ago",
            < 60 => string.Create(CultureInfo.InvariantCulture, $"{days} days ago"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{days / 30} months ago"),
        };
    }

    /// <summary>"up to date", "changed since review" or "".</summary>
    public string State => !Row.Reviewed ? "" : Row.Changed ? "changed since review" : "up to date";

    /// <summary>"2 critical · 1 major", "✓ clean", "–".</summary>
    public string Findings => Row.Review is not { } review ? "–"
        : review.Findings.Count == 0 ? (review.Rules.Count == 0 ? "no rule applies" : "✓ clean")
        : string.Join(" · ", review.Findings.GroupBy(f => f.Severity).OrderBy(g => g.Key)
            .Select(g => string.Create(CultureInfo.InvariantCulture, $"{g.Count()} {GymClassify.Name(g.Key)}")));

    /// <summary>"1 / 3" decided of all findings.</summary>
    public string Decided => Row.Findings == 0 ? "–" : string.Create(CultureInfo.InvariantCulture, $"{Row.Findings - Row.Undecided} / {Row.Findings}");

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }
}

/// <summary>A rule waiting in training, on "To do".</summary>
public sealed record WaitingRule(string RuleId, string Title, string Why, string Action);

/// <summary>"Work › To do" (requirement "To do").</summary>
public sealed class ToDoPageViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private readonly ReviewSession _session;
    private readonly IReviewNavigator _review;
    private readonly ITrainNavigator _train;
    private string? _problem;
    private int _undecided;

    public ToDoPageViewModel(ManagerContext context, ReviewSession session, IReviewNavigator review, ITrainNavigator train)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(session);
        _context = context;
        _session = session;
        _review = review;
        _train = train;
        GoThroughCommand = new RelayCommand(() => _review.OpenQueue([.. PullRequests.Select(p => p.Id)]), () => _undecided > 0);
        RunNowCommand = new RelayCommand(() => _review.OpenRunReview(null, start: true));
        ChangeRunCommand = new RelayCommand(() => _review.OpenRunReview(null, start: false));
        OpenPullRequestCommand = new RelayCommand(p => _review.OpenQueue([((PullRequestItem)p!).Id]), p => p is PullRequestItem);
        OpenRuleCommand = new RelayCommand(r => _train.OpenRule(((WaitingRule)r!).RuleId), r => r is WaitingRule);
        Reload();
    }

    /// <summary>Pull requests with undecided findings.</summary>
    public ObservableCollection<PullRequestItem> PullRequests { get; } = [];

    public ObservableCollection<WaitingRule> Rules { get; } = [];

    /// <summary>"Go through 4 findings".</summary>
    public string GoThroughLabel => _undecided == 1 ? "Go through 1 finding" : string.Create(CultureInfo.InvariantCulture, $"Go through {_undecided} findings");

    /// <summary>"Review · 4 findings in 2 pull requests" or "Nothing waits for a decision."</summary>
    public string Summary => _undecided == 0 ? "Nothing waits for a decision."
        : string.Create(CultureInfo.InvariantCulture, $"Review · {_undecided} findings in {PullRequests.Count} pull requests");

    /// <summary>"code · observe + released" of the last run.</summary>
    public string RunFilter => $"{_session.LastFilter.Category ?? "all categories"} · {_session.LastFilter.Status}";

    public string? Problem
    {
        get => _problem;
        private set => Set(ref _problem, value);
    }

    public RelayCommand GoThroughCommand { get; }

    public RelayCommand RunNowCommand { get; }

    public RelayCommand ChangeRunCommand { get; }

    public RelayCommand OpenPullRequestCommand { get; }

    public RelayCommand OpenRuleCommand { get; }

    public void Reload() => Loading = LoadLatest("Reading pull requests and rules …", () =>
    {
        IReadOnlyList<PullRequestRow> rows = [];
        string? problem = null;
        try
        {
            rows = _session.Workflow.PullRequests();
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException or TaskCanceledException)
        {
            _context.Log.Warning("review", "pull requests not readable", ex);
            problem = "Pull requests not readable: " + ex.Message;
        }

        var rules = Directory.Exists(_session.Project.Rules) ? ProjectService.Overview(_session.Project.Rules, activeOnly: false).Rows : [];
        return (rows, rules, problem);
    }, loaded =>
    {
        Problem = loaded.problem;
        PullRequests.Clear();
        foreach (var row in loaded.rows.Where(r => r.Undecided > 0 && !r.Changed))
        {
            PullRequests.Add(new PullRequestItem(row));
        }

        _undecided = PullRequests.Sum(p => p.Row.Undecided);
        Rules.Clear();
        foreach (var row in loaded.rules.Where(r => r.Action is RuleAction.Improve or RuleAction.ReleaseObserve or RuleAction.ReleaseReleased or RuleAction.Measure))
        {
            Rules.Add(new WaitingRule(row.Id, row.Title, row.Action switch
            {
                RuleAction.Improve => "no model passed gate 1 · " + (row.Quality ?? ""),
                RuleAction.ReleaseObserve => "passed with " + row.Model + " · ready for observe",
                RuleAction.ReleaseReleased => "observe · release when it held up",
                _ => "not measured yet",
            }, RuleRowViewModel.Label(row.Action)));
        }

        OnPropertyChanged(nameof(GoThroughLabel));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(RunFilter));
        GoThroughCommand.Refresh();
    });
}

/// <summary>"Review › Open pull requests" (requirement "Open pull requests").</summary>
public sealed class PullRequestsPageViewModel : BusyViewModel
{
    public static readonly IReadOnlyList<string> Views = ["All open", "Needs decision", "Changed since review", "Not reviewed"];

    private readonly ManagerContext _context;
    private readonly ReviewSession _session;
    private readonly IReviewNavigator _navigator;
    private List<PullRequestItem> _all = [];
    private string _view = Views[0];
    private string? _problem;

    public PullRequestsPageViewModel(ManagerContext context, ReviewSession session, IReviewNavigator navigator)
    {
        ArgumentNullException.ThrowIfNull(session);
        _context = context;
        _session = session;
        _navigator = navigator;
        RefreshCommand = new RelayCommand(Reload);
        ReviewSelectedCommand = new RelayCommand(
            () => _navigator.OpenRunReview([.. _all.Where(p => p.IsSelected).Select(p => p.Id)], start: false),
            () => _all.Any(p => p.IsSelected));
        OpenCommand = new RelayCommand(p => Open((PullRequestItem)p!), p => p is PullRequestItem);
        Reload();
    }

    public ObservableCollection<PullRequestItem> Rows { get; } = [];

    /// <summary>"Into main of app".</summary>
    public string Target => $"Into {_session.Project.Branch ?? "any branch"} of {_session.Project.Repository.TrimEnd('/').Split('/')[^1]}";

    public string View
    {
        get => _view;
        set
        {
            if (Set(ref _view, Views.Contains(value) ? value : Views[0]))
            {
                Filter();
            }
        }
    }

    /// <summary>"All open · 6   Needs decision · 2 …".</summary>
    public string Counts => string.Join("   ", Views.Select(v => string.Create(CultureInfo.InvariantCulture, $"{v} · {_all.Count(p => Matches(v, p))}")));

    public string? Problem
    {
        get => _problem;
        private set => Set(ref _problem, value);
    }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand ReviewSelectedCommand { get; }

    /// <summary>"Review 2 selected …" or "Review selected".</summary>
    public string ReviewSelectedLabel => _all.Count(p => p.IsSelected) is var n and > 0
        ? string.Create(CultureInfo.InvariantCulture, $"Review {n} selected …")
        : "Review selected";

    /// <summary>The check box in the header: selects or clears every shown pull request.</summary>
    public bool AllSelected
    {
        get => Rows.Count > 0 && Rows.All(p => p.IsSelected);
        set
        {
            foreach (var row in Rows)
            {
                row.IsSelected = value;
            }

            OnPropertyChanged();
        }
    }

    public RelayCommand OpenCommand { get; }

    public void Reload() => Loading = LoadLatest("Reading open pull requests …", () =>
    {
        try
        {
            return (rows: _session.Workflow.PullRequests(), problem: Loaded.None);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException or TaskCanceledException)
        {
            _context.Log.Warning("review", "pull requests not readable", ex);
            return (rows: Loaded.NoPullRequests, problem: Loaded.Problem("Pull requests not readable: " + ex.Message));
        }
    }, loaded =>
    {
        Problem = loaded.problem;
        _all = [.. loaded.rows.Select(r => new PullRequestItem(r))];
        foreach (var item in _all)
        {
            item.PropertyChanged += (_, _) =>
            {
                ReviewSelectedCommand.Refresh();
                OnPropertyChanged(nameof(ReviewSelectedLabel));
                OnPropertyChanged(nameof(AllSelected));
            };
        }

        Filter();
    });

    private static bool Matches(string view, PullRequestItem item) => view switch
    {
        "Needs decision" => item.Row.Undecided > 0 && !item.Row.Changed,
        "Changed since review" => item.Row.Changed,
        "Not reviewed" => !item.Row.Reviewed,
        _ => true,
    };

    private void Filter()
    {
        Rows.Clear();
        foreach (var item in _all.Where(p => Matches(_view, p)))
        {
            Rows.Add(item);
        }

        OnPropertyChanged(nameof(Counts));
        ReviewSelectedCommand.Refresh();
    }

    private void Open(PullRequestItem item)
    {
        if (item.Row.Reviewed && !item.Row.Changed)
        {
            _navigator.OpenQueue([item.Id]);
        }
        else
        {
            _navigator.OpenRunReview([item.Id], start: false);
        }
    }
}

/// <summary>"Review › Run review" (requirement "Run review").</summary>
public sealed class RunReviewViewModel : BusyViewModel
{
    public const string AllCategories = "All categories";

    private string? _step;
    private double _fraction;
    private readonly ManagerContext _context;
    private readonly ReviewSession _session;
    private readonly IReviewNavigator _navigator;
    private readonly IReadOnlyList<int>? _selected;
    private List<PullRequestInfo> _open = [];
    private string _category;
    private string _status;
    private bool _skipUnchanged = true;
    private bool _onlySelected;
    private string _estimate = "";
    private string? _result;
    private Action? _stop;

    public RunReviewViewModel(ManagerContext context, ReviewSession session, IReviewNavigator navigator, IReadOnlyList<int>? selected)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(session);
        _context = context;
        _session = session;
        _navigator = navigator;
        _selected = selected is { Count: > 0 } ? selected : null;
        _onlySelected = _selected is not null;
        var last = session.LastFilter;
        _category = last.Category ?? AllCategories;
        _status = ReviewSession.StatusOptions.Contains(last.Status) ? last.Status : ReviewSession.StatusOptions[0];
        StartCommand = new AsyncCommand(StartAsync, () => _open.Count > 0);
        CancelCommand = new RelayCommand(() => _stop?.Invoke(), () => StartCommand.IsRunning);
        GoThroughCommand = new RelayCommand(() => _navigator.OpenQueue([.. Targets().Select(p => p.Id)]), () => Lines.Count > 0 && !StartCommand.IsRunning);
        OpenPullRequestCommand = new RelayCommand(p => _navigator.OpenQueue([((ReviewRunLine)p!).PullRequest]), p => p is ReviewRunLine);
        StartCommand.Failed += (_, ex) => Result = ex is OperationCanceledException ? "Cancelled." : ex.Message;
        StartCommand.Completed += (_, _) =>
        {
            CancelCommand.Refresh();
            GoThroughCommand.Refresh();
            OnPropertyChanged(nameof(IsRunning));
        };
        Load();
    }

    public ObservableCollection<string> Categories { get; } = [AllCategories];

    public static IReadOnlyList<string> Statuses => ReviewSession.StatusOptions;

    public string Category
    {
        get => _category;
        set
        {
            if (Set(ref _category, value ?? AllCategories))
            {
                Estimate();
            }
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            if (Set(ref _status, ReviewSession.StatusOptions.Contains(value) ? value : _status))
            {
                Estimate();
            }
        }
    }

    public bool SkipUnchanged
    {
        get => _skipUnchanged;
        set
        {
            if (Set(ref _skipUnchanged, value))
            {
                Estimate();
            }
        }
    }

    /// <summary>Only the selected pull requests, else all open ones.</summary>
    public bool OnlySelected
    {
        get => _onlySelected;
        set
        {
            if (Set(ref _onlySelected, value && _selected is not null))
            {
                Estimate();
            }
        }
    }

    public bool HasSelection => _selected is not null;

    /// <summary>"All open into main · 6" and "Selected · 2".</summary>
    public string Scope => string.Create(CultureInfo.InvariantCulture,
        $"All open into {_session.Project.Branch ?? "any branch"} · {_open.Count}{(_selected is null ? "" : $"   Selected · {_selected.Count}")}");

    /// <summary>"At most 12 model calls · 4 pull requests × 3 rules · 2 unchanged skipped".</summary>
    public string EstimateText
    {
        get => _estimate;
        private set => Set(ref _estimate, value);
    }

    /// <summary>One line per pull request of the running or last run.</summary>
    public ObservableCollection<ReviewRunLine> Lines { get; } = [];

    public string? Result
    {
        get => _result;
        private set => Set(ref _result, value);
    }

    public AsyncCommand StartCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand GoThroughCommand { get; }

    /// <summary>The pull request number of a line is a link: its findings (owner test 19.12.2026).</summary>
    public RelayCommand OpenPullRequestCommand { get; }

    /// <summary>True while the run is going; the window shows a bar to come back to it from every other page.</summary>
    public bool IsRunning => StartCommand.IsRunning;

    /// <summary>Loads pull requests and categories in the background; tests await <see cref="BusyViewModel.Loading"/>.</summary>
    private void Load() => Loading = LoadLatest("Reading pull requests and rules …", () =>
    {
        try
        {
            return (open: _session.Workflow.PullRequests().Select(r => r.PullRequest).ToList(),
                categories: RuleLoader.Load(_session.Project.Rules).Rules.Select(r => r.Category).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
                problem: Loaded.None);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException or TaskCanceledException)
        {
            _context.Log.Warning("review", "pull requests not readable", ex);
            return (open: new List<PullRequestInfo>(), categories: new List<string>(), problem: Loaded.Problem("Pull requests not readable: " + ex.Message));
        }
    },
        loaded =>
        {
            Result = loaded.problem;
            _open = loaded.open;
            foreach (var category in loaded.categories)
            {
                Categories.Add(category);
            }

            if (!Categories.Contains(_category))
            {
                _category = AllCategories;
                OnPropertyChanged(nameof(Category));
            }

            OnPropertyChanged(nameof(Scope));
            StartCommand.Refresh();
            Estimate();
        });

    /// <summary>Starts at once (from "Run review now"); waits for the load first.</summary>
    public async Task StartWhenLoadedAsync()
    {
        await Loading.ConfigureAwait(true);
        await StartCommand.ExecuteAsync(null).ConfigureAwait(true);
    }

    private ReviewFilter Filter => new(_category == AllCategories ? null : _category, _status);

    private List<PullRequestInfo> Targets() =>
        [.. _open.Where(p => !_onlySelected || _selected!.Contains(p.Id))];

    private int Unchanged(IEnumerable<PullRequestInfo> targets) =>
        targets.Count(p => _session.Workflow.SavedReview(p.Id) is { } saved && saved.SourceCommit.Equals(p.SourceCommit, StringComparison.OrdinalIgnoreCase));

    private void Estimate()
    {
        var targets = Targets();
        var filter = Filter;
        _ = LoadLatestEstimate(targets, filter);
    }

    private async Task LoadLatestEstimate(List<PullRequestInfo> targets, ReviewFilter filter)
    {
        try
        {
            var (estimate, unchanged) = await InBackground("Counting rules …", () =>
            {
                var skipped = _skipUnchanged ? Unchanged(targets) : 0;
                return (_session.Workflow.Estimate(ReviewSession.Selection(filter), targets.Count - skipped), skipped);
            }).ConfigureAwait(true);
            EstimateText = string.Create(CultureInfo.InvariantCulture,
                $"At most {estimate.Calls} model calls · {estimate.PullRequests} pull requests × {estimate.Rules} rules{(unchanged > 0 ? $" · {unchanged} unchanged skipped" : "")} · rules without a matching file cost nothing");
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or HttpRequestException)
        {
            EstimateText = ex.Message;
        }
    }

    private async Task StartAsync()
    {
        var targets = Targets();
        var filter = Filter;
        var skip = _skipUnchanged;
        _session.SaveFilter(filter);
        Lines.Clear();
        Result = null;
        using var cancel = new CancellationTokenSource();
        _stop = cancel.Cancel;
        CancelCommand.Refresh();
        OnPropertyChanged(nameof(IsRunning));
        var dispatcher = _context.Dispatcher;
        _context.Log.Info("review", $"run: {targets.Count} pull requests · {filter.Category ?? "all categories"} · {filter.Status} · skip unchanged {skip}");
        IReadOnlyList<ReviewRunLine> lines;
        try
        {
            lines = await _context.Jobs.Run("Review " + string.Join(", ", targets.Select(p => "#" + p.Id.ToString(CultureInfo.InvariantCulture))), (step, token) =>
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, cancel.Token);
                var steps = new StepSink(s =>
                {
                    step.Report(s.Text, s.Fraction);
                    dispatcher.Post(() =>
                    {
                        Step = s.Text;
                        Fraction = s.Fraction;
                    });
                });
                return _session.Workflow.Run(targets, ReviewSession.Selection(filter), skip, AppVersion,
                    line =>
                    {
                        _context.Log.Info("review", $"#{line.PullRequest}: {line.Result}");
                        dispatcher.Post(() => Lines.Add(line));
                    }, steps, linked.Token);
            }, canStop: true, open: () => _navigator.ShowRun(this));
        }
        catch (OperationCanceledException)
        {
            _stop = null;
            Step = null;
            Result = string.Create(CultureInfo.InvariantCulture,
                $"Stopped. {Lines.Count(l => !l.Skipped)} reviewed before the stop; the pull request under review was not saved. Nothing was posted.");
            return;
        }

        _stop = null;
        Step = null;
        Result = string.Create(CultureInfo.InvariantCulture,
            $"{lines.Count(l => !l.Skipped)} reviewed, {lines.Count(l => l.Skipped)} skipped, {lines.Count(l => l.Failed)} with errors. Nothing was posted.");
    }

    private static string AppVersion =>
        typeof(RunReviewViewModel).Assembly.GetName().Version?.ToString() ?? "0.0.0";

    /// <summary>"#12 · 3 of 9 rules" while a run is going (requirement "Steps of long jobs").</summary>
    public string? Step
    {
        get => _step;
        private set => Set(ref _step, value);
    }

    /// <summary>Part of the run done, 0 to 1, for the bar under the buttons.</summary>
    public double Fraction
    {
        get => _fraction;
        private set => Set(ref _fraction, value);
    }

    private sealed class StepSink(Action<ReviewStep> report) : IProgress<ReviewStep>
    {
        public void Report(ReviewStep value) => report(value);
    }
}

/// <summary>"Review › Last run" (requirement "Last run").</summary>
public sealed class LastRunPageViewModel : BusyViewModel
{
    /// <summary>Name of the first tab, with the tables of every category.</summary>
    public const string AllCategories = "All categories";

    private readonly ManagerContext _context;
    private readonly ReviewSession _session;
    private readonly IReviewNavigator _navigator;
    private string _text = "";
    private string _markdown = "";
    private string? _page;
    private string? _problem;
    private string _header = "";
    private string? _status;
    private string _legend = "";
    private bool _fullMatrix;
    private OverviewTab? _selectedTab;
    private string? _cellTitle;
    private List<int> _withFindings = [];
    private int? _cellPullRequest;

    public LastRunPageViewModel(ManagerContext context, ReviewSession session, IReviewNavigator navigator)
    {
        ArgumentNullException.ThrowIfNull(session);
        _context = context;
        _session = session;
        _navigator = navigator;
        OpenPageCommand = new RelayCommand(() => _context.Shell.OpenUrl(_page!), () => _page is not null);
        GoThroughCommand = new RelayCommand(() => _navigator.OpenQueue(_withFindings), () => _withFindings.Count > 0);
        RunAgainCommand = new RelayCommand(() => _navigator.OpenRunReview(null, start: false));
        AllCommand = new RelayCommand(() => FullMatrix = true);
        OpenCellCommand = new RelayCommand(() => _navigator.OpenQueue([_cellPullRequest!.Value]), () => _cellPullRequest is not null);
        Reload(all: false);
    }

    /// <summary>Header, one text table per category, notes and legend, as on the command line.</summary>
    public string Text
    {
        get => _text;
        private set => Set(ref _text, value);
    }

    /// <summary>The same overview as Markdown from the core (decision 43).</summary>
    public string Markdown
    {
        get => _markdown;
        private set => Set(ref _markdown, value);
    }

    /// <summary>"Review overview · app · 3 pull requests · …" of the core.</summary>
    public string Header
    {
        get => _header;
        private set => Set(ref _header, value);
    }

    public string? Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public string Legend
    {
        get => _legend;
        private set => Set(ref _legend, value);
    }

    /// <summary>"All categories" first, then one tab per category, as on the board "Overview".</summary>
    public ObservableCollection<OverviewTab> Tabs { get; } = [];

    public OverviewTab? SelectedTab
    {
        get => _selectedTab;
        set => Set(ref _selectedTab, value);
    }

    /// <summary>Clean, no rule applies, errors, not reviewed and rules without a hit, one line each.</summary>
    public ObservableCollection<string> Notes { get; } = [];

    /// <summary>Every pull request and every rule (chip "Full matrix"): one wide table per category.</summary>
    public bool FullMatrix
    {
        get => _fullMatrix;
        set
        {
            if (_fullMatrix != value)
            {
                Set(ref _fullMatrix, value);
                Reload(value);
            }
        }
    }

    /// <summary>Title of the side panel: the pull request and the rule of the chosen cell.</summary>
    public string? CellTitle
    {
        get => _cellTitle;
        private set => Set(ref _cellTitle, value);
    }

    /// <summary>The findings of the chosen cell, shown in the side panel.</summary>
    public ObservableCollection<CellFinding> CellFindings { get; } = [];

    public string? Problem
    {
        get => _problem;
        private set => Set(ref _problem, value);
    }

    public RelayCommand OpenPageCommand { get; }

    public RelayCommand GoThroughCommand { get; }

    public RelayCommand RunAgainCommand { get; }

    public RelayCommand AllCommand { get; }

    /// <summary>Opens the findings of the pull request of the chosen cell.</summary>
    public RelayCommand OpenCellCommand { get; }

    public void Reload(bool all) => Loading = LoadLatest("Building the overview …", () =>
    {
        try
        {
            var rows = _session.Workflow.PullRequests();
            var reviewed = rows.Where(r => r.Reviewed).Select(r => r.PullRequest.Id).ToList();
            var overview = _session.Workflow.Overview(reviewed, all, wide: true);
            return (view: (OverviewView?)overview.View, page: overview.Page, problem: overview.PageProblem,
                withFindings: rows.Where(r => r.Undecided > 0 && !r.Changed).Select(r => r.PullRequest.Id).ToList());
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException or TaskCanceledException)
        {
            _context.Log.Warning("review", "overview not built", ex);
            return (view: (OverviewView?)null, page: Loaded.None, problem: Loaded.Problem(ex.Message), withFindings: new List<int>());
        }
    }, loaded =>
    {
        Show(loaded.view);
        _page = loaded.page;
        Problem = loaded.problem;
        _withFindings = loaded.withFindings;
        OpenPageCommand.Refresh();
        GoThroughCommand.Refresh();
    });

    /// <summary>Shows the findings of a cell in the side panel: the row names the pull request, the column the rule; a
    /// cell outside the rule columns shows every finding of the pull request.</summary>
    public void SelectCell(OverviewGrid table, int row, int column)
    {
        ArgumentNullException.ThrowIfNull(table);
        CellFindings.Clear();
        _cellPullRequest = null;
        CellTitle = null;
        if (row < 0 || row >= table.Rows.Count || table.PullRequestColumn is not { } prColumn
            || !int.TryParse(table.Rows[row][prColumn].TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out var pullRequest))
        {
            OpenCellCommand.Refresh();
            return;
        }

        var rule = column >= 0 && column < table.Columns.Count && table.IsRuleColumn(column) ? ReviewOverview.RuleOfColumn(table.Columns[column]) : null;
        var findings = _session.Workflow.SavedReview(pullRequest)?.Findings ?? [];
        foreach (var finding in findings.Where(f => rule is null || f.RuleId == rule).OrderBy(f => f.Severity).ThenBy(f => f.File, StringComparer.Ordinal))
        {
            CellFindings.Add(new CellFinding(finding));
        }

        _cellPullRequest = pullRequest;
        CellTitle = string.Create(CultureInfo.InvariantCulture, $"#{pullRequest}{(rule is null ? "" : " · " + rule)} · {CellFindings.Count} finding{(CellFindings.Count == 1 ? "" : "s")}");
        OpenCellCommand.Refresh();
    }

    private void Show(OverviewView? view)
    {
        Text = view is null ? "" : Render(view);
        Markdown = view is null ? "" : OverviewMarkdown.Render(view);
        Header = view?.Header ?? "";
        Status = view?.Status;
        Legend = view?.Legend.Replace(" · full matrix: --all", "", StringComparison.Ordinal) ?? "";
        var chosen = SelectedTab?.Name;
        Tabs.Clear();
        Notes.Clear();
        CellFindings.Clear();
        CellTitle = null;
        _cellPullRequest = null;
        OpenCellCommand.Refresh();
        if (view is null)
        {
            SelectedTab = null;
            return;
        }

        var grids = view.Tables.Select(OverviewGrid.From).ToList();
        Tabs.Add(new OverviewTab(AllCategories, grids));
        foreach (var grid in grids)
        {
            Tabs.Add(new OverviewTab(grid.Category, [grid]));
        }

        foreach (var note in view.Notes)
        {
            Notes.Add(note);
        }

        SelectedTab = Tabs.FirstOrDefault(t => t.Name == chosen) ?? Tabs[0];
    }

    /// <summary>The overview as text: header, status, tables per category with their notes, notes, legend.</summary>
    public static string Render(OverviewView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        var text = new StringBuilder().AppendLine(view.Header);
        if (view.Status is { } status)
        {
            text.AppendLine(status);
        }

        foreach (var table in view.Tables)
        {
            text.AppendLine().AppendLine(table.Title);
            var widths = table.Columns.Select((c, i) => Math.Max(c.Length, table.Rows.Select(r => i < r.Length ? r[i].Length : 0).DefaultIfEmpty(0).Max())).ToArray();
            text.AppendLine(string.Join("  ", table.Columns.Select((c, i) => c.PadRight(widths[i]))).TrimEnd());
            foreach (var row in table.Rows)
            {
                text.AppendLine(string.Join("  ", row.Select((c, i) => i < widths.Length ? c.PadRight(widths[i]) : c)).TrimEnd());
            }

            if (table.Note is { } note)
            {
                text.AppendLine(note);
            }
        }

        if (view.Notes.Count > 0)
        {
            text.AppendLine();
            foreach (var note in view.Notes)
            {
                text.AppendLine(note);
            }
        }

        return text.AppendLine().Append(view.Legend).ToString().TrimEnd();
    }
}

/// <summary>A tab of "Last run": its name and the tables it shows.</summary>
public sealed record OverviewTab(string Name, IReadOnlyList<OverviewGrid> Tables);

/// <summary>One table of the overview for a data grid: title, column titles and rows as the core made them (decision 43).
/// <see cref="Category"/> is the category name from the title.</summary>
public sealed record OverviewGrid(string Title, string Category, IReadOnlyList<string> Columns, IReadOnlyList<string[]> Rows, string? Note)
{
    /// <summary>Columns that stay in place while a wide table scrolls: up to "Author".</summary>
    public int Frozen => Columns.ToList().IndexOf("Author") + 1;

    /// <summary>Index of the column "PR", or null.</summary>
    public int? PullRequestColumn => Columns.ToList().IndexOf("PR") is var i and >= 0 ? i : null;

    public static OverviewGrid From(OverviewTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var category = table.Title.Split(" · ")[0];
        return new OverviewGrid(table.Title, category.Length > 0 ? category : "more", table.Columns, table.Rows, table.Note);
    }

    /// <summary>A column of a rule: between "Author" and "Findings" in a matrix.</summary>
    public bool IsRuleColumn(int column)
    {
        var author = Columns.ToList().IndexOf("Author");
        var findings = Columns.ToList().IndexOf("Findings");
        return author >= 0 && column > author && (findings < 0 || column < findings);
    }
}

/// <summary>A finding in the side panel of "Last run".</summary>
public sealed record CellFinding(ReviewFinding Finding)
{
    public string Mark => Reviewer.Mark(Finding.Severity);

    public string Severity => GymClassify.Name(Finding.Severity) + " · " + Finding.Level;

    public string Rule => Finding.RuleId;

    public string Place => Finding.File is null ? "" : Finding.Line is { } line ? string.Create(CultureInfo.InvariantCulture, $"{Finding.File}:{line}") : Finding.File;

    public string Message => Finding.Message;
}

/// <summary>A finding in the list of the findings page: severity, rule, place and what was decided.</summary>
public sealed class FindingRow(int index, QueueItem item) : ObservableObject
{
    private string _decision = "open";

    public int Index { get; } = index;

    public QueueItem Item { get; } = item;

    /// <summary>"🔴 critical", "🟠 major", "🟡 minor".</summary>
    public string Severity => Reviewer.Mark(Item.Finding.Severity) + " " + GymClassify.Name(Item.Finding.Severity);

    public string Level => Item.Finding.Level;

    public string Rule => Item.Finding.RuleId;

    public string RuleTitle => Item.Finding.RuleTitle;

    public string PullRequest => "#" + Item.Review.PullRequest.ToString(CultureInfo.InvariantCulture);

    /// <summary>"OrderWorker.cs:11" (file name only; the tooltip has the path).</summary>
    public string Location => Item.Finding.File is not { } file ? "(no file)"
        : Path.GetFileName(file) + (Item.Finding.Line is { } line ? ":" + line.ToString(CultureInfo.InvariantCulture) : "");

    public string FilePath => Item.Finding.File ?? "";

    /// <summary>"open", "posted", "wrong", "skipped".</summary>
    public string Decision
    {
        get => _decision;
        set => Set(ref _decision, value);
    }
}

/// <summary>"Going through findings" (requirements "Going through findings" and "Missed problem"): a list of all
/// findings left and the chosen one right, with Previous / Next, as the design board "PRDetail" (owner test 19.12.2026).</summary>
public sealed class FindingQueueViewModel : BusyViewModel
{
    public static readonly IReadOnlyList<string> Reasons =
        ["", "Correct and important", "Correct, but not worth a comment", "Wrong: rule too broad", "Wrong: context not seen"];

    private readonly ManagerContext _context;
    private readonly ReviewSession _session;
    private readonly IReviewNavigator _review;
    private readonly ITrainNavigator _train;
    private readonly IReadOnlyList<int> _pullRequests;
    private readonly List<QueueItem> _items = [];
    private readonly HashSet<int> _decided = [];
    private int _index;
    private FindingExcerpt? _excerpt;
    private string _reason = "";
    private string? _message;
    private string? _wrongRule;
    private string _missedRule = "";
    private string _missedFile = "";
    private string _missedLine = "";

    public FindingQueueViewModel(ManagerContext context, ReviewSession session, IReadOnlyList<int> pullRequests, IReviewNavigator review, ITrainNavigator train)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(session);
        _context = context;
        _session = session;
        _pullRequests = pullRequests;
        _review = review;
        _train = train;
        PostCommand = new AsyncCommand(() => DecideAsync(TriageDecision.Post), () => Current is not null && !IsDecided);
        WrongCommand = new AsyncCommand(() => DecideAsync(TriageDecision.Wrong), () => Current is not null && !IsDecided);
        SkipCommand = new AsyncCommand(() => DecideAsync(TriageDecision.Skip), () => Current is not null && !IsDecided);
        BackCommand = new RelayCommand(() => Move(_index - 1), () => _index > 0);
        NextCommand = new RelayCommand(() => Move(_index + 1), () => _index < _items.Count - 1);
        MeasureAgainCommand = new RelayCommand(() => _train.Measure([_wrongRule!]), () => _wrongRule is not null);
        OpenInAzureCommand = new RelayCommand(() => _context.Shell.OpenUrl(_session.Workflow.Url(Current!.Review.PullRequest)), () => Current is not null);
        RunAgainCommand = new RelayCommand(() => _review.OpenRunReview([Current!.Review.PullRequest], start: false), () => Current is not null);
        ToDoCommand = new RelayCommand(() => _review.OpenToDo());
        MissedCommand = new AsyncCommand(MissedAsync, () => Current is not null && _missedRule.Length > 0 && _missedFile.Length > 0);
        foreach (var command in new[] { PostCommand, WrongCommand, SkipCommand, MissedCommand })
        {
            command.Failed += (_, ex) => Message = ex.Message;
        }

        Loading = LoadLatest("Reading findings …", () => _session.Workflow.Queue(_pullRequests), queue =>
        {
            _items.AddRange(queue);
            foreach (var (item, i) in _items.Select((item, i) => (item, i)))
            {
                Items.Add(new FindingRow(i, item));
            }

            Move(0);
        });
    }

    public QueueItem? Current => _index < _items.Count ? _items[_index] : null;

    /// <summary>All findings of the pull requests, most severe first; the list on the left.</summary>
    public ObservableCollection<FindingRow> Items { get; } = [];

    /// <summary>The finding chosen in the list; choosing one shows it.</summary>
    public FindingRow? Selected
    {
        get => _index < Items.Count ? Items[_index] : null;
        set
        {
            if (value is not null && value.Index != _index)
            {
                Move(value.Index);
            }
        }
    }

    /// <summary>"Next ›": the next finding, decided or not.</summary>
    public RelayCommand NextCommand { get; }

    /// <summary>Message and fix as Markdown, rendered by the window.</summary>
    public string FindingMarkdown => Current is not { Finding: var f } ? ""
        : f.Message + (string.IsNullOrWhiteSpace(f.Fix) ? "" : "\n\n**Fix:** " + f.Fix);

    /// <summary>The code of the excerpt, without numbers; <see cref="CodeFirstLine"/> and <see cref="CodeMarkedLine"/>
    /// place it in the file.</summary>
    public string CodeText => _excerpt is null || _excerpt.NotInPullRequest ? "" : string.Join("\n", _excerpt.Lines.Select(l => l.Text));

    public int CodeFirstLine => _excerpt is { Lines.Count: > 0 } excerpt ? excerpt.Lines[0].Number : 1;

    public int CodeMarkedLine => _excerpt?.Lines.FirstOrDefault(l => l.Marked)?.Number ?? 0;

    public string CodeFile => Current?.Finding.File ?? "";

    public bool HasCode => CodeText.Length > 0;

    /// <summary>"(the file is not in the pull request)" when there is no code to show.</summary>
    public string? CodeNote => _excerpt is { NotInPullRequest: true } ? "The file is not in the pull request." : null;

    public bool IsDecided => _decided.Contains(_index);

    public bool IsDone => _items.Count > 0 && _decided.Count == _items.Count;

    /// <summary>"1 of 4".</summary>
    public string Position => _items.Count == 0 ? "no findings wait for a decision"
        : string.Create(CultureInfo.InvariantCulture, $"{Math.Min(_index + 1, _items.Count)} of {_items.Count}");

    /// <summary>"#42 Add order worker · Demo Author · feature → main".</summary>
    public string PullRequest => Current is not { } item ? ""
        : string.Create(CultureInfo.InvariantCulture, $"#{item.Review.PullRequest} {item.Review.Title} · {item.Review.Author ?? "unknown author"} · {item.Review.SourceRef.Replace("refs/heads/", "", StringComparison.Ordinal)}");

    /// <summary>"critical · L3 · DEMO-003 Dispose disposable fields · observe".</summary>
    public string Rule => Current is not { Finding: var f } ? ""
        : $"{GymClassify.Name(f.Severity)} · {f.Level} · {f.RuleId} {f.RuleTitle} · {ProjectService.StatusName(f.Status)}";

    /// <summary>"src/Demo/OrderWorker.cs:11".</summary>
    public string Location => Current is not { Finding: var f } ? "" : f.File is null ? "(no file)"
        : f.Line is { } line ? string.Create(CultureInfo.InvariantCulture, $"{f.File}:{line}") : f.File;

    public string FindingMessage => Current?.Finding.Message ?? "";

    public string Fix => Current?.Finding.Fix ?? "";

    /// <summary>A note for findings of observe rules: they post only when the user decides so.</summary>
    public string? ObserveNote => Current is { Finding.Status: RuleStatus.Observe }
        ? "The rule is in observe: it posts only when you decide so." : null;

    /// <summary>The code around the line; the marked line starts with "&gt;&gt;".</summary>
    public string Code => _excerpt is null ? "" : _excerpt.NotInPullRequest ? "(the file is not in the pull request)"
        : string.Join(Environment.NewLine, _excerpt.Lines.Select(l => string.Create(CultureInfo.InvariantCulture, $"{(l.Marked ? ">>" : "  ")} {l.Number,4} | {l.Text}")));

    /// <summary>The comment as it will appear in the pull request.</summary>
    public string Comment => Current is null ? "" : ReviewWorkflow.Comment(Current);

    public string Reason
    {
        get => _reason;
        set => Set(ref _reason, value ?? "");
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    /// <summary>"Measure DEMO-003 again now" after a wrong finding.</summary>
    public string? MeasureAgainLabel => _wrongRule is null ? null : $"Measure {_wrongRule} again now";

    public string MissedRule
    {
        get => _missedRule;
        set
        {
            Set(ref _missedRule, value?.Trim() ?? "");
            MissedCommand.Refresh();
        }
    }

    public string MissedFile
    {
        get => _missedFile;
        set
        {
            Set(ref _missedFile, value?.Trim() ?? "");
            MissedCommand.Refresh();
        }
    }

    public string MissedLine
    {
        get => _missedLine;
        set => Set(ref _missedLine, value?.Trim() ?? "");
    }

    public AsyncCommand PostCommand { get; }

    public AsyncCommand WrongCommand { get; }

    public AsyncCommand SkipCommand { get; }

    public RelayCommand BackCommand { get; }

    public RelayCommand MeasureAgainCommand { get; }

    public RelayCommand OpenInAzureCommand { get; }

    public RelayCommand RunAgainCommand { get; }

    public RelayCommand ToDoCommand { get; }

    public AsyncCommand MissedCommand { get; }

    private async Task DecideAsync(TriageDecision decision)
    {
        var item = Current!;
        var reason = _reason.Length > 0 ? _reason : null;
        var text = await _context.Jobs.Run($"{decision} finding {item.Finding.Number} of #{item.Review.PullRequest}",
            (_, _) => _session.Workflow.Decide(item, decision, reason));
        _context.Log.Info("triage", $"#{item.Review.PullRequest} {item.Finding.RuleId} {Location}: {decision}{(reason is null ? "" : " (" + reason + ")")}");
        _decided.Add(_index);
        if (_index < Items.Count)
        {
            Items[_index].Decision = decision switch
            {
                TriageDecision.Post => "posted",
                TriageDecision.Wrong => "wrong",
                _ => "skipped",
            };
        }

        _wrongRule = decision == TriageDecision.Wrong ? item.Finding.RuleId : null;
        Message = text + (IsDone ? " All findings decided." : "");
        Reason = "";
        OnPropertyChanged(nameof(MeasureAgainLabel));
        MeasureAgainCommand.Refresh();
        var next = Enumerable.Range(_index + 1, Math.Max(0, _items.Count - _index - 1)).FirstOrDefault(i => !_decided.Contains(i), -1);
        if (next >= 0)
        {
            Move(next);
        }
        else
        {
            Refresh();
        }
    }

    private async Task MissedAsync()
    {
        var pr = Current!.Review.PullRequest;
        int? line = int.TryParse(_missedLine, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
        var (rule, file) = (_missedRule, _missedFile);
        var name = await _context.Jobs.Run("Report a missed problem", (_, _) => _session.Workflow.Missed(pr, rule, file, line));
        _context.Log.Info("triage", $"#{pr}: missed {rule} {file}:{line}");
        Message = $"{rule}: test case '{name}' added. Measure the rule again to see if it finds it.";
        _wrongRule = rule;
        OnPropertyChanged(nameof(MeasureAgainLabel));
        MeasureAgainCommand.Refresh();
    }

    private void Move(int index)
    {
        _index = Math.Clamp(index, 0, Math.Max(0, _items.Count - 1));
        _excerpt = null;
        Refresh();
        if (Current is { } item)
        {
            _ = LoadExcerptAsync(item);
        }
    }

    private async Task LoadExcerptAsync(QueueItem item)
    {
        try
        {
            var excerpt = await InBackground("Reading the code …", () => _session.Workflow.Excerpt(item)).ConfigureAwait(true);
            if (ReferenceEquals(Current, item))
            {
                _excerpt = excerpt;
                foreach (var name in new[] { nameof(Code), nameof(CodeText), nameof(CodeFirstLine), nameof(CodeMarkedLine), nameof(HasCode), nameof(CodeNote) })
                {
                    OnPropertyChanged(name);
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException)
        {
            _context.Log.Warning("review", "code of the finding not readable", ex);
        }
    }

    private void Refresh()
    {
        foreach (var name in new[] { nameof(Current), nameof(IsDecided), nameof(IsDone), nameof(Position), nameof(PullRequest), nameof(Rule),
            nameof(Location), nameof(FindingMessage), nameof(Fix), nameof(ObserveNote), nameof(Code), nameof(Comment),
            nameof(Selected), nameof(FindingMarkdown), nameof(CodeText), nameof(CodeFirstLine), nameof(CodeMarkedLine), nameof(CodeFile),
            nameof(HasCode), nameof(CodeNote) })
        {
            OnPropertyChanged(name);
        }

        foreach (var command in new[] { PostCommand, WrongCommand, SkipCommand, MissedCommand })
        {
            command.Refresh();
        }

        BackCommand.Refresh();
        NextCommand.Refresh();
        OpenInAzureCommand.Refresh();
        RunAgainCommand.Refresh();
    }
}

/// <summary>Typed values for the tuples that background loads of the review pages return, so no casts are needed.</summary>
internal static class Loaded
{
    /// <summary>No text: no problem, or no page.</summary>
    public static string? None => null;

    public static IReadOnlyList<PullRequestRow> NoPullRequests => [];

    /// <summary>A problem text, typed as optional like <see cref="None"/>.</summary>
    public static string? Problem(string text) => text;
}
