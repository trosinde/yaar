using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Review;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>An open pull request as the pages show it.</summary>
public sealed class PullRequestItem(PullRequestRow row) : ObservableObject
{
    private bool _isSelected;
    private string _shared = "–";
    private bool _canShare;

    public PullRequestRow Row { get; } = row;

    public int Id => Row.PullRequest.Id;

    public string Title => Row.PullRequest.Title;

    public string Author => Row.PullRequest.Author;

    public string Branch => Row.PullRequest.SourceRef.Replace("refs/heads/", "", StringComparison.Ordinal);

    /// <summary>"07:10 · 4 rules", "not reviewed".</summary>
    public string LastReview => Row.Review is { } review
        ? string.Create(CultureInfo.InvariantCulture, $"{review.Rules.Count} rules · {review.Selection ?? "selection unknown"}")
            + (review.Imported is { } imported ? " · imported " + imported.Imported.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "")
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
        : string.Join(" · ", FindingGroups.Fold<TriageDecision>(review, _ => null).Select(e => e.Finding).GroupBy(f => f.Severity).OrderBy(g => g.Key)
            .Select(g => string.Create(CultureInfo.InvariantCulture, $"{g.Count()} {GymClassify.Name(g.Key)}")));

    /// <summary>Where the review is (change add-review-results-sync): "shared", "waiting", "from a colleague", "only here", or "–".</summary>
    public string Shared
    {
        get => _shared;
        set
        {
            Set(ref _shared, value);
            OnPropertyChanged(nameof(SharedHint));
        }
    }

    /// <summary>What the icon in the column "Shared" means, for its tooltip (change tidy-pull-request-list).</summary>
    public string SharedHint => _shared switch
    {
        "shared" => "Shared: the YAAR server has this review",
        "waiting" => "Waiting: your review, not on the YAAR server yet",
        "from a colleague" => "From a colleague: fetched, it cost nothing here",
        "only here" => "Only here: on this computer, no YAAR server is set",
        _ => "Not reviewed",
    };

    /// <summary>The review can be sent now with "Share now".</summary>
    public bool CanShare
    {
        get => _canShare;
        set => Set(ref _canShare, value);
    }

    /// <summary>"1 / 3" decided of all findings.</summary>
    public string Decided => Row.Findings == 0 ? "–" : string.Create(CultureInfo.InvariantCulture, $"{Row.Findings - Row.Undecided} / {Row.Findings}");

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }
}

/// <summary>A rule waiting in training, on "To do".</summary>
public sealed record WaitingRule(string RuleId, string Title, string Why, string Action, bool IsReady = false);

