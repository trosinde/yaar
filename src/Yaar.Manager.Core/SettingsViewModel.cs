using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>"Settings" (requirements "Settings", "Settings follow the setup assistant"): first the steps of the setup
/// assistant as sections of the same name, order and form, each with more below it, then what the assistant does not ask
/// for (decision 71). The assistant works on the same forms, so typed values stay when the user changes between the two.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    public const string ModelSourceSection = "Model source";
    public const string ModelsSection = "Models";
    public const string ProjectSection = "Project";
    public const string GymModelsSection = "Gym models";
    public const string OpenCodeSection = "OpenCode";
    public const string TransferSection = "Export and import";
    public const string AssistantsSection = "AI assistants";
    public const string SharedResultsSection = "Shared results";

    /// <summary>The steps of the setup assistant, in this order; "Shared results" is optional (change add-review-results-sync).</summary>
    public static readonly IReadOnlyList<string> StepSections = [ModelSourceSection, ModelsSection, ProjectSection, GymModelsSection, OpenCodeSection, SharedResultsSection];

    public static readonly IReadOnlyList<string> Sections =
        [.. StepSections, AssistantsSection, "Automation and posting", "Notifications", "Repository cache", TransferSection, "About and updates"];

    private readonly ManagerContext _context;
    private readonly ProjectPickerViewModel _picker;
    private string _section = Sections[0];

    public SettingsViewModel(ManagerContext context, ProjectPickerViewModel picker, UpdateViewModel updates, AutomationController automation)
    {
        ArgumentNullException.ThrowIfNull(picker);
        _context = context;
        _picker = picker;
        Automation = new AutomationSettingsViewModel(context, automation);
        Notifications = new NotificationSettingsViewModel(automation);
        Projects = new ProjectsSettingsViewModel(context, picker);
        ModelSource = new ModelSourceFormViewModel(context);
        ModelCheck = new ModelCheckViewModel(context);
        Prices = new PricesSettingsViewModel(context);
        GymModels = new GymModelSettingsViewModel(context, () => picker.Current);
        Cache = new CacheSettingsViewModel(context);
        OpenCode = new OpenCodeViewModel(context, () => picker.Current?.Rules);
        Updates = updates;
        ResultsServer = new ResultsServerViewModel(context, () => picker.Current);
        ResultsServer.Changed += (_, _) => RefreshSteps();
        Transfer = new SettingsTransferViewModel(context);
        ReviewTransfer = new ReviewTransferViewModel(context);
        Assistants = new AssistantsViewModel(context.Shell, context.AssistantSetup);
        Transfer.Imported += (_, _) => AfterImport();
        Transfer.AssistantRequested += (_, _) => AssistantRequested?.Invoke(this, 0);
        Steps =
        [
            new SetupStepViewModel(ModelSourceSection, "key variable, clear key", required: true),
            new SetupStepViewModel(ModelsSection, "prices"),
            new SetupStepViewModel(ProjectSection, "all projects, wiki, thresholds, levels", required: true),
            new SetupStepViewModel(GymModelsSection, "minimum cases"),
            new SetupStepViewModel(OpenCodeSection, ""),
            new SetupStepViewModel(SharedResultsSection, ""),
        ];
        OpenAssistantCommand = new RelayCommand(() => AssistantRequested?.Invoke(this, StepIndex), () => StepIndex >= 0);

        GymModels.ShowCurrent();
        picker.CurrentChanged += (_, _) =>
        {
            GymModels.ShowCurrent();
            Projects.Follow();
            ResultsServer.Refresh();
            RefreshSteps();
        };
        ModelSource.Saved += (_, _) =>
        {
            ModelCheck.SourceChanged();
            RefreshSteps();
        };
        ModelCheck.Changed += (_, _) => RefreshSteps();
        GymModels.Saved += (_, _) => RefreshSteps();
        OpenCode.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OpenCodeViewModel.State))
            {
                RefreshSteps();
            }
        };
        RefreshSteps();
    }

    public string Section
    {
        get => _section;
        private set
        {
            if (Set(ref _section, value))
            {
                OnPropertyChanged(nameof(Step));
                OpenAssistantCommand.Refresh();
            }
        }
    }

    /// <summary>The six steps with their state, for the sections, the side bar and the assistant.</summary>
    public IReadOnlyList<SetupStepViewModel> Steps { get; }

    /// <summary>The step of the section shown, or null for a section the assistant does not have.</summary>
    public SetupStepViewModel? Step => StepIndex >= 0 ? Steps[StepIndex] : null;

    private int StepIndex => StepSections.ToList().IndexOf(_section);

    /// <summary>"Open this step in the setup assistant".</summary>
    public RelayCommand OpenAssistantCommand { get; }

    public event EventHandler<int>? AssistantRequested;

    /// <summary>The state of a step may have changed (tray icon, status bar).</summary>
    public event EventHandler? StepsRefreshed;

    public ModelSourceFormViewModel ModelSource { get; }

    public ModelCheckViewModel ModelCheck { get; }

    public PricesSettingsViewModel Prices { get; }

    public ProjectsSettingsViewModel Projects { get; }

    /// <summary>Gym models and default model of the current project, the same card as on the gym page (decision 69).</summary>
    public GymModelSettingsViewModel GymModels { get; }

    public OpenCodeViewModel OpenCode { get; }

    public CacheSettingsViewModel Cache { get; }

    public AutomationSettingsViewModel Automation { get; }

    public NotificationSettingsViewModel Notifications { get; }

    public UpdateViewModel Updates { get; }

    /// <summary>"Shared results": the YAAR server of the current project (change add-review-results-sync).</summary>
    public ResultsServerViewModel ResultsServer { get; }

    /// <summary>"Export and import" (change add-settings-transfer).</summary>
    public SettingsTransferViewModel Transfer { get; }

    /// <summary>"Export and import" › Review results (change add-review-transfer).</summary>
    public ReviewTransferViewModel ReviewTransfer { get; }

    /// <summary>Settings › AI assistants (change add-assistant-setup).</summary>
    public AssistantsViewModel Assistants { get; }

    /// <summary>Everything the window shows follows the imported files, without a restart.</summary>
    private void AfterImport()
    {
        _picker.Reload();
        ModelSource.Reload();
        ModelCheck.SourceChanged();
        Automation.Reload();
        _context.Access.Refresh();
        _context.Access.AskSignIn();
        GymModels.ShowCurrent();
        Projects.ShowCurrent();
        ReviewTransfer.Refresh();
        ResultsServer.Refresh();
        RefreshSteps();
    }

    /// <summary>Opens a section (or the step of the same name) with what the files say now; typed values stay. Unknown
    /// names open the first one.</summary>
    public void Show(string section)
    {
        var name = Sections.Contains(section) ? section : Sections[0];
        switch (name)
        {
            case ModelSourceSection:
                ModelSource.Refresh();
                break;
            case ModelsSection:
                ModelCheck.Refresh();
                break;
            case ProjectSection:
                Projects.ShowCurrent();
                break;
            case GymModelsSection:
                GymModels.ShowCurrent();
                break;
            case SharedResultsSection:
                ResultsServer.Refresh();
                break;
            case TransferSection:
                Transfer.Refresh();
                ReviewTransfer.Refresh();
                break;
            case AssistantsSection:
                Assistants.Refresh();
                break;
        }

        Section = name;
        RefreshSteps();
    }

    /// <summary>Reads what is done and what is missing (small local files).</summary>
    public void RefreshSteps()
    {
        var source = SetupService.CurrentModelSource(_context.ModelsFile);
        var hasKey = _context.Setup.KeyState(SetupService.KeyVariable(_context.ModelsFile)) is { Stored: true } or { FromEnvironment: true };
        var (sourceState, sourceText) = source switch
        {
            { SettingsExist: false } => (StepState.Missing, "No model source yet"),
            { Choice: ModelSourceFormViewModel.NoSource } => (StepState.Done, "None for now"),
            { Choice: ModelSourceFormViewModel.CopilotSource } => (StepState.Done, "GitHub Copilot"),
            { Endpoint: null } => (StepState.Missing, "No endpoint yet"),
            _ when !hasKey => (StepState.Missing, "No API key yet"),
            { Choice: ModelSourceFormViewModel.BothSources } => (StepState.Done, "Endpoint and GitHub Copilot"),
            _ => (StepState.Done, "Endpoint with API key"),
        };
        Steps[0].Show(sourceState, sourceText);
        Steps[1].Show(ModelCheck.State, ModelCheck.StateText);

        var project = _picker.Current;
        var found = project is not null && Directory.Exists(project.Rules);
        Steps[2].Show(found ? StepState.Done : StepState.Missing,
            project is null ? "No project yet" : found ? project.Name : $"{project.Name}: rule folder not found");
        var modelsMissing = _context.Access.HasSource ? StepState.Missing : StepState.Unknown;
        Steps[3].Show(GymModels.Count > 0 ? StepState.Done : modelsMissing,
            GymModels.Count switch
            {
                0 when !_context.Access.HasSource => ModelCheckViewModel.NeedsAccess,
                0 when !found => "Needs a project",
                0 => "None chosen yet",
                1 => "1 gym model",
                var count => string.Create(CultureInfo.InvariantCulture, $"{count} gym models"),
            });
        Steps[4].Show(OpenCode.State, OpenCode.StateText);
        Steps[5].Show(ResultsServer.State, ResultsServer.StateText);
        StepsRefreshed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>The step and settings section "Project": the form of the current project, or an empty one. The settings add the
/// list of all projects (add, edit, refresh, remove) and the rule repository settings.</summary>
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
        AddCommand = new RelayCommand(() => OpenUnlessChanged(null));
        EditCommand = new RelayCommand(p => OpenUnlessChanged((Project)p!), p => p is Project);
        RemoveCommand = new RelayCommand(p => Remove((Project)p!), p => p is Project);
        SyncCommand = new AsyncCommand(p => SyncAsync((Project)p!), p => p is Project);
        CancelCommand = new RelayCommand(() => Open(_picker.Current));
        SyncCommand.Failed += (_, ex) => Message = ex.Message;
    }

    public ObservableCollection<Project> Projects => _picker.Projects;

    /// <summary>The open form; null until the section or the step was shown.</summary>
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

    /// <summary>Forgets what was typed and shows the current project again.</summary>
    public RelayCommand CancelCommand { get; }

    /// <summary>The question before removing: only the entry in <c>projects.json</c> goes.</summary>
    public static string RemoveQuestion(string name) => $"Forget project '{name}'? Nothing in the repositories is deleted.";

    /// <summary>The question before another form replaces one with typed values.</summary>
    public const string DiscardQuestion = "Discard the changes of this project form?";

    /// <summary>Shows the form of the current project, or an empty one without a project; a form with typed values stays.</summary>
    public void ShowCurrent()
    {
        if (_form is null || (!_form.HasChanges && !Equals(_form.Existing, _picker.Current)))
        {
            Open(_picker.Current);
        }
        else
        {
            _form.RepositorySettings?.Refresh();
        }
    }

    /// <summary>Another project was chosen: an open form follows it.</summary>
    public void Follow()
    {
        if (_form is not null)
        {
            ShowCurrent();
        }
    }

    private void OpenUnlessChanged(Project? project)
    {
        if (_form is not { HasChanges: true } || _context.Shell.Confirm(DiscardQuestion))
        {
            Open(project);
        }
    }

    private void Open(Project? project)
    {
        var form = new ProjectFormViewModel(_context, project);
        form.Saved += (_, saved) =>
        {
            // The saved project is selected and its form shows what was stored.
            _picker.Reload();
            _picker.Current = _picker.Projects.FirstOrDefault(p => p.Name == saved.Name) ?? _picker.Current;
            Message = $"Project '{saved.Name}' saved and selected. {form.Result}".TrimEnd();
            Open(_picker.Current);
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
        var shown = _form?.Existing?.Name == project.Name;
        _picker.Reload();
        if (shown)
        {
            Open(_picker.Current);
        }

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

/// <summary>A model with its price per million tokens, or "no price".</summary>
public sealed record PriceRow(string Model, string Input, string Output);

/// <summary>Settings › Models › "Prices": the models of all sources with their prices from <c>models.json</c>.</summary>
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

/// <summary>A row of Settings › Models › "Prices"; editing a price stores it as own price.</summary>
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

/// <summary>Settings › Repository cache: size per repository and prune (same defaults as <c>yaar cache prune</c>).</summary>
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
