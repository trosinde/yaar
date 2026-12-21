using System.Text.Json;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>What the window does that a view model cannot: open a page in the browser, copy text, ask yes or no.</summary>
public interface IShell
{
    /// <summary>Opens a web page in the browser, a folder in Explorer or a file in its program.</summary>
    void OpenUrl(string url);

    void CopyText(string text);

    bool Confirm(string question);

    /// <summary>Starts a console program in its own window (OpenCode in a terminal).</summary>
    void Start(string program, IReadOnlyList<string> arguments, string workingDirectory);

    /// <summary>Asks where to save a settings file, or a review results file; null when the user cancels.</summary>
    string? ChooseFileToSave(string suggestedName, TransferFileKind kind = TransferFileKind.Settings);

    /// <summary>Asks for a settings file, or a review results file, to import; null when the user cancels.</summary>
    string? ChooseFileToOpen(TransferFileKind kind = TransferFileKind.Settings);

    /// <summary>Asks for a folder; null when the user cancels.</summary>
    string? ChooseFolder(string title);
}

/// <summary>Which file a file dialog asks for: <c>*.yaar-settings</c> or <c>*.yaar-reviews</c> (change add-review-transfer).</summary>
public enum TransferFileKind
{
    Settings,
    ReviewResults,
}

/// <summary>State of the window kept for the next start (design D7): last project and last page per area; <paramref
/// name="LastWorkPage"/> is the last page of To do, Review or Train, where the manager starts. Only the manager writes this
/// file.</summary>
public sealed record ManagerSettings(string? LastProject = null, string? LastWorkPage = null, string? LastReportingPage = null,
    IReadOnlyDictionary<string, ReviewFilter>? ReviewFilters = null, AutomationSettings? Automation = null,
    IReadOnlyDictionary<string, string>? CoverageGroups = null, string? OpenCodePath = null, string? LastModelCheck = null,
    OpenCodeWay OpenCodeWay = OpenCodeWay.Automatic, IReadOnlyList<string>? OpenCodeVariables = null,
    string? LastReviewPage = null, string? LastTrainPage = null, bool? CopilotSignedIn = null)
{
    public const string FileName = "manager.json";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static ManagerSettings Load(string file)
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<ManagerSettings>(File.ReadAllText(file)) ?? new() : new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(this, Json));
    }
}

/// <summary>Category and status of the last review run of a project (change add-manager-review, design D3).</summary>
public sealed record ReviewFilter(string? Category, string Status);

/// <summary>Everything the view models share: the services of the application layer on one environment, the files
/// they work on, the shell, the dispatcher and the jobs (design D3, D6, D7).</summary>
public sealed class ManagerContext
{
    private ManagerSettings _settings;

    public ManagerContext(YaarEnvironment environment, IShell shell, IUiDispatcher dispatcher, AssistantService? assistant = null, DiagnosticLog? log = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        Environment = environment;
        Shell = shell;
        Dispatcher = dispatcher;
        Projects = new ProjectService(environment);
        Models = new ModelService(environment);
        Setup = new SetupService(environment);
        CopilotSignIn = Setup.AskCopilotSignIn;
        Cache = new CacheService(environment);
        Gym = new GymService(environment);
        Train = new TrainService(environment);
        Automation = new AutomationService(environment);
        Reporting = new ReportingService(environment);
        Stats = new StatsService(environment);
        Discovery = new DiscoveryService(environment);
        Publish = new PublishService(environment);
        Costs = new CostService(environment);
        Performance = new PerformanceService(environment);
        Transfer = new SettingsTransferService(environment);
        Assistant = assistant ?? AssistantService.ForCurrentUser();
        AssistantSetup = AssistantSetupService.ForCurrentUser();
        Log = log ?? new DiagnosticLog(DiagnosticLog.ResolveFolder(environment.Variables), "manager");
        Jobs = new JobRegistry(dispatcher, Log);
        ProjectsFile = Projects.ProjectsFile(null);
        ModelsFile = Models.SettingsPath(null);
        SettingsFile = Path.Join(Path.GetDirectoryName(ProjectsFile) ?? ".", ManagerSettings.FileName);
        PostingFile = Path.Join(Path.GetDirectoryName(ProjectsFile) ?? ".", PostingStore.FileName);
        _settings = ManagerSettings.Load(SettingsFile);
        Assistant.OwnPath = _settings.OpenCodePath;
        Assistant.Way = _settings.OpenCodeWay;
        Access = new ModelAccessViewModel(this);
        Waiting.CanTrain = Access.IsAvailable;
        Access.Changed += (_, _) => Waiting.CanTrain = Access.IsAvailable;
    }

