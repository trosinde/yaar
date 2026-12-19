using System.Collections.ObjectModel;
using System.Globalization;
using Yade.Application;
using Yade.Core;
using Yade.Core.Models;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>"Settings" (requirement "Settings"): eight sections on the files shared with the command line. The API key is
/// never shown, only where it comes from.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    public static readonly IReadOnlyList<string> Sections =
        ["Projects", "Model sources and key", "Models and prices", "Automation and posting", "Notifications", "Repository cache", "Assistant", "About and updates"];

    private string _section = Sections[0];

    public SettingsViewModel(ManagerContext context, ProjectPickerViewModel picker, UpdateViewModel updates, AutomationController automation)
    {
        Automation = new AutomationSettingsViewModel(context, automation);
        Notifications = new NotificationSettingsViewModel(automation);
        Projects = new ProjectsSettingsViewModel(context, picker);
        ModelSource = new ModelSourceSettingsViewModel(context);
        Prices = new PricesSettingsViewModel(context);
        Cache = new CacheSettingsViewModel(context);
        Assistant = new AssistantViewModel(context);
        Updates = updates;
    }

    public string Section
    {
        get => _section;
        set => Set(ref _section, Sections.Contains(value) ? value : Sections[0]);
    }

    public ProjectsSettingsViewModel Projects { get; }

    public ModelSourceSettingsViewModel ModelSource { get; }

    public PricesSettingsViewModel Prices { get; }

    public CacheSettingsViewModel Cache { get; }

    public AutomationSettingsViewModel Automation { get; }

    public NotificationSettingsViewModel Notifications { get; }

    public AssistantViewModel Assistant { get; }

    public UpdateViewModel Updates { get; }
}

/// <summary>Settings › Projects: list, add, edit, sync, remove.</summary>
public sealed class ProjectsSettingsViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private readonly ProjectPickerViewModel _picker;
    private ProjectFormViewModel? _form;
    private string? _message;

    public ProjectsSettingsViewModel(ManagerContext context, ProjectPickerViewModel picker)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(picker);
        _context = context;
        _picker = picker;
        AddCommand = new RelayCommand(() => Open(null));
        EditCommand = new RelayCommand(p => Open(p as Project), p => p is Project);
        RemoveCommand = new RelayCommand(p => Remove((Project)p!), p => p is Project);
        SyncCommand = new AsyncCommand(p => SyncAsync((Project)p!), p => p is Project { RulesBranch: not null });
        CloseFormCommand = new RelayCommand(() => Form = null);
        SyncCommand.Failed += (_, ex) => Message = ex.Message;
    }

    public ObservableCollection<Project> Projects => _picker.Projects;

    /// <summary>The open form, or null.</summary>
    public ProjectFormViewModel? Form
    {
        get => _form;
        private set => Set(ref _form, value);
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public RelayCommand AddCommand { get; }

    public RelayCommand EditCommand { get; }

    public RelayCommand RemoveCommand { get; }

    public AsyncCommand SyncCommand { get; }

    public RelayCommand CloseFormCommand { get; }

    /// <summary>The question before removing: only the entry in <c>projects.json</c> goes.</summary>
    public static string RemoveQuestion(string name) => $"Forget project '{name}'? Nothing in the repositories is deleted.";

    private void Open(Project? project)
    {
        var form = new ProjectFormViewModel(_context, project);
        form.Saved += (_, saved) =>
        {
            // After a save the form closes and the project is selected (owner test 19.12.2026: "Close form" was unclear).
            _picker.Reload();
            _picker.Current = _picker.Projects.FirstOrDefault(p => p.Name == saved.Name) ?? _picker.Current;
            Message = $"Project '{saved.Name}' saved and selected. {form.Result}".TrimEnd();
            Form = null;
        };
        Form = form;
    }

    private void Remove(Project project)
    {
        if (!_context.Shell.Confirm(RemoveQuestion(project.Name)))
        {
            return;
        }

        ProjectService.Remove(_context.ProjectsFile, project.Name);
        _context.Log.Info("projects", $"project '{project.Name}' forgotten");
        _picker.Reload();
        Message = $"Project '{project.Name}' forgotten.";
    }

    private async Task SyncAsync(Project project)
    {
        var file = _context.ProjectsFile;
        var name = project.Name;
        var sync = await _context.Jobs.Run("Sync rules of " + name, (_, _) => _context.Projects.Sync(file, name));
        Message = $"{name}: {sync.Result} ({sync.Branch})";
        _picker.Reload();
    }
}