/// <summary>"To do" (requirement "To do"): what waits in Review and in Train, each with one next step.</summary>
public sealed class ToDoPageViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private readonly ReviewSession _session;
    private readonly IReviewNavigator _review;
    private readonly ITrainNavigator _train;
    private string? _problem;
    private int _undecided;
    private bool _loaded;
    private ReviewPulse? _pulse;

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
        OpenReviewCommand = new RelayCommand(() => _review.OpenPullRequests());
        OpenTrainCommand = new RelayCommand(() => _train.OpenRules());
        OpenReportingCommand = new RelayCommand(() => _review.OpenQualityReport());
        Reload();
    }

    /// <summary>Whether a model can be called; what starts a review is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    /// <summary>Pull requests with undecided findings.</summary>
    public ObservableCollection<PullRequestItem> PullRequests { get; } = [];

    public ObservableCollection<WaitingRule> Rules { get; } = [];

    /// <summary>"Go through 4 findings".</summary>
    public string GoThroughLabel => _undecided == 1 ? "Go through 1 finding" : string.Create(CultureInfo.InvariantCulture, $"Go through {_undecided} findings");

    /// <summary>"10 things wait for you."; empty until the first read is done.</summary>
    public string Lead => !_loaded ? "" : (_undecided + Rules.Count) switch
    {
        0 => "Nothing waits for you.",
        1 => "1 thing waits for you.",
        var n => string.Create(CultureInfo.InvariantCulture, $"{n} things wait for you."),
    };

    /// <summary>"4 findings in 2 pull requests" or "Nothing waits for a decision."</summary>
    public string Summary => _undecided == 0 ? "Nothing waits for a decision."
        : string.Create(CultureInfo.InvariantCulture,
            $"{_undecided} {(_undecided == 1 ? "finding" : "findings")} in {PullRequests.Count} {(PullRequests.Count == 1 ? "pull request" : "pull requests")}");

    /// <summary>"3 rules" or "No rule waits for a next step."</summary>
    public string RulesSummary => Rules.Count switch
    {
        0 => "No rule waits for a next step.",
        1 => "1 rule",
        var n => string.Create(CultureInfo.InvariantCulture, $"{n} rules"),
    };

    /// <summary>The blocks follow the areas: an area that is not shown has no block here.</summary>
    public bool ShowsReview { get; } = NavigationMap.IsVisible(Area.Review);

    public bool ShowsTrain { get; } = NavigationMap.IsVisible(Area.Train);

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

    /// <summary>"Open Review" and "Open Train" at the two blocks.</summary>
    public RelayCommand OpenReviewCommand { get; }

    public RelayCommand OpenTrainCommand { get; }

    /// <summary>"Open reporting" at the tile with the critical and major share.</summary>
    public RelayCommand OpenReportingCommand { get; }

    /// <summary>The numbers of the two tiles (change add-todo-report-tiles); null until read or when not readable.</summary>
    public ReviewPulse? Pulse
    {
        get => _pulse;
        private set
        {
            Set(ref _pulse, value);
            OnPropertyChanged(nameof(HasPulse));
        }
    }

    public bool HasPulse => _pulse is not null && ShowsReview;

    public void Reload() => Loading = LoadLatest("Reading pull requests and rules …", () =>
    {
        var (rows, problem) = WaitingCounts.ReadPullRequests(_context, _session);
        return (rows, rules: WaitingCounts.ReadRules(_session), ready: _session.Readiness(), pulse: _session.Pulse(), problem);
    }, loaded =>
    {
        _loaded = true;
        Pulse = loaded.pulse;
        Problem = loaded.problem;
        if (loaded.rows is not null)
        {
            _context.Waiting.Take(_session.Project.Name, loaded.rows);
        }

        _context.Waiting.Take(_session.Project.Name, loaded.rules);
        PullRequests.Clear();
        foreach (var row in (loaded.rows ?? []).Where(r => r.Waits))
        {
            PullRequests.Add(new PullRequestItem(row));
        }

        _undecided = PullRequests.Sum(p => p.Row.Undecided);
        Rules.Clear();
        // Rules that are ready for released stand on top (change show-ready-for-released).
        foreach (var row in loaded.rules.Where(r => r.Waits && (_context.Access.IsAvailable || !r.NeedsModel))
            .OrderByDescending(r => loaded.ready.GetValueOrDefault(r.Id)?.Ready == true))
        {
            Rules.Add(new WaitingRule(row.Id, row.Title, row.Action switch
            {
                RuleAction.Improve => "no model passed gate 1 · " + (row.Quality ?? ""),
                RuleAction.ReleaseObserve => "passed with " + row.Model + " · ready for observe",
                RuleAction.ReleaseReleased => loaded.ready.GetValueOrDefault(row.Id)?.ReadinessText ?? "observe · release when it held up",
                _ => "not measured yet",
            }, RuleRowViewModel.Label(row.Action), loaded.ready.GetValueOrDefault(row.Id)?.Ready == true));
        }

        OnPropertyChanged(nameof(GoThroughLabel));
        OnPropertyChanged(nameof(Lead));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(RulesSummary));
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
    private string? _lastSync;
    private string? _shareMessage;
    private bool _synced;
    private PullRequestItem? _chosen;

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
        OpenCommand = new RelayCommand(p => Open((PullRequestItem)p!), p => p is PullRequestItem item && (item.Row.Reviewed || _context.Access.IsAvailable));
        SyncCommand = new AsyncCommand(SyncAsync, () => HasServer);
        SyncCommand.Failed += (_, ex) => LastSync = ex.Message;
        ShareCommand = new AsyncCommand(p => ShareAsync((PullRequestItem)p!), p => p is PullRequestItem { CanShare: true });
        ShareCommand.Failed += (_, ex) => ShareMessage = ex.Message;
        Reload();
    }

    /// <summary>A YAAR server is set for the project (change add-review-results-sync).</summary>
    public bool HasServer => _context.ResultsSync.Server(_session.Project.Name) is not null;

    /// <summary>"Last sync 14:02 · 1 sent · 3 fetched · 1 waiting", or why it failed; null before the first.</summary>
    public string? LastSync
    {
        get => _lastSync;
        private set => Set(ref _lastSync, value);
    }

    /// <summary>What the server did with "Share now".</summary>
    public string? ShareMessage
    {
        get => _shareMessage;
        private set => Set(ref _shareMessage, value);
    }

    /// <summary>"Sync": sends what waits and fetches what is new, as a job; the automatic sync on opening is the same job.</summary>
    public AsyncCommand SyncCommand { get; }

    /// <summary>"Share now" of one review.</summary>
    public AsyncCommand ShareCommand { get; }

    /// <summary>Whether a model can be called; what starts a review is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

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

    /// <summary>The marked row: the pull request opened last, also after the list was read again.</summary>
    public PullRequestItem? Chosen
    {
        get => _chosen;
        set => Set(ref _chosen, value);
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
        var (rows, problem) = WaitingCounts.ReadPullRequests(_context, _session);
        return (rows, problem);
    }, loaded =>
    {
        Problem = loaded.problem;
        if (loaded.rows is not null)
        {
            _context.Waiting.Take(_session.Project.Name, loaded.rows);
        }

        var ticked = _all.Where(p => p.IsSelected).Select(p => p.Id).ToHashSet();
        _all = [.. (loaded.rows ?? []).Select(r => new PullRequestItem(r) { IsSelected = ticked.Contains(r.PullRequest.Id) })];
        ShowShared();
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

        // Opening the list syncs once, as the same visible job as "Sync" (owner, 2026-12-21: no invisible mechanism).
        if (!_synced && HasServer && loaded.problem is null)
        {
            _synced = true;
            _ = SyncCommand.ExecuteAsync();
        }
    });

    private async Task SyncAsync()
    {
        var (sync, project, repository) = (_context.ResultsSync, _session.Project.Name, _session.Project.Repository);
        var result = await _context.Jobs.Run("Sync review results", (step, cancel) =>
            sync.SyncAsync(project, [repository], step, cancel).GetAwaiter().GetResult(), canStop: true);
        _context.Log.Info("reviews", result.Text);
        LastSync = result.Text;
        if (result.Fetched > 0)
        {
            Reload();
        }
        else
        {
            ShowShared();
        }
    }

    private async Task ShareAsync(PullRequestItem item)
    {
        ShareMessage = null;
        var (sync, project, review) = (_context.ResultsSync, _session.Project.Name, item.Row.Review!);
        var answer = await _context.Jobs.Run(string.Create(CultureInfo.InvariantCulture, $"Share review of #{item.Id}"),
            (_, cancel) => sync.ShareAsync(project, review, cancel).GetAwaiter().GetResult());
        ShareMessage = string.Create(CultureInfo.InvariantCulture, $"#{item.Id}: {answer.Text}");
        ShowShared();
    }

    /// <summary>Fills the column "Shared" from the state of the last sync.</summary>
    private void ShowShared()
    {
        var sync = _context.ResultsSync;
        var project = _session.Project.Name;
        var hasServer = sync.Server(project) is not null;
        LastSync = hasServer ? sync.LastSync(project)?.Text ?? "Not synced yet." : null;
        foreach (var item in _all)
        {
            var state = item.Row.Review is { } review ? sync.StateOf(project, review) : (SharedState?)null;
            item.Shared = state switch
            {
                SharedState.Shared => "shared",
                SharedState.Waiting => "waiting",
                SharedState.FromColleague => "from a colleague",
                SharedState.OnlyHere => "only here",
                _ => "–",
            };
            item.CanShare = hasServer && state is SharedState.Waiting;
        }

        OnPropertyChanged(nameof(HasServer));
        SyncCommand.Refresh();
        ShareCommand.Refresh();
    }

    private static bool Matches(string view, PullRequestItem item) => view switch
    {
        "Needs decision" => item.Row.Undecided > 0 && !item.Row.Changed,
        "Changed since review" => item.Row.Changed,
        "Not reviewed" => !item.Row.Reviewed,
        _ => true,
    };

    private void Filter()
    {
        var chosen = _chosen?.Id;
        Rows.Clear();
        foreach (var item in _all.Where(p => Matches(_view, p)))
        {
            Rows.Add(item);
        }

        Chosen = Rows.FirstOrDefault(p => p.Id == chosen);
        OnPropertyChanged(nameof(Counts));
        OnPropertyChanged(nameof(ReviewSelectedLabel));
        OnPropertyChanged(nameof(AllSelected));
        ReviewSelectedCommand.Refresh();
    }

    private void Open(PullRequestItem item)
    {
        Chosen = item; // Back shows the list with this row in view
        // Without model access the findings of the older commit are all there is to show.
        if (item.Row.Reviewed && (!item.Row.Changed || !_context.Access.IsAvailable))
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
        StartCommand = new AsyncCommand(StartAsync, () => _open.Count > 0 && _context.Access.IsAvailable);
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

    /// <summary>Whether a model can be called; what starts a review is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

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
                categories: ProjectService.Categories(_session.Project.Rules),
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
            var onlyMissing = _skipUnchanged;
            var estimate = await InBackground("Counting rules …", () => onlyMissing
                ? _session.Workflow.EstimateMissing(ReviewSession.Selection(filter), targets)
                : _session.Workflow.Estimate(ReviewSession.Selection(filter), targets.Count)).ConfigureAwait(true);
            // With results kept, the calls are no longer pull requests × rules.
            var rules = estimate.Calls == estimate.PullRequests * estimate.Rules ? $"× {estimate.Rules} rules" : $"· only rules without a result, of {estimate.Rules}";
            EstimateText = string.Create(CultureInfo.InvariantCulture,
                $"At most {estimate.Calls} model calls · {estimate.PullRequests} pull requests {rules}{(estimate.Unchanged > 0 ? $" · {estimate.Unchanged} unchanged skipped" : "")} · rules without a matching file cost nothing · an incomplete finding costs one more");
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
        _context.Log.Info("review", $"run: {targets.Count} pull requests · {filter.Category ?? "all categories"} · {filter.Status} · only missing rules {skip}");
        IReadOnlyList<ReviewRunLine> lines;
        UsagePush? usage = null;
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
                var done = _session.Workflow.Run(targets, ReviewSession.Selection(filter), skip, AppVersion,
                    line =>
                    {
                        _context.Log.Info("review", $"#{line.PullRequest}: {line.Result}");
                        dispatcher.Post(() => Lines.Add(line));
                    }, steps, cancel: linked.Token);
                if (done.Any(l => !l.Skipped))
                {
                    // One push per run (change add-direct-push, design D1); a problem never fails the run. The job keeps its
                    // last review step, so the bar does not jump back.
                    usage = _session.Workflow.CollectUsage();
                    if (usage.Problem is null)
                    {
                        _context.Log.Info("stats", usage.Text);
                    }
                    else
                    {
                        _context.Log.Warning("stats", usage.Text);
                    }
                }

                return done;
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
            $"{lines.Count(l => !l.Skipped)} reviewed, {lines.Count(l => l.Skipped)} skipped, {lines.Count(l => l.Failed)} with errors. Nothing was posted.")
            + (usage?.Problem is null ? "" : " Usage statistics stay local until the next collection.");
        if (await InBackground("Counting findings …", () => WaitingCounts.ReadPullRequests(_context, _session).Rows) is { } rows)
        {
            _context.Waiting.Take(_session.Project.Name, rows);
        }
    }

    private static string AppVersion => ManagerVersion.Text;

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
    private readonly ManagerContext _context;
    private readonly ReviewSession _session;
    private readonly IReviewNavigator _navigator;
    private string _text = "";
    private string _markdown = "";
    private string? _page;
    private string? _problem;
    private List<int> _withFindings = [];
    private OverviewTab? _selectedTab;
    private bool _all;
    private string _header = "";
    private string? _status;
    private string _notes = "";
    private string _legend = "";
    private string? _cellTitle;
    private int? _cellPullRequest;
    private IReadOnlyList<int> _ungrouped = [];
    private CostEstimate _groupingCost = new(0, null, 0);
    private string? _groupText;

    public LastRunPageViewModel(ManagerContext context, ReviewSession session, IReviewNavigator navigator)
    {
        ArgumentNullException.ThrowIfNull(session);
        _context = context;
        _session = session;
        _navigator = navigator;
        OpenPageCommand = new RelayCommand(() => _context.Shell.OpenUrl(_page!), () => _page is not null);
        GoThroughCommand = new RelayCommand(() => _navigator.OpenQueue(_withFindings), () => _withFindings.Count > 0);
        RunAgainCommand = new RelayCommand(() => _navigator.OpenRunReview(null, start: false));
        AllCommand = new RelayCommand(() => Reload(all: !_all));
        CellCommand = new RelayCommand(c => SelectCell((GridCell)c!), c => c is GridCell);
        GoThroughCellCommand = new RelayCommand(() => _navigator.OpenQueue([_cellPullRequest!.Value]), () => _cellPullRequest is not null);
        CloseCellCommand = new RelayCommand(() => CellTitle = null);
        GroupCommand = new AsyncCommand(GroupAsync, () => _ungrouped.Count > 0);
        GroupCommand.Failed += (_, ex) => Problem = ex.Message;
        Reload(all: false);
    }

    /// <summary>Whether a model can be called; what starts a review is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    /// <summary>One tab per rule category, each one table (change-review-pages-to-design 1.6).</summary>
    public ObservableCollection<OverviewTab> Tabs { get; } = [];

    public OverviewTab? SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (Set(ref _selectedTab, value))
            {
                CellTitle = null;
            }
        }
    }

    /// <summary>True while the full matrix is shown; the button then reads "Only hits".</summary>
    public bool ShowsAll
    {
        get => _all;
        private set
        {
            if (Set(ref _all, value))
            {
                OnPropertyChanged(nameof(AllLabel));
            }
        }
    }

    public string AllLabel => _all ? "Only hits" : "Full matrix";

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

    /// <summary>The notes of the overview (clean, no rule applies, errors, rules without a hit), one per line.</summary>
    public string Notes
    {
        get => _notes;
        private set => Set(ref _notes, value);
    }

    public string Legend
    {
        get => _legend;
        private set => Set(ref _legend, value);
    }

    /// <summary>Side panel: "#42 · API-01 – Rule title"; null while no cell is chosen.</summary>
    public string? CellTitle
    {
        get => _cellTitle;
        private set
        {
            Set(ref _cellTitle, value);
            if (value is null)
            {
                CellFindings.Clear();
                _cellPullRequest = null;
                GoThroughCellCommand.Refresh();
            }
        }
    }

    /// <summary>The findings of the chosen cell (pull request and rule, or the whole pull request).</summary>
    public ObservableCollection<CellFinding> CellFindings { get; } = [];

    /// <summary>A click on a cell: parameter <see cref="GridCell"/>.</summary>
    public RelayCommand CellCommand { get; }

    /// <summary>"Go through findings of #42".</summary>
    public RelayCommand GoThroughCellCommand { get; }

    public RelayCommand CloseCellCommand { get; }

    /// <summary>Shows the findings of a cell in the side panel: a rule column gives that rule's findings of the pull
    /// request, any other column all findings of the pull request. The hits row shows nothing.</summary>
    public void SelectCell(GridCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        var table = _selectedTab?.Table;
        if (table?.PullRequests is not { } pullRequests || cell.Row < 0 || cell.Row >= pullRequests.Count || pullRequests[cell.Row] is not { } pr)
        {
            CellTitle = null;
            return;
        }

        var rule = table.RuleIds is { } ids && cell.Column >= 0 && cell.Column < ids.Count ? ids[cell.Column] : null;
        var review = _session.Workflow.SavedReview(pr);
        var findings = review?.Findings.Where(f => rule is null || f.RuleId == rule).OrderBy(f => f.Severity).ThenBy(f => f.File, StringComparer.Ordinal).ThenBy(f => f.Line).ToList() ?? [];
        CellFindings.Clear();
        foreach (var finding in findings)
        {
            CellFindings.Add(new CellFinding(
                Reviewer.Mark(finding.Severity) + " " + GymClassify.Name(finding.Severity), finding.RuleId,
                finding.File is { } file ? file + (finding.Line is { } line ? ":" + line.ToString(CultureInfo.InvariantCulture) : "") : "(no file)",
                finding.Message));
        }

        _cellPullRequest = findings.Count > 0 ? pr : null;
        GoThroughCellCommand.Refresh();
        var title = "#" + pr.ToString(CultureInfo.InvariantCulture) + (review is null ? "" : " " + review.Title);
        CellTitle = (rule is null ? title : title + " · " + rule) + " – " + (findings.Count == 1 ? "1 finding" : findings.Count.ToString(CultureInfo.InvariantCulture) + " findings");
    }

    /// <summary>Header, one text table per category, notes and legend, as on the command line.</summary>
    public string Text
    {
        get => _text;
        private set => Set(ref _text, value);
    }

    /// <summary>The same overview as Markdown from the core; the window renders it as tables (owner test 19.12.2026).</summary>
    public string Markdown
    {
        get => _markdown;
        private set => Set(ref _markdown, value);
    }

    public string? Problem
    {
        get => _problem;
        private set => Set(ref _problem, value);
    }

    public RelayCommand OpenPageCommand { get; }

    public RelayCommand GoThroughCommand { get; }

    public RelayCommand RunAgainCommand { get; }

    public RelayCommand AllCommand { get; }

    /// <summary>"Group findings": findings with one cause of the reviews that were not grouped yet, after the estimate; no rule runs
    /// (change add-finding-groups, D13).</summary>
    public AsyncCommand GroupCommand { get; }

    /// <summary>Some of the reviews are not grouped yet, and nothing or a model is there to do it.</summary>
    public bool CanGroup => _ungrouped.Count > 0 && (_groupingCost.Calls == 0 || _context.Access.IsAvailable);

    /// <summary>What "Group findings" did.</summary>
    public string? GroupText
    {
        get => _groupText;
        private set => Set(ref _groupText, value);
    }

    private async Task GroupAsync()
    {
        var (workflow, pullRequests) = (_session.Workflow, _ungrouped);
        if (!_context.Shell.Confirm($"Group the findings of {FindingGroupService.ReviewsText(pullRequests.Count)}? {_groupingCost.Text}. No rule runs again, and your decisions stay."))
        {
            return;
        }

        GroupText = await _context.Jobs.Run("Group findings", (step, cancel) => workflow.GroupSaved(pullRequests, ManagerVersion.Text, step.Report, cancel), canStop: true);
        _context.Log.Info("review", GroupText);
        Reload(_all);
        await Loading.ConfigureAwait(true);
    }

    public void Reload(bool all) => Loading = LoadLatest<(string text, string markdown, OverviewView? view, string? page, string? problem, List<int> withFindings, (IReadOnlyList<int> PullRequests, CostEstimate Cost) grouping)>("Building the overview …", () =>
    {
        try
        {
            var rows = _session.Workflow.PullRequests();
            var reviewed = rows.Where(r => r.Reviewed).Select(r => r.PullRequest.Id).ToList();
            var overview = _session.Workflow.Overview(reviewed, all, wide: true);
            return (text: Render(overview.View), markdown: OverviewMarkdown.Render(overview.View), view: overview.View, page: overview.Page,
                problem: overview.PageProblem, withFindings: rows.Where(r => r.Undecided > 0 && !r.Changed).Select(r => r.PullRequest.Id).ToList(),
                grouping: _session.Workflow.EstimateGrouping(reviewed));
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException or TaskCanceledException)
        {
            _context.Log.Warning("review", "overview not built", ex);
            return (text: "", markdown: "", view: null, page: Loaded.None, problem: Loaded.Problem(ex.Message), withFindings: new List<int>(), grouping: ([], new CostEstimate(0, null, 0)));
        }
    }, loaded =>
    {
        ShowsAll = all;
        Text = loaded.text;
        Markdown = loaded.markdown;
        var chosen = _selectedTab?.Category;
        Tabs.Clear();
        foreach (var table in loaded.view?.Tables ?? [])
        {
            Tabs.Add(new OverviewTab(table));
        }

        SelectedTab = Tabs.FirstOrDefault(t => t.Category == chosen) ?? Tabs.FirstOrDefault();
        Header = loaded.view?.Header ?? "";
        Status = loaded.view?.Status;
        Notes = string.Join("\n", loaded.view?.Notes ?? []);
        Legend = loaded.view?.Legend ?? "";
        CellTitle = null;
        _page = loaded.page;
        Problem = loaded.problem;
        _withFindings = loaded.withFindings;
        (_ungrouped, _groupingCost) = loaded.grouping;
        OnPropertyChanged(nameof(CanGroup));
        GroupCommand.Refresh();
        OpenPageCommand.Refresh();
        GoThroughCommand.Refresh();
    });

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

