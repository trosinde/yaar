using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>The window: area switch, navigation, project picker, search, jobs, footer and the page shown (design D2,
/// D7). Each area remembers its last page, also across starts (<c>manager.json</c>).</summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private readonly Dictionary<Area, IReadOnlyList<NavGroupViewModel>> _groups;
    private Area _area = Area.Work;
    private string _pageKey = NavigationMap.ToDo;
    private object _page = null!;
    private SettingsViewModel? _settings;
    private bool _searchOpen;
    private ManagerStatus _status = new(ManagerState.Running, "");

    public MainViewModel(ManagerContext context, UpdateViewModel updates)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        Updates = updates;
        Picker = new ProjectPickerViewModel(context);
        Search = new SearchViewModel(Picker, OpenHit);
        _groups = Enum.GetValues<Area>().ToDictionary(a => a, a => (IReadOnlyList<NavGroupViewModel>)BuildGroups(a));
        ShowAreaCommand = new RelayCommand(a => ShowArea(a is Area area ? area : Enum.Parse<Area>((string)a!)));
        NavigateCommand = new RelayCommand(k => Navigate((string)k!));
        OpenSearchCommand = new RelayCommand(() => SearchOpen = true);
        CloseSearchCommand = new RelayCommand(() => SearchOpen = false);
        SetupCommand = new RelayCommand(ShowSetup);
        Picker.CurrentChanged += (_, _) => RefreshStatus();
        context.Jobs.Changed += (_, _) => OnPropertyChanged(nameof(RunningJobs));

        if (NeedsSetup)
        {
            ShowSetup();
        }
        else
        {
            Navigate(context.Settings.LastWorkPage ?? NavigationMap.ToDo);
        }

        RefreshStatus();
    }

    public ProjectPickerViewModel Picker { get; }

    public SearchViewModel Search { get; }

    public UpdateViewModel Updates { get; }

    public JobRegistry Jobs => _context.Jobs;

    public int RunningJobs => _context.Jobs.Running;

    public Area Area
    {
        get => _area;
        private set
        {
            if (Set(ref _area, value))
            {
                OnPropertyChanged(nameof(Groups));
                OnPropertyChanged(nameof(IsWork));
                OnPropertyChanged(nameof(IsReporting));
            }
        }
    }

    public bool IsWork => _area == Area.Work;

    public bool IsReporting => _area == Area.Reporting;

    /// <summary>The navigation of the current area.</summary>
    public IReadOnlyList<NavGroupViewModel> Groups => _groups[_area];

    public string PageKey => _pageKey;

    /// <summary>PlannedPageViewModel, SettingsViewModel or SetupAssistantViewModel.</summary>
    public object Page
    {
        get => _page;
        private set => Set(ref _page, value);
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

    public RelayCommand ShowAreaCommand { get; }

    public RelayCommand NavigateCommand { get; }

    public RelayCommand OpenSearchCommand { get; }

    public RelayCommand CloseSearchCommand { get; }

    public RelayCommand SetupCommand { get; }

    /// <summary>Raised when the status changes (tray icon).</summary>
    public event EventHandler? StatusChanged;

    /// <summary>Switches the area and opens the page this area showed last.</summary>
    public void ShowArea(Area area)
    {
        if (area == _area && Page is not SetupAssistantViewModel)
        {
            return;
        }

        var last = area == Area.Work ? _context.Settings.LastWorkPage : _context.Settings.LastReportingPage;
        Navigate(last is not null && NavigationMap.Entries.Any(e => e.Key == last && e.Area == area) ? last : NavigationMap.Home(area));
    }

    /// <summary>Opens a page by its key; unknown keys open the first page of the work area.</summary>
    public void Navigate(string key)
    {
        var entry = NavigationMap.Entries.FirstOrDefault(e => e.Key == key) ?? NavigationMap.Find(NavigationMap.ToDo);
        Area = entry.Area;
        _pageKey = entry.Key;
        Page = entry.Key == NavigationMap.Settings ? SettingsPage() : new PlannedPageViewModel(entry);
        foreach (var item in _groups.Values.SelectMany(g => g).SelectMany(g => g.Items))
        {
            item.IsSelected = item.Entry.Key == entry.Key;
        }

        _context.Settings = entry.Area == Area.Work
            ? _context.Settings with { LastWorkPage = entry.Key }
            : _context.Settings with { LastReportingPage = entry.Key };
        OnPropertyChanged(nameof(PageKey));
    }

    /// <summary>Opens a settings section directly (tray menu, links).</summary>
    public void OpenSettings(string section)
    {
        Navigate(NavigationMap.Settings);
        SettingsPage().Section = section;
    }

    public void ShowSetup()
    {
        var setup = new SetupAssistantViewModel(_context);
        setup.Finished += (_, _) =>
        {
            Picker.Reload();
            RefreshStatus();
            Navigate(NavigationMap.ToDo);
        };
        Page = setup;
        _pageKey = "setup";
        OnPropertyChanged(nameof(PageKey));
    }

    /// <summary>Reads the shared files again (the command line may have changed them).</summary>
    public void Reload()
    {
        Picker.Reload();
        RefreshStatus();
    }

    public void RefreshStatus()
    {
        Status = ManagerStatus.Compute(SetupService.CurrentModelSource(_context.ModelsFile), Picker.Projects.Count);
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private SettingsViewModel SettingsPage() => _settings ??= new SettingsViewModel(_context, Picker, Updates);

    private void OpenHit(SearchHit hit)
    {
        SearchOpen = false;
        if (hit.Project is { } project)
        {
            Picker.Current = project;
            return;
        }

        var rules = NavigationMap.Find(NavigationMap.Rules);
        Navigate(rules.Key);
        Page = new PlannedPageViewModel(rules, hit.Rule);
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