    public YaarEnvironment Environment { get; }

    public IShell Shell { get; }

    public IUiDispatcher Dispatcher { get; }

    public ProjectService Projects { get; }

    public ModelService Models { get; }

    public SetupService Setup { get; }

    public CacheService Cache { get; }

    public GymService Gym { get; }

    public TrainService Train { get; }

    public AutomationService Automation { get; }

    public ReportingService Reporting { get; }

    public StatsService Stats { get; }

    /// <summary>Rule discovery from review comments (change add-rule-discovery).</summary>
    public DiscoveryService Discovery { get; }

    /// <summary>Gym results and releases through a pull request into the rule branch (change add-direct-push).</summary>
    public PublishService Publish { get; set; }

    /// <summary>Costs of the whole team from the rule repository (change add-direct-push).</summary>
    public CostService Costs { get; }

    /// <summary>Time and cost per run of the rules, from the same records as the costs (change add-performance-reporting).</summary>
    public PerformanceService Performance { get; }

    /// <summary>Tray notifications; none by default (tests, command line).</summary>
    public INotifier Notifier { get; set; } = NoNotifier.Instance;

    /// <summary>The Windows task scheduler; none by default.</summary>
    public IScheduledTasks ScheduledTasks { get; set; } = NoScheduledTasks.Instance;

    /// <summary><c>posting.json</c> next to <c>projects.json</c>: Allow, Ask or Block per author.</summary>
    public string PostingFile { get; }

    public AssistantService Assistant { get; }

    /// <summary>The YAAR skills in Claude, GitHub Copilot and OpenCode (change add-assistant-setup); tests set their own folders.</summary>
    public AssistantSetupService AssistantSetup { get; set; }

    /// <summary>Environment variables of the Windows user that the manager sets for OpenCode.</summary>
    public UserVariables UserVariables { get; set; } = UserVariables.ForCurrentUser();

    public JobRegistry Jobs { get; }

    /// <summary>What waits in the current project, for the numbers of the navigation; the pages bring what they read.</summary>
    public WaitingCounts Waiting { get; } = new();

    /// <summary>Whether a model can be called; pages hide what needs one (decision 87).</summary>
    public ModelAccessViewModel Access { get; }

    /// <summary>Asks whether somebody is signed in to GitHub Copilot on this computer, for the model settings file; tests
    /// answer without the Copilot runtime.</summary>
    public Func<string, bool> CopilotSignIn { get; set; }

    /// <summary>The diagnostic log, shared with the command line.</summary>
    public DiagnosticLog Log { get; }

    /// <summary><c>projects.json</c>, shared with the command line.</summary>
    public string ProjectsFile { get; }

    /// <summary><c>models.json</c>, shared with the command line.</summary>
    public string ModelsFile { get; }

    /// <summary><c>manager.json</c> next to <c>projects.json</c>.</summary>
    public string SettingsFile { get; }

    /// <summary>Export and import of the settings (change add-settings-transfer).</summary>
    public SettingsTransferService Transfer { get; set; }

    /// <summary>Export and import of review results (change add-review-transfer), on the reviews folder the environment names now.</summary>
    public ReviewTransferService ReviewTransfer => ReviewTransferService.ForUser(Environment);

    /// <summary>Review results shared through YAAR Web (change add-review-results-sync).</summary>
    public ReviewResultsSync ResultsSync => ReviewResultsSync.ForUser(Environment);

    /// <summary>Reads <c>manager.json</c> again after an import wrote it.</summary>
    public void ReloadSettings() => _settings = ManagerSettings.Load(SettingsFile);

    public ManagerSettings Settings
    {
        get => _settings;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _settings = value;
            Assistant.OwnPath = value.OpenCodePath;
            Assistant.Way = value.OpenCodeWay;
            value.Save(SettingsFile);
        }
    }
}