/// <summary>The version of the manager in the usage records.</summary>
internal static class ManagerVersion
{
    public static string Text { get; } = typeof(ManagerVersion).Assembly.GetName().Version?.ToString() ?? "0.0.0";
}

/// <summary>A cell of a table on screen: row and column index as the core gave them.</summary>
public sealed record GridCell(int Row, int Column);

/// <summary>A finding in the side panel of "Last run".</summary>
public sealed record CellFinding(string Severity, string Rule, string Location, string Message);

/// <summary>A tab of "Last run": one category's table from the core; the leading columns (light, PR, title, author)
/// stay in place while the rule columns scroll.</summary>
public sealed class OverviewTab(OverviewTable table)
{
    public OverviewTable Table { get; } = table;

    /// <summary>"code" of "code · 2 rules · 1 finding in 1 pull request".</summary>
    public string Category { get; } = table.Title.Split(" · ")[0];

    public string Title => Table.Title;

    public IReadOnlyList<string> Columns => Table.Columns;

    public IReadOnlyList<string[]> Rows => Table.Rows;

    public string? Note => Table.Note;

    /// <summary>Columns before the first rule column.</summary>
    public int Frozen { get; } = table.RuleIds is { } ids && ids.Any(i => i is not null) ? ids.TakeWhile(i => i is null).Count() : 0;
}

