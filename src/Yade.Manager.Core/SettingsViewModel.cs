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
        GymModels = new GymModelSettingsViewModel(context, () => picker.Current, ShowGymModels);
        picker.CurrentChanged += (_, _) => ShowGymModels();
        ShowGymModels();
        Cache = new CacheSettingsViewModel(context);
        Assistant = new AssistantViewModel(context);
        Updates = updates;

        void ShowGymModels() => GymModels.ShowCurrent();
    }

    public string Section
    {
        get => _section;
        set => Set(ref _section, Sections.Contains(value) ? value : Sections[0]);
    }

    public ProjectsSettingsViewModel Projects { get; }

    public ModelSourceSettingsViewModel ModelSource { get; }

    public PricesSettingsViewModel Prices { get; }

    /// <summary>Gym models and default model of the current project, the same card as on the gym page (decision 69).</summary>
    public GymModelSettingsViewModel GymModels { get; }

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
        SyncCommand = new AsyncCommand(p => SyncAsync((Project)p!), p => p is Project);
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

    /// <summary>"Refresh" of a project: like Refresh on the Rules page – fetch and fast-forward the rule branch, then
    /// validate (polish-manager-first-use 2.6).</summary>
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
        var notes = new List<string>();
        if (project.RulesBranch is not null)
        {
            try
            {
                var sync = await _context.Jobs.Run("Refresh rules of " + name, (_, _) => _context.Projects.Sync(file, name));
                notes.Add($"rules {sync.Result} ({sync.Branch})");
            }
            catch (InvalidOperationException ex)
            {
                notes.Add("not updated: " + ex.Message);
            }
        }

        var root = project.Rules;
        var check = await Task.Run(() => ProjectService.CheckRules(root)).ConfigureAwait(true);
        notes.Add(check.Errors == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{check.Rules} rules, no errors")
            : string.Create(CultureInfo.InvariantCulture, $"{check.Errors} errors: ") + string.Join(" · ", check.FirstErrors));
        Message = $"{name}: " + string.Join(" · ", notes) + ".";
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
    private string _keyVariable = "";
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

    /// <summary>Name of the environment variable that may hold the key (<c>apiKeyEnv</c>); saved with "Save".</summary>
    public string KeyVariable
    {
        get => _keyVariable;
        set => Set(ref _keyVariable, value?.Trim() ?? "");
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
        KeyVariable = Variable;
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
            var before = Variable;
            KeyVariable = SetupService.SetKeyVariable(File, _keyVariable);
            RefreshKeyState();
            _context.Log.Info("settings", string.Create(CultureInfo.InvariantCulture, $"model source {_source}, endpoint {(_endpoint.Length > 0 ? _endpoint : "none")}"));
            Message = before == KeyVariable ? "Saved." : $"Saved. The key is now looked up as {KeyVariable}; a key stored for {before} is not moved – set it again.";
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
        UpdatePricingCommand = new AsyncCommand(UpdatePricingAsync);
        UpdatePricingCommand.Failed += (_, ex) => Message = ex.Message;
        OpenFileCommand = new RelayCommand(() => _context.Shell.OpenUrl(_context.ModelsFile), () => File.Exists(_context.ModelsFile));
    }

    /// <summary>One editable row per model: input and output price, and where the price comes from.</summary>
    public ObservableCollection<PriceRowViewModel> Models { get; } = [];

    /// <summary>"Open settings file": <c>models.json</c>.</summary>
    public RelayCommand OpenFileCommand { get; }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public AsyncCommand LoadCommand { get; }

    /// <summary>"Update pricing": public list prices for every model without an own price (change polish-prices).</summary>
    public AsyncCommand UpdatePricingCommand { get; }

    public static PriceRow Row(ModelInfo model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.Price is { } price
            ? new PriceRow(model.Id, Money(price.InputPerMillion), Money(price.OutputPerMillion))
            : new PriceRow(model.Id, "no price", "no price");
    }

    public static string Money(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);

    /// <summary>"list price 2026-12-19", "own", "Copilot plan" or "no price".</summary>
    public static string SourceText(PriceSource source) => source switch
    {
        PriceSource.Reference => "list price " + ReferencePrices.AsOf,
        PriceSource.Own => "own",
        PriceSource.CopilotPlan => "Copilot plan (premium requests)",
        _ => "no price",
    };

    private async Task<IReadOnlyList<string>?> ModelIdsAsync()
    {
        var file = _context.ModelsFile;
        var catalog = await _context.Jobs.Run("List models", (_, _) => _context.Models.CatalogIfSetUp(file));
        return catalog?.Models.Select(m => m.Id).ToList();
    }

    private async Task LoadAsync()
    {
        var ids = await ModelIdsAsync();
        if (ids is null)
        {
            Models.Clear();
            Message = "No model source set up.";
            return;
        }

        Show(ids);
        Message = string.Create(CultureInfo.InvariantCulture,
            $"{ids.Count} models. USD per million tokens; click a price to enter your own (company agreement). \"Update pricing\" fills public list prices as an order of magnitude.");
    }

    private async Task UpdatePricingAsync()
    {
        IReadOnlyList<string>? ids = Models.Count > 0 ? Models.Select(m => m.Model).ToList() : await ModelIdsAsync();
        if (ids is null)
        {
            Message = "No model source set up.";
            return;
        }

        var file = _context.ModelsFile;
        var update = await _context.Jobs.Run("Update pricing", (_, _) => PriceService.Update(file, ids));
        Show(ids);
        Message = string.Create(CultureInfo.InvariantCulture,
            $"{update.Set} list prices set (as of {ReferencePrices.AsOf}, standard tier, order of magnitude – company agreements differ), {update.OwnKept} own prices kept.")
            + (update.Unknown.Count > 0 ? " No list price for: " + string.Join(", ", update.Unknown) + " – enter your own." : "")
            + (update.Copilot > 0 ? string.Create(CultureInfo.InvariantCulture, $" {update.Copilot} Copilot models are billed by your Copilot plan, not per token.") : "");
        _context.Log.Info("prices", Message);
    }

    private void Show(IReadOnlyList<string> ids)
    {
        Models.Clear();
        foreach (var entry in PriceService.Read(_context.ModelsFile, ids))
        {
            Models.Add(new PriceRowViewModel(entry, Save));
        }
    }

    /// <summary>Stores what the user typed as an own price; both fields empty removes the price.</summary>
    private string? Save(PriceRowViewModel row)
    {
        var file = _context.ModelsFile;
        try
        {
            if (row.Input.Trim().Length == 0 && row.Output.Trim().Length == 0)
            {
                PriceService.Clear(file, row.Model);
                Message = row.Model + ": price removed; \"Update pricing\" sets the list price again.";
                return null;
            }

            if (PriceService.Parse(row.Input) is not { } input || PriceService.Parse(row.Output) is not { } output)
            {
                Message = row.Model + ": enter input and output as numbers of 0 or more, for example 4.00 and 20.00.";
                return Message;
            }

            PriceService.SetOwn(file, row.Model, input, output);
            Message = row.Model + ": own price saved.";
            _context.Log.Info("prices", Message);
            return null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
        {
            Message = ex.Message;
            return ex.Message;
        }
    }
}