/// <summary>Settings › Model sources and key: source, endpoint, key set or cleared, GitHub Copilot and its sign-in.</summary>
public sealed class ModelSourceSettingsViewModel : ObservableObject
{
    private string? _signInStatus;

    private readonly ManagerContext _context;
    private int _source;
    private string _endpoint = "";
    private string _key = "";
    private string _keyState = "";
    private string? _message;
    private string? _signInCode;

    public ModelSourceSettingsViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        SaveCommand = new RelayCommand(Save);
        SetKeyCommand = new RelayCommand(SetKey, () => _key.Length > 0);
        ClearKeyCommand = new RelayCommand(ClearKey);
        SignInCommand = new AsyncCommand(SignInAsync, () => _source != SetupAssistantViewModel.EndpointSource);
        SignInCommand.Failed += (_, ex) => Message = ex.Message;
        Reload();
    }

    /// <summary>1 endpoint with API key, 2 GitHub Copilot only, 3 both.</summary>
    public int Source
    {
        get => _source;
        set
        {
            Set(ref _source, value);
            SignInCommand.Refresh();
        }
    }

    public string Endpoint
    {
        get => _endpoint;
        set => Set(ref _endpoint, value?.Trim() ?? "");
    }

    public string Key
    {
        get => _key;
        set
        {
            Set(ref _key, value ?? "");
            SetKeyCommand.Refresh();
        }
    }

    public string KeyState
    {
        get => _keyState;
        private set => Set(ref _keyState, value);
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public string? SignInCode
    {
        get => _signInCode;
        private set => Set(ref _signInCode, value);
    }

    public RelayCommand SaveCommand { get; }

    public RelayCommand SetKeyCommand { get; }

    public RelayCommand ClearKeyCommand { get; }

    public AsyncCommand SignInCommand { get; }

    private string File => _context.ModelsFile;

    private string Variable => SetupService.KeyVariable(File);

    private void Reload()
    {
        Source = SetupService.CurrentModelSource(File).Choice;
        Endpoint = SetupService.CurrentEndpoint(File) ?? "";
        RefreshKeyState();
    }

    private void RefreshKeyState()
    {
        var state = _context.Setup.KeyState(Variable);
        KeyState = state.Stored ? "Key stored (encrypted)"
            : state.FromEnvironment ? "Key from variable " + Variable
            : "No key";
    }

    private void Save()
    {
        try
        {
            if (_source != SetupAssistantViewModel.CopilotSource)
            {
                Endpoint = SetupService.SetEndpoint(File, _endpoint);
            }

            SetupService.SetModelSource(File, _source);
            _context.Log.Info("settings", string.Create(CultureInfo.InvariantCulture, $"model source {_source}, endpoint {(_endpoint.Length > 0 ? _endpoint : "none")}"));
            Message = "Saved.";
        }
        catch (ArgumentException ex)
        {
            _context.Log.Warning("settings", "model source not saved", ex);
            Message = ex.Message;
        }
    }

    private void SetKey()
    {
        try
        {
            _context.Setup.StoreKey(Variable, _key);
            Message = "Key stored.";
        }
        catch (PlatformNotSupportedException ex)
        {
            _context.Log.Warning("settings", "key not stored", ex);
            Message = ex.Message;
        }

        Key = "";
        RefreshKeyState();
    }

    private void ClearKey()
    {
        Message = _context.Models.HasKeyStore && _context.Models.ClearKey(Variable) ? "Key removed." : "No stored key.";
        RefreshKeyState();
    }

    private async Task SignInAsync()
    {
        var file = File;
        var dispatcher = _context.Dispatcher;
        var outcome = await _context.Jobs.Run("GitHub Copilot sign-in", (step, _) => _context.Setup.RunModelCheck(
            file, (page, code) =>
            {
                step.Report("waiting for the sign-in …");
                dispatcher.Post(() => SignInCode = $"Open {page} and enter {code}");
            }));
        SignInCode = null;
        Message = outcome.Check is { } check
            ? string.Create(CultureInfo.InvariantCulture, $"Signed in. GitHub Copilot: {check.CopilotModels} models.")
            : $"{outcome.Problem} {outcome.Hint}".Trim() is { Length: > 0 } problem ? problem
            : "Sign-in finished, but no models were listed. Check Settings › Models and prices.";
        // Stays next to the button (owner test 19.12.2026: after "Verifying" nothing was visible).
        SignInStatus = (outcome.Check is { CopilotModels: > 0 } ? "✓ " : "✗ ") + Message;
    }

    /// <summary>"✓ Signed in. GitHub Copilot: 12 models." or "✗ &lt;problem&gt;", right below the sign-in button.</summary>
    public string? SignInStatus
    {
        get => _signInStatus;
        private set => Set(ref _signInStatus, value);
    }
}