/// <summary>A finding in the list of the findings page: severity, rule, place and what was decided.</summary>
public sealed class FindingRow(int index, QueueItem item) : ObservableObject
{
    private string _decision = item.State?.Text ?? "open";
    private QueueItem _item = item;

    public int Index { get; } = index;

    /// <summary>The finding with those of its group; a place that is decided alone leaves it (change add-finding-groups).</summary>
    public QueueItem Item
    {
        get => _item;
        set
        {
            Set(ref _item, value);
            OnPropertyChanged(nameof(Location));
        }
    }

    /// <summary>"🔴 critical", "🟠 major", "🟡 minor".</summary>
    public string Severity => Reviewer.Mark(Item.Finding.Severity) + " " + GymClassify.Name(Item.Finding.Severity);

    public string Level => Item.Finding.Level;

    public string Rule => Item.Finding.RuleId;

    public string RuleTitle => Item.Finding.RuleTitle;

    public string PullRequest => "#" + Item.Review.PullRequest.ToString(CultureInfo.InvariantCulture);

    /// <summary>"OrderWorker.cs:11" (file name only; the tooltip has the path), "OrderWorker.cs:11 · 5 places" for a group.</summary>
    public string Location => (Item.Finding.File is not { } file ? "(no file)"
        : Path.GetFileName(file) + (Item.Finding.Line is { } line ? ":" + line.ToString(CultureInfo.InvariantCulture) : ""))
        + (Item.Others.Count == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $" · {Item.Others.Count + 1} places"));

    public string FilePath => Item.Finding.File ?? "";

    /// <summary>"open", "posted", "wrong", "skipped"; with the name when someone else decided ("wrong · Demo Reviewer"),
    /// or "⚠ different decisions" (change add-shared-triage).</summary>
    public string Decision
    {
        get => _decision;
        set => Set(ref _decision, value);
    }

    /// <summary>Who decided what and when, on one line for the tooltip; null while open.</summary>
    public string? DecisionDetail => Item.State?.PlainNote;
}