/// <summary>A row of Settings › Models and prices; editing a price stores it as own price.</summary>
public sealed class PriceRowViewModel : ObservableObject
{
    private readonly Func<PriceRowViewModel, string?> _save;
    private string _input;
    private string _output;
    private PriceSource _source;

    public PriceRowViewModel(ModelPriceEntry entry, Func<PriceRowViewModel, string?> save)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _save = save;
        Model = entry.Model;
        _input = entry.Price is { } p ? PricesSettingsViewModel.Money(p.InputPerMillion) : "";
        _output = entry.Price is { } q ? PricesSettingsViewModel.Money(q.OutputPerMillion) : "";
        _source = entry.Source;
    }

    public string Model { get; }

    public string Input
    {
        get => _input;
        set => Edit(ref _input, value, nameof(Input));
    }

    public string Output
    {
        get => _output;
        set => Edit(ref _output, value, nameof(Output));
    }

    public string Source => PricesSettingsViewModel.SourceText(_source);

    private void Edit(ref string field, string? value, string name)
    {
        if (!Set(ref field, value ?? "", name))
        {
            return;
        }

        // Wait for the second field of a new price before saving.
        if (_input.Trim().Length > 0 != (_output.Trim().Length > 0))
        {
            return;
        }

        if (_save(this) is null)
        {
            _source = _input.Trim().Length == 0 ? PriceSource.None : PriceSource.Own;
            OnPropertyChanged(nameof(Source));
        }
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