/// <summary>A model with its price per million tokens, or "no price".</summary>
public sealed record PriceRow(string Model, string Input, string Output);

/// <summary>Settings › Models and prices: the models of all sources with their prices from <c>models.json</c>.</summary>
public sealed class PricesSettingsViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private string? _message;

    public PricesSettingsViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        LoadCommand = new AsyncCommand(LoadAsync);
        LoadCommand.Failed += (_, ex) => Message = ex.Message;
        OpenFileCommand = new RelayCommand(() => _context.Shell.OpenUrl(_context.ModelsFile), () => File.Exists(_context.ModelsFile));
    }

    public ObservableCollection<PriceRow> Models { get; } = [];

    /// <summary>"Open settings file": prices are edited in <c>models.json</c>.</summary>
    public RelayCommand OpenFileCommand { get; }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public AsyncCommand LoadCommand { get; }

    public static PriceRow Row(ModelInfo model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.Price is { } price
            ? new PriceRow(model.Id, Money(price.InputPerMillion), Money(price.OutputPerMillion))
            : new PriceRow(model.Id, "no price", "no price");
    }

    private static string Money(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);

    private async Task LoadAsync()
    {
        var file = _context.ModelsFile;
        var catalog = await _context.Jobs.Run("List models", (_, _) => _context.Models.CatalogIfSetUp(file));
        Models.Clear();
        if (catalog is null)
        {
            Message = "No model source set up.";
            return;
        }

        foreach (var model in catalog.Models)
        {
            Models.Add(Row(model));
        }

        Message = string.Create(CultureInfo.InvariantCulture, $"{catalog.Models.Count} models. Prices per million tokens, from models.json.");
    }
}

/// <summary>A cached repository: key, size, work trees, last use.</summary>
public sealed record CacheRow(string Repository, string Size, int Worktrees, string LastUsed);

/// <summary>Settings › Repository cache: size per repository and prune (same defaults as <c>yade cache prune</c>).</summary>
public sealed class CacheSettingsViewModel : ObservableObject
{
    public static readonly TimeSpan PruneAge = TimeSpan.FromDays(7);
    public const long PruneBytes = 10L * 1024 * 1024 * 1024;

    private readonly ManagerContext _context;
    private string? _summary;

    public CacheSettingsViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        LoadCommand = new AsyncCommand(LoadAsync);
        PruneCommand = new AsyncCommand(PruneAsync);
        LoadCommand.Failed += (_, ex) => Summary = ex.Message;
        PruneCommand.Failed += (_, ex) => Summary = ex.Message;
    }

    public ObservableCollection<CacheRow> Repositories { get; } = [];

    public string? Summary
    {
        get => _summary;
        private set => Set(ref _summary, value);
    }

    public AsyncCommand LoadCommand { get; }

    public AsyncCommand PruneCommand { get; }

    public static string Size(long bytes) => bytes switch
    {
        >= 1L << 30 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1L << 30):0.0} GB"),
        >= 1L << 20 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)(1L << 20):0.0} MB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:0} KB"),
    };

    private async Task LoadAsync()
    {
        var listing = await _context.Jobs.Run("Read repository cache", (_, _) => _context.Cache.List(null));
        Repositories.Clear();
        foreach (var repo in listing.Repositories)
        {
            Repositories.Add(new CacheRow(repo.Key, Size(repo.Bytes), repo.Worktrees,
                repo.LastUsedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));
        }

        Summary = $"{listing.Root} · {Size(listing.Repositories.Sum(r => r.Bytes))}";
    }

    private async Task PruneAsync()
    {
        var result = await _context.Jobs.Run("Prune repository cache", (_, _) => _context.Cache.Prune(null, PruneAge, PruneBytes));
        await LoadAsync();
        Summary = string.Create(CultureInfo.InvariantCulture, $"{result.Removed.Count} removed, {Size(result.FreedBytes)} freed. ") + Summary;
    }
}