/// <summary>Another place of a group (change add-finding-groups, D9): where, which rule and what it says there.</summary>
public sealed record GroupPlace(QueueItem Item)
{
    /// <summary>"src/Demo/OrderWorker.cs:11".</summary>
    public string Place => Reviewer.Place(Item.Finding);

    /// <summary>"DEMO-005 Layer direction".</summary>
    public string Rule => Item.Finding.RuleId + " " + Item.Finding.RuleTitle;

    public string Message => Item.Finding.Message;
}

/// <summary>"Going through findings" (requirements "Going through findings" and "Missed problem"): a list of all
/// findings left and the chosen one right, with Previous / Next, as the design board "PRDetail" (owner test 19.12.2026).</summary>
public sealed class FindingQueueViewModel : BusyViewModel
{
    /// <summary>The name of the comment field: it names all three decisions, so nobody looks for another field (D2).</summary>
    public const string CommentName = "Comment on your decision – Post, Wrong or Skip";

    /// <summary>Said below the field when F is pressed while it is empty.</summary>
    public const string WrongNeedsComment = "Say why the finding is wrong: the gym and the AI assistant use it to improve the rule.";

    /// <summary>The hint while a posted comment is withdrawn: then the text goes into the pull request (D2).</summary>
    public const string WithdrawnHint = "This text goes into the pull request as the answer \"Withdrawn: …\" to the posted comment.";

    private readonly ManagerContext _context;
    private readonly ReviewSession _session;
    private readonly IReviewNavigator _review;
    private readonly ITrainNavigator _train;
    private readonly IReadOnlyList<int> _pullRequests;
    private readonly List<QueueItem> _items = [];
    private readonly HashSet<int> _decided = [];
    private ReviewResult? _clean;
    private string? _stamps;
    private int _index;
    private FindingExcerpt? _excerpt;
    private readonly Dictionary<int, string> _drafts = [];
    private string? _message;
    private string? _wrongRule;
    private string? _wikiProblem;
    private string? _commentProblem;
    private string? _publishText;
    private string? _sharingNote;
    private bool _changing;
    private bool _rulesOpen;
    private MissedProblemViewModel? _missed;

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
        ChangeCommand = new RelayCommand(StartChange, () => Current is not null && _decided.Contains(_index) && !_changing);
        NextCommand = new RelayCommand(() => Move(_index + 1), () => _index < _items.Count - 1);
        MeasureAgainCommand = new RelayCommand(() => _train.Measure([_wrongRule!]), () => _wrongRule is not null);
        OpenInAzureCommand = new RelayCommand(() => _context.Shell.OpenUrl(_session.Workflow.Url(Current!.Review.PullRequest, Current.Finding.File)), () => Current is not null);
        OpenWikiCommand = new RelayCommand(OpenWiki, () => Current is not null);
        RunAgainCommand = new RelayCommand(() => _review.OpenRunReview([Shown!.PullRequest], start: false), () => Shown is not null);
        ShowRulesCommand = new RelayCommand(() => IsRulesOpen = !IsRulesOpen, () => RuleGroups.Count > 0);
        CloseRulesCommand = new RelayCommand(() => IsRulesOpen = false);
        AloneCommand = new RelayCommand(p => DecideAlone(((GroupPlace)p!).Item), p => p is GroupPlace);
        OpenMissedCommand = new RelayCommand(OpenMissed, () => Shown is not null);
        CloseMissedCommand = new RelayCommand(() => Missed = null);
        foreach (var command in new[] { PostCommand, WrongCommand, SkipCommand })
        {
            command.Failed += (_, ex) => Message = ex.Message;
        }

