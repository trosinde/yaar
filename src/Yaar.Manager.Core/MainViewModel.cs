using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>The window: areas, navigation, project picker, search, jobs, footer and the page shown (design D2, D7;
/// decision 79). Each area remembers its last page, also across starts (<c>manager.json</c>).</summary>
public sealed class MainViewModel : ObservableObject, ITrainNavigator, IReviewNavigator
{
    private readonly ManagerContext _context;
    private readonly Dictionary<Area, IReadOnlyList<NavGroupViewModel>> _groups;
    private Area _area;
    private string _pageKey = NavigationMap.ToDo;
    private object? _page;
    private PageStep? _shown;
    private readonly PageHistory _history = new();
    private SettingsViewModel? _settings;
    private SetupAssistantViewModel? _setup;
    private GymPageViewModel? _gym;
    private RulesPageViewModel? _rules;
    private ReviewSession? _session;
    private readonly Dictionary<string, BusyViewModel> _loading = new(StringComparer.Ordinal);
    private RunReviewViewModel? _run;
    private string _settingsPage = NavigationMap.Settings;
    private bool _searchOpen;
    private bool _jobsOpen;
    private ManagerStatus _status = new(ManagerState.Running, "");

    public MainViewModel(ManagerContext context, UpdateViewModel updates)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        BusyViewModel.PerfLog = context.Log;
        Updates = updates;
        Picker = new ProjectPickerViewModel(context);
        Automation = new AutomationController(context, () => [.. Picker.Projects], ShowFindings);
        Automation.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AutomationController.Paused))
            {
                RefreshStatus();
            }
        };
        Search = new SearchViewModel(Picker, OpenHit);
        References = new References(context, () => Picker.Current, CurrentSession, this, this);
        _groups = Enum.GetValues<Area>().ToDictionary(a => a, a => (IReadOnlyList<NavGroupViewModel>)BuildGroups(a));
        Areas = BuildAreas();
        MainAreas = [.. Areas.Where(a => a.Area != Area.Settings)];
        SettingsArea = Areas.Single(a => a.Area == Area.Settings);
        context.Waiting.Changed += (_, _) => ShowNumbers();
        context.Waiting.Reset(Picker.Current?.Name);
        Automation.AfterRun = CountAsync;
        ShowAreaCommand = new RelayCommand(a => ShowArea(a is Area area ? area : Enum.Parse<Area>((string)a!)));
        NavigateCommand = new RelayCommand(k => Navigate((string)k!));
        BackCommand = new RelayCommand(Back, () => HasBack);
        OpenSearchCommand = new RelayCommand(() => SearchOpen = true);
        CloseSearchCommand = new RelayCommand(() => SearchOpen = false);
        ToggleJobsCommand = new RelayCommand(() => JobsOpen = !JobsOpen);
        ClearDoneJobsCommand = new RelayCommand(() => _context.Jobs.ClearDone());
        ShowRunCommand = new RelayCommand(() =>
        {
            if (_run is not null)
            {
                ShowRun(_run);
            }
        });
        context.Jobs.Opened += (_, _) => JobsOpen = false;
        Picker.CurrentChanged += (_, _) =>
        {
            RefreshStatus();
            context.Waiting.Reset(Picker.Current?.Name);
            _rules = null;
            _loading.Clear();
            References.Reset();
            _session?.Dispose();
            _session = null;
            SetRun(null);
            _gym?.Refresh();
            if (_pageKey is NavigationMap.Rules or NavigationMap.Gym or NavigationMap.NewRules or NavigationMap.ToDo or NavigationMap.PullRequests or NavigationMap.LastRun
                or NavigationMap.QualityReport or NavigationMap.Effectiveness or NavigationMap.Coverage or NavigationMap.Costs
                or NavigationMap.Performance)
            {
                Navigate(_pageKey);
            }

            ForgetPages(); // they belong to the other project, and its session is closed
            CountUnlessToDo();
        };
        context.Jobs.Changed += (_, _) =>
        {
            OnPropertyChanged(nameof(RunningJobs));
            OnPropertyChanged(nameof(JobsText));
            OnPropertyChanged(nameof(HasJobs));
            OnJobsProgress();
            References.Refresh(); // a review or a rule may be new
            ShowNumbers();
        };
        context.Jobs.ProgressChanged += (_, _) => OnJobsProgress();

        context.Access.SetUpRequested += (_, _) => OpenSettings(SettingsViewModel.ModelSourceSection);
        context.Access.Changed += (_, _) => FollowAccess();
        ShowTrainingEntries();
        if (NeedsSetup)
        {
            ShowSetup();
        }
        else
        {
            Navigate(StartPage());
        }

        CountUnlessToDo();

        RefreshStatus();
        context.Access.AskSignIn();
    }

    /// <summary>Whether a model can be called (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    /// <summary>Model access came or went: navigation, tray and the page shown follow without a restart.</summary>
    private void FollowAccess()
    {
        ShowTrainingEntries();
        RefreshStatus();
        switch (_page)
        {
            case ToDoPageViewModel toDo:
                toDo.Reload();
                break;
            case RulesPageViewModel rules:
                rules.Reload();
                break;
            case NewRulesPageViewModel when !Access.IsAvailable:
                Navigate(NavigationMap.Rules);
                break;
        }

        BackChanged(); // "New rules" is there or not
    }

    private void ShowTrainingEntries()
    {
        foreach (var item in _groups[Area.Train].SelectMany(g => g.Items).Where(i => i.Entry.Key == NavigationMap.NewRules))
        {
            item.IsVisible = Access.IsAvailable;
        }

        foreach (var item in _groups[Area.Settings].SelectMany(g => g.Items).Where(i => i.Label == SettingsViewModel.TransferSection))
        {
            item.IsVisible = SettingsTransferService.IsAvailable;
        }
    }

    public ProjectPickerViewModel Picker { get; }

    public SearchViewModel Search { get; }

    /// <summary>Where rule ids and pull request numbers lead, on every page (change add-reference-links).</summary>
    public References References { get; }

    public UpdateViewModel Updates { get; }

    public JobRegistry Jobs => _context.Jobs;

    /// <summary>Scheduled run, polling, statistics, pause (change add-manager-automation).</summary>
    public AutomationController Automation { get; }

    public int RunningJobs => _context.Jobs.Running;

    /// <summary>"2 running · 1 failed" in the sidebar (requirement "Jobs list"); empty without running or failed jobs.</summary>
    public string JobsText => JobsSummary(_context.Jobs.Running, _context.Jobs.Failed);

    /// <summary>Text next to the ring: "2 running · 45 %", or "1 running" without a known amount (change
    /// add-manager-progress-ring).</summary>
    public string RingText => RingSummary(_context.Jobs.Running, _context.Jobs.Fraction);

    /// <summary>"1 failed" next to the ring until "Clear done", else empty.</summary>
    public string FailedText => _context.Jobs.Failed > 0 ? string.Create(CultureInfo.InvariantCulture, $"{_context.Jobs.Failed} failed") : "";

    /// <summary>Part done of all running jobs (0 to 1), when all know it.</summary>
    public double RingValue => _context.Jobs.Fraction ?? 0;

    /// <summary>The ring spins: jobs run and not all of them know their amount.</summary>
    public bool RingSpins => _context.Jobs.Running > 0 && _context.Jobs.Fraction is null;

    public static string RingSummary(int running, double? fraction) =>
        running == 0 ? ""
        : string.Create(CultureInfo.InvariantCulture, $"{running} running") + (fraction is { } f ? string.Create(CultureInfo.InvariantCulture, $" · {Math.Round(f * 100)} %") : "");

    /// <summary>True while the list has jobs (running or not cleared yet).</summary>
    public bool HasJobs => _context.Jobs.Jobs.Count > 0;

    /// <summary>The jobs list is open.</summary>
    public bool JobsOpen
    {
        get => _jobsOpen;
        set => Set(ref _jobsOpen, value);
    }

    public RelayCommand ToggleJobsCommand { get; }

    private void OnJobsProgress()
    {
        OnPropertyChanged(nameof(RingText));
        OnPropertyChanged(nameof(RingValue));
        OnPropertyChanged(nameof(RingSpins));
        OnPropertyChanged(nameof(FailedText));
    }

    public RelayCommand ClearDoneJobsCommand { get; }

    public static string JobsSummary(int running, int failed) => string.Join(" · ", new[]
    {
        running > 0 ? running.ToString(CultureInfo.InvariantCulture) + " running" : null,
        failed > 0 ? failed.ToString(CultureInfo.InvariantCulture) + " failed" : null,
    }.OfType<string>());

    public Area Area
    {
        get => _area;
        private set
        {
            if (Set(ref _area, value))
            {
                OnPropertyChanged(nameof(Groups));
                OnPropertyChanged(nameof(AreaLabel));
                OnPropertyChanged(nameof(HasSideBar));
                OnPropertyChanged(nameof(IsSettings));
            }
        }
    }

    /// <summary>All visible areas with their numbers, from top to bottom.</summary>
    public IReadOnlyList<AreaItemViewModel> Areas { get; }

    /// <summary>The areas at the top of the activity bar.</summary>
    public IReadOnlyList<AreaItemViewModel> MainAreas { get; }

    /// <summary>The gear at the bottom of the activity bar.</summary>
    public AreaItemViewModel SettingsArea { get; }

    /// <summary>The heading of the side bar: "Train".</summary>
    public string AreaLabel => NavigationMap.Areas.Single(a => a.Area == _area).Label;

    /// <summary>"To do" is a single page, so it has no side bar and uses the whole width.</summary>
    public bool HasSideBar => _area != Area.ToDo;

    public bool IsSettings => _area == Area.Settings;

    /// <summary>The newest count of what waits; tests await it.</summary>
    public Task Counting { get; private set; } = Task.CompletedTask;

    /// <summary>At the start and for another project somebody has to read once what waits; "To do" does it itself.</summary>
    private void CountUnlessToDo()
    {
        if (_pageKey != NavigationMap.ToDo)
        {
            Counting = CountAsync();
        }
    }

    private async Task CountAsync()
    {
        if (Picker.Current is not { } project)
        {
            return;
        }

        var session = Session();
        try
        {
            var (rows, rules) = await Task.Run(() => (WaitingCounts.ReadPullRequests(_context, session).Rows, WaitingCounts.ReadRules(session))).ConfigureAwait(true);
            if (rows is not null)
            {
                _context.Waiting.Take(project.Name, rows);
            }

            _context.Waiting.Take(project.Name, rules);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException or UnauthorizedAccessException)
        {
            // The numbers stay as they are; the pages say what is wrong.
            _context.Log.Warning("navigation", "what waits is not readable", ex);
        }
    }

    /// <summary>Writes the numbers to the activity bar and the side bar.</summary>
    private void ShowNumbers()
    {
        var waiting = _context.Waiting;
        foreach (var area in Areas)
        {
            area.Count = area.Area switch
            {
                Area.ToDo => (NavigationMap.IsVisible(Area.Review) ? waiting.Findings : 0) + (NavigationMap.IsVisible(Area.Train) ? waiting.WaitingRules : 0),
                Area.Review => waiting.Findings,
                Area.Train => waiting.WaitingRules,
                _ => 0,
            };
        }

        var measuring = _gym?.Measurements.ToArray().Count(m => m.State is MeasurementState.Preparing or MeasurementState.Running) ?? 0;
        foreach (var item in _groups.Values.SelectMany(g => g).SelectMany(g => g.Items))
        {
            item.Note = item.Entry.Key switch
            {
                NavigationMap.PullRequests => Number(waiting.PullRequests),
                NavigationMap.LastRun => Number(waiting.Findings),
                NavigationMap.Rules => Number(waiting.Rules),
                NavigationMap.Gym when measuring > 0 => Number(measuring) + " running",
                _ => "",
            };
        }
    }

    private static string Number(int value) => value == 0 ? "" : value.ToString(CultureInfo.InvariantCulture);

    /// <summary>The navigation of the current area.</summary>
    public IReadOnlyList<NavGroupViewModel> Groups => _groups[_area];

    public string PageKey => _pageKey;

    /// <summary>PlannedPageViewModel, SettingsViewModel or SetupAssistantViewModel.</summary>
    public object Page
    {
        get => _page!;
        private set
        {
            if (Set(ref _page, value))
            {
                OnPropertyChanged(nameof(ShowRunBar));
            }
        }
    }

    /// <summary>A review runs and another page is shown: the bar over every page leads back to it.</summary>
    public bool ShowRunBar => _run is { IsRunning: true } && !ReferenceEquals(_page, _run);

    /// <summary>"Review running · #12 · 3 of 9 rules".</summary>
    public string RunBarText => "Review running" + (_run?.Step is { Length: > 0 } step ? " · " + step : "");

    public RelayCommand ShowRunCommand { get; }

    /// <summary>Shows a run again: the page "Run review" with its lines and progress.</summary>
    public void ShowRun(RunReviewViewModel run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (!ReferenceEquals(run, _run))
        {
            SetRun(run);
        }

        ShowBelow(NavigationMap.PullRequests, run, "run", "Run review");
    }

    private void SetRun(RunReviewViewModel? run)
    {
        if (_run is not null)
        {
            _run.PropertyChanged -= OnRunChanged;
        }

        _run = run;
        if (_run is not null)
        {
            _run.PropertyChanged += OnRunChanged;
        }

        OnPropertyChanged(nameof(ShowRunBar));
        OnPropertyChanged(nameof(RunBarText));
    }

    private void OnRunChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RunReviewViewModel.IsRunning) or nameof(RunReviewViewModel.Step))
        {
            OnPropertyChanged(nameof(ShowRunBar));
            OnPropertyChanged(nameof(RunBarText));
        }
    }

    public bool SearchOpen
    {
        get => _searchOpen;
        set
        {
            if (Set(ref _searchOpen, value) && !value)
            {
                Search.Query = "";
            }
        }
    }

    public ManagerStatus Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    /// <summary>No model source set up yet, or no project.</summary>
    public bool NeedsSetup => !SetupService.CurrentModelSource(_context.ModelsFile).SettingsExist || Picker.Projects.Count == 0;

    /// <summary>Back to the page shown before (change add-back-navigation): one link above every page, Alt+← and the mouse.</summary>
    public RelayCommand BackCommand { get; }

    public bool HasBack => _history.Last(IsAvailable) is not null;

    /// <summary>"← Open pull requests": the page Back leads to; empty without one.</summary>
    public string BackLabel => _history.Last(IsAvailable) is { } step ? "← " + step.Label : "";

    /// <summary>"New rules" is not there without model access; Back passes over it.</summary>
    private bool IsAvailable(PageStep step) => step.Key != NavigationMap.NewRules || Access.IsAvailable;

    private void Back()
    {
        if (_history.Take(IsAvailable) is not { } step)
        {
            return;
        }

        SearchOpen = false;
        if (step.Page is SettingsViewModel settings)
        {
            settings.Show(NavigationMap.Find(step.Key).Label); // one page object for all sections
        }

        Show(step, back: true);
        ReadAgain(step.Page);
    }

    /// <summary>The page stays as it was left; its numbers are read again.</summary>
    private static void ReadAgain(object page)
    {
        switch (page)
        {
            case ToDoPageViewModel toDo:
                toDo.Reload();
                break;
            case PullRequestsPageViewModel pullRequests:
                pullRequests.Reload();
                break;
            case LastRunPageViewModel lastRun:
                lastRun.Reload(lastRun.ShowsAll);
                break;
            case FindingQueueViewModel findings:
                findings.ReadAgain();
                break;
            case RulesPageViewModel rules:
                rules.Reload();
                break;
            case RuleDetailViewModel rule:
                rule.Load();
                break;
            case GymPageViewModel gym:
                gym.Refresh();
                break;
        }
    }

    /// <summary>The only place that changes the page, so no page is shown past the history (ArchitectureTests). One user action is
    /// one call. The same place again – a refresh, another section of the settings – is no step.</summary>
    private void Show(PageStep step, bool back = false)
    {
        if (!back && _shown is { } before && before.Place != step.Place)
        {
            _history.Add(before);
        }

        var entry = NavigationMap.Find(step.Key);
        _shown = step;
        Area = entry.Area;
        _pageKey = entry.Key;
        Page = step.Page;
        References.Refresh();
        Select(entry.Key);
        Remember(entry);
        OnPropertyChanged(nameof(PageKey));
        BackChanged();
    }

    /// <summary>A page below an entry of the side bar: findings, a rule, a run.</summary>
    private void ShowBelow(string key, object page, string place, string label) => Show(new PageStep(page, key, place, label));

    private void ForgetPages()
    {
        _history.Clear();
        BackChanged();
    }

    private void BackChanged()
    {
        OnPropertyChanged(nameof(HasBack));
        OnPropertyChanged(nameof(BackLabel));
        BackCommand.Refresh();
    }

    public RelayCommand ShowAreaCommand { get; }

    public RelayCommand NavigateCommand { get; }

    public RelayCommand OpenSearchCommand { get; }

    public RelayCommand CloseSearchCommand { get; }

    /// <summary>Raised when the status changes (tray icon).</summary>
    public event EventHandler? StatusChanged;

    /// <summary>Switches the area and opens the page this area showed last. "To do" has no side bar, so its icon also reads
    /// the page again.</summary>
    public void ShowArea(Area area)
    {
        if (area == _area && area != Area.ToDo && Page is not SetupAssistantViewModel)
        {
            return;
        }

        Navigate(LastPage(area));
    }

    /// <summary>The page an area showed last, when it still belongs to it, else its first one.</summary>
    private string LastPage(Area area)
    {
        var settings = _context.Settings;
        // A manager.json written before Review and Train were areas knows only the last page of "Work".
        var last = area switch
        {
            Area.Review => settings.LastReviewPage ?? settings.LastWorkPage,
            Area.Train => settings.LastTrainPage ?? settings.LastWorkPage,
            Area.Reporting => settings.LastReportingPage,
            Area.Settings => _settingsPage,
            _ => null,
        };
        return last is not null && NavigationMap.Entries.Any(e => e.Key == last && e.Area == area) ? last : NavigationMap.Home(area);
    }

    /// <summary>The manager starts on the last page of To do, Review or Train.</summary>
    private string StartPage() =>
        _context.Settings.LastWorkPage is { } last
        && NavigationMap.Entries.Any(e => e.Key == last && e.Area is Area.ToDo or Area.Review or Area.Train && NavigationMap.IsVisible(e.Area))
            ? last
            : NavigationMap.ToDo;

    /// <summary>Opens a page by its key; unknown keys open "To do".</summary>
    public void Navigate(string key)
    {
        var entry = NavigationMap.Entries.FirstOrDefault(e => e.Key == key) ?? NavigationMap.Find(NavigationMap.ToDo);
        if (entry.Key == NavigationMap.NewRules && !Access.IsAvailable)
        {
            entry = NavigationMap.Find(NavigationMap.Rules); // the page is not there without model access
        }

        if (entry.Key == NavigationMap.Setup)
        {
            ShowSetup();
            return;
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        object page = entry.Key switch
        {
            _ when entry.Area == Area.Settings => SettingsPage(entry.Label),
            NavigationMap.Rules when Picker.Current is not null => RulesPage(),
            NavigationMap.Gym when Picker.Current is not null => GymPage(),
            NavigationMap.NewRules when Picker.Current is not null => Loaded(entry.Key, (p, open) => new NewRulesPageViewModel(_context, p, open: open, navigator: this)),
            NavigationMap.ToDo when Picker.Current is not null => new ToDoPageViewModel(_context, Session(), this, this),
            NavigationMap.PullRequests when Picker.Current is not null => new PullRequestsPageViewModel(_context, Session(), this),
            NavigationMap.LastRun when Picker.Current is not null => new LastRunPageViewModel(_context, Session(), this),
            NavigationMap.QualityReport when Picker.Current is not null => Loaded(entry.Key, (p, open) => new QualityReportViewModel(_context, p, this, open)),
            NavigationMap.Effectiveness when Picker.Current is not null => Loaded(entry.Key, (p, open) => new EffectivenessViewModel(_context, p, this, open)),
            NavigationMap.Coverage when Picker.Current is not null => Loaded(entry.Key, (p, open) => new CoverageViewModel(_context, p, open)),
            NavigationMap.Costs when Picker.Current is not null => Loaded(entry.Key, (p, open) => new CostsPageViewModel(_context, p, open)),
            NavigationMap.Performance when Picker.Current is not null => Loaded(entry.Key, (p, open) => new PerformancePageViewModel(_context, p, open)),
            _ when Picker.Current is null => new PlannedPageViewModel(entry, setup: () => ShowSetup()),
            _ => new PlannedPageViewModel(entry),
        };
        var created = watch.Elapsed;
        Show(new PageStep(page, entry.Key, entry.Area == Area.Settings ? NavigationMap.Settings : entry.Key, entry.Label));
        _context.Log.Info("perf", string.Create(CultureInfo.InvariantCulture,
            $"navigate {entry.Key} · {page.GetType().Name} · page created {created.TotalMilliseconds:0} ms · shown, settings saved {(watch.Elapsed - created).TotalMilliseconds:0} ms"));
    }

    /// <summary>Each area opens the page it showed last, also after a restart.</summary>
    private void Remember(NavEntry entry)
    {
        switch (entry.Area)
        {
            case Area.ToDo:
                _context.Settings = _context.Settings with { LastWorkPage = entry.Key };
                break;
            case Area.Review:
                _context.Settings = _context.Settings with { LastWorkPage = entry.Key, LastReviewPage = entry.Key };
                break;
            case Area.Train:
                _context.Settings = _context.Settings with { LastWorkPage = entry.Key, LastTrainPage = entry.Key };
                break;
            case Area.Reporting:
                _context.Settings = _context.Settings with { LastReportingPage = entry.Key };
                break;
            case Area.Settings when entry.Key != NavigationMap.Setup:
                _settingsPage = entry.Key;
                break;
        }
    }

    /// <summary>A page that reads its data as a job (decision 68). While the job runs the same page is shown again, so
    /// leaving and coming back never starts the job a second time.</summary>
    private BusyViewModel Loaded(string key, Func<Project, Action, BusyViewModel> create)
    {
        if (!_loading.TryGetValue(key, out var page) || !page.IsBusy)
        {
            page = create(Picker.Current!, () => Navigate(key));
            _loading[key] = page;
        }

        return page;
    }

    /// <summary>The window reports how long the page took until it was drawn (layout and rendering on the UI thread).</summary>
    public void ReportRendered(string page, TimeSpan duration, int visibleRows) =>
        _context.Log.Info("perf", string.Create(CultureInfo.InvariantCulture,
            $"rendered {page} · {duration.TotalMilliseconds:0} ms on the UI thread · {visibleRows} table rows"));

    /// <summary>Opens a settings section directly (tray menu, links).</summary>
    public void OpenSettings(string section)
    {
        Navigate(NavigationMap.Section(section));
    }

    private void Select(string key)
    {
        foreach (var item in _groups.Values.SelectMany(g => g).SelectMany(g => g.Items))
        {
            item.IsSelected = item.Entry.Key == key;
        }

        foreach (var area in Areas)
        {
            area.IsSelected = area.Area == _area;
        }
    }

    /// <summary>Opens the setup assistant on a step; it shares its forms with the settings sections (decision 71).</summary>
    public void ShowSetup(int step = 0)
    {
        if (_setup is null)
        {
            _setup = new SetupAssistantViewModel(_context, Settings());
            _setup.Finished += (_, _) =>
            {
                Picker.Reload();
                RefreshStatus();
                Navigate(NavigationMap.ToDo);
                ForgetPages();
            };
            _setup.DetailsRequested += (_, section) => OpenSettings(section);
        }

        _setup.Open(step);
        Show(new PageStep(_setup, NavigationMap.Setup, NavigationMap.Setup, NavigationMap.Find(NavigationMap.Setup).Label));
    }

    /// <summary>Reads the shared files again (the command line may have changed them).</summary>
    public void Reload()
    {
        Picker.Reload();
        Access.Refresh();
        RefreshStatus();
    }

    public void RefreshStatus()
    {
        var status = ManagerStatus.Compute(SetupService.CurrentModelSource(_context.ModelsFile), Picker.Projects.Count, Access.IsAvailable);
        Status = status.State == ManagerState.Running && Automation.Paused ? new ManagerStatus(ManagerState.Stopped, "Automation paused · " + status.Text) : status;
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private SettingsViewModel SettingsPage(string section)
    {
        var settings = Settings();
        settings.Show(section);
        return settings;
    }

    /// <summary>The settings of the window, created when they or the setup assistant are opened first.</summary>
    private SettingsViewModel Settings()
    {
        if (_settings is null)
        {
            _settings = new SettingsViewModel(_context, Picker, Updates, Automation);
            _settings.AssistantRequested += (_, step) => ShowSetup(step);
            _settings.StepsRefreshed += (_, _) => RefreshStatus();
            foreach (var item in _groups[Area.Settings].SelectMany(g => g.Items))
            {
                item.Step = _settings.Steps.FirstOrDefault(s => s.Title == item.Label);
            }
        }

        return _settings;
    }

    /// <summary>Findings waiting for a decision in the current project (tray "Go through findings (N)").</summary>
    public int WaitingFindings => Picker.Current is null ? 0 : _context.Waiting.Findings;

    /// <summary>Tray "Go through findings": the queue of the pull requests with findings waiting; To do when the
    /// numbers are not read yet.</summary>
    public void GoThroughFindings()
    {
        if (_context.Waiting.FindingPullRequests is { Count: > 0 } pullRequests)
        {
            OpenQueue(pullRequests);
        }
        else
        {
            Navigate(NavigationMap.ToDo);
        }
    }

    /// <summary>Click on a notification: the project of the run, then the queue of its pull requests.</summary>
    public void ShowFindings(string project, IReadOnlyList<int> pullRequests)
    {
        if (Picker.Projects.FirstOrDefault(p => p.Name == project) is { } chosen && !chosen.Equals(Picker.Current))
        {
            Picker.Current = chosen;
        }

        OpenQueue(pullRequests);
    }

    private void OpenHit(SearchHit hit)
    {
        SearchOpen = false;
        if (hit.Project is { } project)
        {
            Picker.Current = project;
            return;
        }

        if (hit.Rule is { } rule)
        {
            OpenRule(rule.Id);
        }
    }

    /// <summary>The gym page; one for the window, so measurements go on while other pages are shown.</summary>
    public GymPageViewModel GymPage()
    {
        if (_gym is null)
        {
            _gym = new GymPageViewModel(_context, () => Picker.Current, this, CurrentSession);
        }
        else
        {
            _gym.Refresh();
        }

        return _gym;
    }

    /// <summary>The rules page of the current project.</summary>
    public RulesPageViewModel RulesPage()
    {
        if (_rules is null)
        {
            _rules = new RulesPageViewModel(_context, Picker.Current!, this, CurrentSession);
        }
        else
        {
            _rules.Reload();
        }

        return _rules;
    }

    /// <summary>Opens the rule detail under "Rules"; with <paramref name="release"/> the release panel is open too.</summary>
    public void OpenRule(string ruleId, bool release = false)
    {
        if (Picker.Current is not { } project)
        {
            return;
        }

        var detail = new RuleDetailViewModel(_context, project, ruleId, this, CurrentSession);
        if (release)
        {
            _ = detail.Loading.ContinueWith(_ => _context.Dispatcher.Post(detail.OpenRelease), TaskScheduler.Default);
        }

        ShowBelow(NavigationMap.Rules, detail, "rule:" + ruleId, ruleId);
    }

    public void OpenRules() => Navigate(NavigationMap.Rules);

    /// <summary>The review of the current project; connects to Azure DevOps on first use.</summary>
    public ReviewSession Session() => _session ??= new ReviewSession(_context, Picker.Current!);

    private ReviewSession? CurrentSession() => Picker.Current is null ? null : Session();

    public void OpenToDo() => Navigate(NavigationMap.ToDo);

    public void OpenPullRequests() => Navigate(NavigationMap.PullRequests);

    public void OpenLastRun() => Navigate(NavigationMap.LastRun);

    /// <summary>Reporting › Quality report.</summary>
    public void OpenQualityReport() => Navigate(NavigationMap.QualityReport);

    /// <summary>The queue of undecided findings, under "Review": opened from "Open pull requests" that entry stays marked, from
    /// everywhere else "Last run" (change add-back-navigation, D8).</summary>
    public void OpenQueue(IReadOnlyList<int> pullRequests)
    {
        if (Picker.Current is null)
        {
            return;
        }

        var numbers = string.Join(",", pullRequests.Select(p => p.ToString(CultureInfo.InvariantCulture)));
        ShowBelow(_page is PullRequestsPageViewModel ? NavigationMap.PullRequests : NavigationMap.LastRun,
            new FindingQueueViewModel(_context, Session(), pullRequests, this, this), "findings:" + numbers,
            pullRequests.Count == 1 ? "Findings of #" + numbers : "Findings");
    }

    /// <summary>"Run review"; with <paramref name="start"/> it starts at once with the last filters.</summary>
    public void OpenRunReview(IReadOnlyList<int>? pullRequests, bool start)
    {
        if (Picker.Current is null || (!Access.IsAvailable && _run is not { IsRunning: true }))
        {
            return;
        }

        if (_run is { IsRunning: true } running)
        {
            // One run at a time per project: show the one that is going instead of a second form.
            ShowRun(running);
            return;
        }

        var run = new RunReviewViewModel(_context, Session(), this, pullRequests);
        SetRun(run);
        ShowBelow(NavigationMap.PullRequests, run, "run", "Run review");
        if (start)
        {
            Reviewing = run.StartWhenLoadedAsync();
        }
    }

    /// <summary>The review run started from "Run review now"; tests await it.</summary>
    public Task Reviewing { get; private set; } = Task.CompletedTask;

    /// <summary>Opens the gym and measures the rules one after the other.</summary>
    public void Measure(IReadOnlyList<string> ruleIds)
    {
        if (!Access.IsAvailable)
        {
            return; // no button leads here without model access
        }

        Navigate(NavigationMap.Gym);
        var gym = GymPage();
        Measuring = gym.MeasureAsync(ruleIds);
    }

    /// <summary>The newest measurement batch; tests await it.</summary>
    public Task Measuring { get; private set; } = Task.CompletedTask;

    /// <summary>The question before "Exit" while jobs run; true when the manager may end.</summary>
    public bool ConfirmExit() =>
        _context.Jobs.Running == 0
        || _context.Shell.Confirm(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{_context.Jobs.Running} jobs are running. Exit anyway?"));

    /// <summary>The visible areas; a line parts the blocks, whichever areas are shown.</summary>
    private static List<AreaItemViewModel> BuildAreas()
    {
        var areas = new List<AreaItemViewModel>();
        int? block = null;
        foreach (var entry in NavigationMap.Areas.Where(a => a.Visible))
        {
            areas.Add(new AreaItemViewModel(entry, lineAbove: block is { } before && before != entry.Block));
            block = entry.Block;
        }

        return areas;
    }

    /// <summary>Consecutive entries with the same group heading form one group, in the order of the map.</summary>
    private static List<NavGroupViewModel> BuildGroups(Area area)
    {
        var groups = new List<NavGroupViewModel>();
        string? title = null;
        List<NavItemViewModel>? items = null;
        foreach (var entry in NavigationMap.Entries.Where(e => e.Area == area))
        {
            if (items is null || entry.Group != title || entry.Group is null)
            {
                if (items is not null)
                {
                    groups.Add(new NavGroupViewModel(title, items));
                }

                title = entry.Group;
                items = [];
            }

            items.Add(new NavItemViewModel(entry));
        }

        if (items is not null)
        {
            groups.Add(new NavGroupViewModel(title, items));
        }

        return groups;
    }
}