        // Every finding of the pull requests, those the team decided already marked (change add-shared-triage): the queue
        // starts at the first open one and moves over the decided ones.
        ReadAgain();
    }

    /// <summary>Reads the findings when the page opens, and when Back shows it again only if a pull request was reviewed again
    /// meanwhile (change add-back-navigation, D4). The chosen finding and typed comments stay when the finding is still there.</summary>
    public void ReadAgain() => Loading = LoadLatest("Reading findings …", () =>
    {
        var reviews = _pullRequests.Distinct().ToDictionary(p => p, _session.Workflow.SavedReview);
        var stamps = string.Join('\n', reviews.Select(r => Stamp(r.Value)));
        return stamps == _stamps ? null : new ReadFindings(stamps, _session.Workflow.Findings(_pullRequests), _pullRequests.Count == 1 ? reviews[_pullRequests[0]] : null);
    }, read =>
    {
        if (read is null)
        {
            return;
        }

        _stamps = read.Stamps;
        var chosen = Current;
        var drafts = _drafts.Select(d => (Item: _items[d.Key], Text: d.Value)).ToList();
        _items.Clear();
        Items.Clear();
        _decided.Clear();
        _drafts.Clear();
        _index = 0;
        _clean = read.Findings.Count == 0 ? read.Review : null;
        foreach (var item in read.Findings)
        {
            Add(item);
        }

        foreach (var (item, text) in drafts)
        {
            if (IndexOf(item) is >= 0 and var index)
            {
                _drafts[index] = text;
            }
        }

        Move(chosen is not null && IndexOf(chosen) is >= 0 and var same ? same : Math.Max(0, _items.FindIndex(i => i.State is null)));
        Linking = LinkAsync();
        Sharing = ShowSharingAsync();
    });

    private sealed record ReadFindings(string Stamps, IReadOnlyList<QueueItem> Findings, ReviewResult? Review);

    /// <summary>Another text when the pull request was reviewed or grouped again.</summary>
    private static string Stamp(ReviewResult? review) => review is null ? "-"
        : string.Create(CultureInfo.InvariantCulture, $"{review.SourceCommit} {review.RulesCommit} {review.CostUsd} {review.Seconds} {review.Runs?.Count} {review.Groups?.Count} ")
            + string.Join(' ', review.Findings.Select(f => TriageMatch.KeyOf(review, f)));

    /// <summary>The same finding after another review: rule and place, else the only finding of the rule in that file; -1 when it is gone.</summary>
    private int IndexOf(QueueItem item)
    {
        bool SameFile(QueueItem i) => i.Review.PullRequest == item.Review.PullRequest && i.Finding.RuleId == item.Finding.RuleId && i.Finding.File == item.Finding.File;
        var exact = _items.FindIndex(i => SameFile(i) && i.Finding.Line == item.Finding.Line);
        return exact >= 0 || _items.Count(SameFile) != 1 ? exact : _items.FindIndex(SameFile);
    }

    /// <summary>Whether a model can be called; what starts a review is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    public QueueItem? Current => _index < _items.Count ? _items[_index] : null;

    /// <summary>The review the bar of the pull request belongs to: that of the chosen finding, or the one opened when it found
    /// nothing (change tidy-pull-request-list) – there a missed problem is most likely.</summary>
    private ReviewResult? Shown => Current?.Review ?? _clean;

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

    /// <summary>The other places of the group, each with its rule and message; empty for a finding of its own (change add-finding-groups).</summary>
    public IReadOnlyList<GroupPlace> Places => [.. (Current?.Others ?? []).Select(o => new GroupPlace(o))];

    /// <summary>"One cause, 5 places – decided and posted as one"; null for a finding of its own.</summary>
    public string? GroupTitle => Current is { Others.Count: > 0 and var others } ? string.Create(CultureInfo.InvariantCulture, $"One cause, {others + 1} places – decided and posted as one") : null;

    /// <summary>What the places have in common.</summary>
    public string? Cause => Current?.Cause;

    /// <summary>"Also violates DEMO-005 Layer direction. Wrong counts for DEMO-001 only."; null when one rule found all.</summary>
    public string? OtherRules => Current is not { } item || item.Others.Select(o => o.Finding).Where(f => f.RuleId != item.Finding.RuleId).DistinctBy(f => f.RuleId, StringComparer.Ordinal).ToList() is not { Count: > 0 } rules ? null
        : "Also violates " + string.Join(", ", rules.Select(f => f.RuleId + " " + f.RuleTitle)) + ". Wrong counts for " + item.Finding.RuleId + " only.";

    /// <summary>"Decide alone" at a place: it becomes a finding of its own on this page; the decision keeps it apart (D9).</summary>
    public RelayCommand AloneCommand { get; }

    private void Add(QueueItem item)
    {
        if (item.State is not null)
        {
            _decided.Add(_items.Count);
        }

        Items.Add(new FindingRow(_items.Count, item));
        _items.Add(item);
    }

    private void DecideAlone(QueueItem place)
    {
        var item = Current!;
        Replace(_index, item with { Others = [.. item.Others.Where(o => o.Finding.Number != place.Finding.Number)] });
        // At the end of the list: the numbers of the other rows stay.
        Add(place with { Others = [], Cause = null });
        Move(_items.Count - 1);
        if (place.State is null)
        {
            _context.Waiting.Split(_session.Project.Name);
        }
        else
        {
            StartChange();
        }
    }

    private void Replace(int index, QueueItem item)
    {
        _items[index] = item;
        Items[index].Item = item;
    }

    /// <summary>"Next ›": the next finding, decided or not.</summary>
    public RelayCommand NextCommand { get; }

    /// <summary>Message, fix and, when the model quoted no real line, a warning as Markdown, rendered by the window. The quoted
    /// line itself is the marked line of the code below.</summary>
    public string FindingMarkdown => Current is not { Finding: var f } ? ""
        : f.Message + (string.IsNullOrWhiteSpace(f.Fix) ? "" : "\n\n**Fix:** " + f.Fix)
            + (f.CodeWarning is { } warning ? "\n\n*" + warning + "*" : "");

    /// <summary>The code of the excerpt, without numbers; <see cref="CodeFirstLine"/> and <see cref="CodeMarkedLine"/>
    /// place it in the file.</summary>
    public string CodeText => _excerpt is null || _excerpt.NotInPullRequest ? "" : string.Join("\n", _excerpt.Lines.Select(l => l.Text));

    public int CodeFirstLine => _excerpt is { Lines.Count: > 0 } excerpt ? excerpt.Lines[0].Number : 1;

    public int CodeMarkedLine => _excerpt?.Lines.FirstOrDefault(l => l.Marked)?.Number ?? 0;

    public string CodeFile => Current?.Finding.File ?? "";

    public bool HasCode => CodeText.Length > 0;

    /// <summary>"(the file is not in the pull request)" when there is no code to show.</summary>
    public string? CodeNote => _excerpt is { NotInPullRequest: true } ? "The file is not in the pull request." : null;

    /// <summary>The current finding is decided and not being changed (change add-shared-triage).</summary>
    public bool IsDecided => _decided.Contains(_index) && !_changing;

    /// <summary>The current decided finding gets a new decision: P, F and S work again (key C).</summary>
    public bool IsChanging => _changing;

    public bool IsDone => _items.Count > 0 && _decided.Count == _items.Count;

    /// <summary>"1 of 4".</summary>
    public string Position => _items.Count == 0 ? _clean is null ? "no findings wait for a decision" : "the review found nothing"
        : string.Create(CultureInfo.InvariantCulture, $"{Math.Min(_index + 1, _items.Count)} of {_items.Count}");

    /// <summary>"#42 Add order worker · Demo Author · feature → main".</summary>
    public string PullRequest => Shown is not { } review ? ""
        : string.Create(CultureInfo.InvariantCulture, $"#{review.PullRequest} {review.Title} · {review.Author ?? "unknown author"} · {review.SourceRef.Replace("refs/heads/", "", StringComparison.Ordinal)}");

    /// <summary>"critical · L3 · DEMO-003 Dispose disposable fields · observe".</summary>
    public string Rule => Current is not { Finding: var f } ? ""
        : $"{GymClassify.Name(f.Severity)} · {f.Level} · {f.RuleId} {f.RuleTitle} · {ProjectService.StatusName(f.Status)}";

    /// <summary>"src/Demo/OrderWorker.cs:11".</summary>
    public string Location => Current is not { Finding: var f } ? "" : f.File is null ? "(no file)"
        : f.Line is { } line ? string.Create(CultureInfo.InvariantCulture, $"{f.File}:{line}") : f.File;

    /// <summary>"Open PR #42 in Azure DevOps ↗  (O)", next to the finding (owner test 19.12.2026: the small link above the
    /// title was not seen).</summary>
    public string OpenInAzureLabel => Current is not { } item ? "" : string.Create(CultureInfo.InvariantCulture, $"Open PR #{item.Review.PullRequest} in Azure DevOps ↗  (O)");

    /// <summary>"Rules in this review: 1 with findings · 1 nothing found" for the pull request of the current finding, in the
    /// bar of the pull request (change change-finding-decision-area, D3); null for a review saved before the rules were
    /// recorded.</summary>
    public string? RulesInReview => Shown is { } review ? ReviewWorkflow.RulesInReview(review) : null;

    /// <summary>The rules of the review in groups, for the side panel "Show".</summary>
    public IReadOnlyList<RuleGroup> RuleGroups => Shown is { } review ? ReviewWorkflow.RuleGroups(review) : [];

    /// <summary>The side panel with the rules of the review is open.</summary>
    public bool IsRulesOpen
    {
        get => _rulesOpen;
        private set => Set(ref _rulesOpen, value);
    }

    /// <summary>"Show": opens or closes the rules of the review.</summary>
    public RelayCommand ShowRulesCommand { get; }

    public RelayCommand CloseRulesCommand { get; }

    /// <summary>The side panel "Report a missed problem …" of the pull request; null while it is closed.</summary>
    public MissedProblemViewModel? Missed
    {
        get => _missed;
        private set
        {
            if (_missed is not null)
            {
                _missed.Added -= OnMissedAdded;
            }

            Set(ref _missed, value);
            if (value is not null)
            {
                value.Added += OnMissedAdded;
            }

            OnPropertyChanged(nameof(IsMissedOpen));
        }
    }

    public bool IsMissedOpen => _missed is not null;

    /// <summary>"Report a missed problem …" in the bar of the pull request.</summary>
    public RelayCommand OpenMissedCommand { get; }

    public RelayCommand CloseMissedCommand { get; }

    /// <summary>"Rule DEMO-001 in the wiki ↗  (W)" (owner test 19.12.2026: the link stood only in the last line of the comment,
    /// and nowhere when yaar.json had no address). Without an address the button opens the rule in the manager.</summary>
    public string WikiLabel => Current is not { Finding: var f } ? "" : f.RuleUrl is null ? $"Rule {f.RuleId}  (W)" : $"Rule {f.RuleId} in the wiki ↗  (W)";

    /// <summary>Why the button does not open the wiki; null while looking and when it does.</summary>
    public string? WikiNote => Current is { Finding.RuleUrl: null } && _wikiProblem is not null ? "No wiki page for this rule: " + _wikiProblem : null;

    /// <summary>The search for the wiki pages; tests await it.</summary>
    public Task Linking { get; private set; } = Task.CompletedTask;

    public string FindingMessage => Current?.Finding.Message ?? "";

    public string Fix => Current?.Finding.Fix ?? "";

    /// <summary>"Marked wrong by Demo Reviewer on 2026-12-21 14:02: …" for a decided finding (change add-shared-triage), as
    /// Markdown: the comment keeps its lines and is shown formatted (D6, D7); null for open findings.</summary>
    public string? DecisionNote => Current?.State?.Note;

    /// <summary>"2 decisions not shared yet: …" when the rule repository could not take them; null when all are shared.</summary>
    public string? SharingNote
    {
        get => _sharingNote;
        private set => Set(ref _sharingNote, value);
    }

    /// <summary>The check after the last decision whether it reached the team; tests await it.</summary>
    public Task Sharing { get; private set; } = Task.CompletedTask;

    /// <summary>A note for findings of observe rules: they post only when the user decides so.</summary>
    public string? ObserveNote => Current is { Finding.Status: RuleStatus.Observe }
        ? "The rule is in observe: it posts only when you decide so." : null;

    /// <summary>The code around the line; the marked line starts with "&gt;&gt;".</summary>
    public string Code => _excerpt is null ? "" : _excerpt.NotInPullRequest ? "(the file is not in the pull request)"
        : string.Join(Environment.NewLine, _excerpt.Lines.Select(l => string.Create(CultureInfo.InvariantCulture, $"{(l.Marked ? ">>" : "  ")} {l.Number,4} | {l.Text}")));

    /// <summary>The text of the comment field for the current finding, for Post, Wrong and Skip (D2). Choosing another
    /// finding keeps it for its finding until the page is left.</summary>
    public string DecisionComment
    {
        get => _drafts.GetValueOrDefault(_index, "");
        set
        {
            var text = value ?? "";
            if (text == DecisionComment)
            {
                return;
            }

            _drafts[_index] = text;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasCommentPreview));
            if (text.Trim().Length > 0)
            {
                CommentProblem = null;
            }
        }
    }

    /// <summary>"Comment on your decision – Post, Wrong or Skip", with "(needed to change the decision of …)" while the
    /// decision of someone else is changed.</summary>
    public string CommentLabel => _changing && Current?.State is { ByOther: true, Latest.By: { Length: > 0 } by }
        ? CommentName + " (needed to change the decision of " + by + ")"
        : CommentName;

    /// <summary>A posted comment is withdrawn by the new decision: the text goes into the pull request.</summary>
    public bool IsWithdrawing => _changing && Current?.State?.Latest.Decision == TriageDecision.Post;

    /// <summary>Where the text goes, below the field; in the colour of a warning while <see cref="IsWithdrawing"/>.</summary>
    public string CommentHint => IsWithdrawing
        ? WithdrawnHint + " For Wrong it also goes into the test case for the gym."
        : "Kept with your decision, not posted in the pull request. Needed for Wrong: there it goes into the test case for the gym; "
            + "everyone with access to the rule repository can read it. Improve in OpenCode follows links; the gym does not.";

    /// <summary>Why the decision was not stored, below the field; null when nothing is missing.</summary>
    public string? CommentProblem
    {
        get => _commentProblem;
        private set => Set(ref _commentProblem, value);
    }

    /// <summary>A formatted preview stands below the field while the text has formatting (D7).</summary>
    public bool HasCommentPreview => CommentMarkdown.HasFormatting(DecisionComment);

    /// <summary>Asks the view to put the focus into the comment field.</summary>
    public event EventHandler? FocusCommentRequested;

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    /// <summary>"Test case published to main (pull request 418)." or why it stays local.</summary>
    public string? PublishText
    {
        get => _publishText;
        private set => Set(ref _publishText, value);
    }

    /// <summary>The publishing of the last test case; tests await it.</summary>
    public Task Publishing { get; private set; } = Task.CompletedTask;

    /// <summary>"Measure DEMO-003 again now" after a wrong finding.</summary>
    public string? MeasureAgainLabel => _wrongRule is null || !_context.Access.IsAvailable ? null : $"Measure {_wrongRule} again now";

    public AsyncCommand PostCommand { get; }

    /// <summary>Change the decision of the current finding (key C).</summary>
    public RelayCommand ChangeCommand { get; }

    /// <summary>"Wrong (false positive)" (F): needs the text of the comment field; with an empty field nothing is stored and
    /// the focus goes there.</summary>
    public AsyncCommand WrongCommand { get; }

    public AsyncCommand SkipCommand { get; }

    public RelayCommand BackCommand { get; }

    public RelayCommand MeasureAgainCommand { get; }

    public RelayCommand OpenInAzureCommand { get; }

    public RelayCommand OpenWikiCommand { get; }

    public RelayCommand RunAgainCommand { get; }

    private void StartChange()
    {
        _changing = true;
        Message = Current?.State is { ByOther: true } other
            ? other.PlainNote + " Choose the new decision and give a reason."
            : "Choose the new decision.";
        Refresh();
        FocusCommentRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task DecideAsync(TriageDecision decision)
    {
        var item = Current!;
        var index = _index;
        var reason = DecisionComment.Trim() is { Length: > 0 } written ? written : null;
        if (decision == TriageDecision.Wrong && reason is null)
        {
            CommentProblem = WrongNeedsComment;
            FocusCommentRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        var changing = _changing;
        var before = item.State?.Latest.Decision;
        if (changing && item.State is { ByOther: true } other)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                CommentProblem = "Give a reason to change the decision of " + (other.Latest.By ?? "someone else") + ".";
                FocusCommentRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (!_context.Shell.Confirm(other.PlainNote + " Change to " + Word(decision) + "?"))
            {
                return;
            }
        }

        var text = await _context.Jobs.Run($"{decision} finding {item.Finding.Number} of #{item.Review.PullRequest}",
            (_, _) => _session.Workflow.Decide(item, decision, reason));
        _context.Log.Info("triage", $"#{item.Review.PullRequest} {item.Finding.RuleId} {Location}: {decision}{(reason is null ? "" : " (" + CommentMarkdown.Plain(reason) + ")")}{(changing ? " (changed)" : "")}");
        if (!changing)
        {
            _decided.Add(_index);
            _context.Waiting.Decided(_session.Project.Name);
        }

        _changing = false;
        QueueItem Decided(QueueItem of) => of with
        {
            State = new TriageState(new TriageEntry(of.Review.SourceCommit, of.Finding.RuleId, of.Finding.File, of.Finding.Line, decision, reason,
                DateTimeOffset.UtcNow), false, false),
        };
        // Wrong counts for the leading rule only: what other rules found there stays as it was, as an entry of its own.
        var stays = decision == TriageDecision.Wrong ? item.Others.Where(o => o.Finding.RuleId != item.Finding.RuleId).ToList() : [];
        Replace(_index, Decided(item) with { Others = [.. item.Others.Except(stays).Select(Decided)] });
        if (stays.Count > 0)
        {
            Add(stays[0] with { Others = stays[1..], Cause = item.Cause });
            if (stays[0].State is null)
            {
                _context.Waiting.Split(_session.Project.Name);
            }
        }

        if (before == TriageDecision.Wrong && decision != TriageDecision.Wrong)
        {
            PublishFeedback();
        }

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
        if (decision == TriageDecision.Wrong)
        {
            PublishFeedback();
        }

        Sharing = ShowSharingAsync();

        _drafts.Remove(index);
        CommentProblem = null;
        Message = text + (IsDone ? " All findings decided." : "");
        OnPropertyChanged(nameof(DecisionComment));
        OnPropertyChanged(nameof(HasCommentPreview));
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

    private static string Word(TriageDecision decision) => decision switch
    {
        TriageDecision.Post => "posted",
        TriageDecision.Wrong => "wrong",
        _ => "skipped",
    };

    /// <summary>Waits in the background for the decisions to reach the rule repository and says what is left on this
    /// computer.</summary>
    private async Task ShowSharingAsync()
    {
        var workflow = _session.Workflow;
        var (problem, count) = await Task.Run(() =>
        {
            try
            {
                workflow.Sharing.Wait();
            }
            catch (AggregateException)
            {
                // The problem is in SharingProblem.
            }

            var text = workflow.SharingProblem;
            return (text, text is null ? 0 : workflow.NotShared());
        }).ConfigureAwait(true);
        SharingNote = problem is null || count == 0 ? null
            : count == 1 ? "1 decision not shared yet: " + problem + " It goes with the next reading of the findings."
            : string.Create(CultureInfo.InvariantCulture, $"{count} decisions not shared yet: {problem} They go with the next reading of the findings.");
    }

    /// <summary>In the background: the next finding does not wait for the pull request.</summary>
    private void PublishFeedback()
    {
        PublishText = null;
        Publishing = _session.PublishFeedbackAsync(text => PublishText = text);
    }

    private void OpenMissed()
    {
        IsRulesOpen = false;
        Missed = new MissedProblemViewModel(_context, _session, Shown!);
    }

    private void OnMissedAdded(object? sender, EventArgs e)
    {
        _wrongRule = (sender as MissedProblemViewModel)?.AddedRule;
        PublishFeedback();
        OnPropertyChanged(nameof(MeasureAgainLabel));
        MeasureAgainCommand.Refresh();
    }

    private void OpenWiki()
    {
        if (Current!.Finding.RuleUrl is { } url)
        {
            _context.Shell.OpenUrl(url);
        }
        else
        {
            _train.OpenRule(Current.Finding.RuleId);
        }
    }

    /// <summary>Links the rules' wiki pages; asks Azure DevOps, so the findings are shown before.</summary>
    private async Task LinkAsync()
    {
        if (_items.Count == 0)
        {
            return;
        }

        try
        {
            var items = _items.ToList();
            var (linked, address) = await InBackground("Looking for the wiki pages of the rules …", () => (_session.Workflow.Linked(items), _session.Workflow.Wiki())).ConfigureAwait(true);
            // A finding decided, or taken out of its group, meanwhile keeps what it is now; only the link is new.
            var urls = linked.SelectMany(i => i.All).ToLookup(i => (i.Review.PullRequest, i.Finding.Number), i => i.Finding.RuleUrl);
            QueueItem Link(QueueItem of) => of with { Finding = of.Finding with { RuleUrl = urls[(of.Review.PullRequest, of.Finding.Number)].FirstOrDefault() ?? of.Finding.RuleUrl } };
            for (var i = 0; i < _items.Count; i++)
            {
                Replace(i, Link(_items[i]) with { Others = [.. _items[i].Others.Select(Link)] });
            }

            _wikiProblem = address.Problem ?? "the rule is not in the rule folder.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or HttpRequestException or ArgumentException)
        {
            _wikiProblem = ex.Message;
        }

        if (_items.Exists(i => i.Finding.RuleUrl is null))
        {
            _context.Log.Warning("review", "no wiki page address: " + _wikiProblem);
        }

        foreach (var name in new[] { nameof(Current), nameof(FindingMarkdown), nameof(WikiLabel), nameof(WikiNote) })
        {
            OnPropertyChanged(name);
        }
    }

    private void Move(int index)
    {
        var pullRequest = Current?.Review.PullRequest;
        _index = Math.Clamp(index, 0, Math.Max(0, _items.Count - 1));
        _changing = false;
        _excerpt = null;
        CommentProblem = null;
        if (Current?.Review.PullRequest != pullRequest)
        {
            // The bar follows the pull request of the chosen finding.
            IsRulesOpen = false;
            Missed = null;
        }

        Refresh();
        if (Current is { } item)
        {
            _ = LoadExcerptAsync(item);
        }
    }

    private async Task LoadExcerptAsync(QueueItem item)
    {
        var index = _index;
        try
        {
            var excerpt = await InBackground("Reading the code …", () => _session.Workflow.Excerpt(item)).ConfigureAwait(true);
            if (index == _index)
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
            nameof(Location), nameof(RulesInReview), nameof(RuleGroups), nameof(OpenInAzureLabel), nameof(WikiLabel), nameof(WikiNote), nameof(FindingMessage), nameof(Fix), nameof(ObserveNote), nameof(Code),
            nameof(Selected), nameof(FindingMarkdown), nameof(CodeText), nameof(CodeFirstLine), nameof(CodeMarkedLine), nameof(CodeFile),
            nameof(HasCode), nameof(CodeNote), nameof(DecisionNote), nameof(IsChanging), nameof(CommentLabel), nameof(CommentHint), nameof(IsWithdrawing),
            nameof(DecisionComment), nameof(HasCommentPreview), nameof(Places), nameof(GroupTitle), nameof(Cause), nameof(OtherRules) })
        {
            OnPropertyChanged(name);
        }

        foreach (var command in new[] { PostCommand, WrongCommand, SkipCommand })
        {
            command.Refresh();
        }

        ShowRulesCommand.Refresh();
        AloneCommand.Refresh();
        OpenMissedCommand.Refresh();
        ChangeCommand.Refresh();
        BackCommand.Refresh();
        NextCommand.Refresh();
        OpenInAzureCommand.Refresh();
        OpenWikiCommand.Refresh();
        RunAgainCommand.Refresh();
    }
}

/// <summary>Typed values for the tuples that background loads of the review pages return, so no casts are needed.</summary>
internal static class Loaded
{
    /// <summary>No text: no problem, or no page.</summary>
    public static string? None => null;

    /// <summary>A problem text, typed as optional like <see cref="None"/>.</summary>
    public static string? Problem(string text) => text;
}
