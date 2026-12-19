using System.Collections.ObjectModel;
using System.Globalization;
using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>A model as the model check shows it: id, OK or the problem, and the time.</summary>
public sealed record ModelCheckRow(string Model, bool Ok, string Status, string Time);

/// <summary>The setup assistant (requirement "Setup assistant"): four steps on the same files as <c>yade setup</c>.
/// With GitHub Copilot only the key step is skipped. Skills and PATH are not part of it; the installer does them.</summary>
public sealed class SetupAssistantViewModel : ObservableObject
{
    public const int EndpointSource = 1;
    public const int CopilotSource = 2;
    public const int BothSources = 3;

    public static readonly IReadOnlyList<string> StepTitles = ["Model source", "API key and endpoint", "Model check", "First project"];

    private readonly ManagerContext _context;
    private int _step;
    private int _source;
    private string _endpoint;
    private string _key = "";
    private string _keyState = "";
    private string? _checkSummary;
    private string? _problem;
    private string? _hint;
    private string? _signInCode;
    private bool _needsSignIn;
    private AssistantViewModel? _assistant;
    private GymModelPickerViewModel? _gymModels;

    public SetupAssistantViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        var file = context.ModelsFile;
        var source = SetupService.CurrentModelSource(file);
        _source = source.Choice;
        _endpoint = SetupService.CurrentEndpoint(file) ?? "";
        Project = new ProjectFormViewModel(context);
        Project.Saved += (_, saved) =>
        {
            GymModels = new GymModelPickerViewModel(context, saved.Rules);
            Assistant = new AssistantViewModel(context);
        };
        FinishCommand = new RelayCommand(() => Finished?.Invoke(this, EventArgs.Empty), () => _assistant is not null);
        NextCommand = new RelayCommand(Next, CanGoNext);
        BackCommand = new RelayCommand(Back, () => _step > 0);
        CheckCommand = new AsyncCommand(() => CheckAsync(signIn: false));
        SignInCommand = new AsyncCommand(() => CheckAsync(signIn: true), () => _needsSignIn);
        foreach (var command in new[] { CheckCommand, SignInCommand })
        {
            command.Failed += (_, ex) => Problem = ex.Message;
        }

        RefreshKeyState();
    }

    /// <summary>Index into <see cref="StepTitles"/>.</summary>
    public int Step
    {
        get => _step;
        private set
        {
            if (Set(ref _step, value))
            {
                OnPropertyChanged(nameof(StepTitle));
                OnPropertyChanged(nameof(StepText));
                NextCommand.Refresh();
                BackCommand.Refresh();
            }
        }
    }

    public string StepTitle => StepTitles[_step];

    /// <summary>"Step 2 of 4"; 3 steps with Copilot only.</summary>
    public string StepText => UsesEndpoint
        ? string.Create(CultureInfo.InvariantCulture, $"Step {_step + 1} of 4")
        : string.Create(CultureInfo.InvariantCulture, $"Step {(_step == 0 ? 1 : _step)} of 3");

    /// <summary>1 endpoint with API key, 2 GitHub Copilot only, 3 both.</summary>
    public int Source
    {
        get => _source;
        set
        {
            if (Set(ref _source, value))
            {
                OnPropertyChanged(nameof(UsesEndpoint));
                OnPropertyChanged(nameof(StepText));
            }
        }
    }

    public bool UsesEndpoint => _source != CopilotSource;

    public string Endpoint
    {
        get => _endpoint;
        set
        {
            Set(ref _endpoint, value?.Trim() ?? "");
            NextCommand.Refresh();
        }
    }

    /// <summary>The key typed in; stored encrypted on "Next", never shown again.</summary>
    public string Key
    {
        get => _key;
        set
        {
            Set(ref _key, value ?? "");
            NextCommand.Refresh();
        }
    }

    /// <summary>"Key stored", "Key from variable X", "No key yet".</summary>
    public string KeyState
    {
        get => _keyState;
        private set => Set(ref _keyState, value);
    }

    public ObservableCollection<ModelCheckRow> Models { get; } = [];

    /// <summary>"5 of 6 models available · GitHub Copilot: 12 models (not probed)".</summary>
    public string? CheckSummary
    {
        get => _checkSummary;
        private set => Set(ref _checkSummary, value);
    }

    public string? Problem
    {
        get => _problem;
        private set => Set(ref _problem, value);
    }

    public string? Hint
    {
        get => _hint;
        private set => Set(ref _hint, value);
    }

    /// <summary>"Open https://github.com/login/device and enter ABCD-1234" while the Copilot sign-in waits.</summary>
    public string? SignInCode
    {
        get => _signInCode;
        private set => Set(ref _signInCode, value);
    }

    public ProjectFormViewModel Project { get; }

    /// <summary>OpenCode and skills, shown after the first project was saved; null before.</summary>
    public AssistantViewModel? Assistant
    {
        get => _assistant;
        private set
        {
            Set(ref _assistant, value);
            FinishCommand.Refresh();
        }
    }

    /// <summary>Gym models of the first project's <c>yade.json</c>, shown after it was saved; null before.</summary>
    public GymModelPickerViewModel? GymModels
    {
        get => _gymModels;
        private set => Set(ref _gymModels, value);
    }

    /// <summary>"Done": leaves the assistant for "To do".</summary>
    public RelayCommand FinishCommand { get; }

    public RelayCommand NextCommand { get; }

    public RelayCommand BackCommand { get; }

    public AsyncCommand CheckCommand { get; }

    public AsyncCommand SignInCommand { get; }

    /// <summary>The user clicked "Done" after saving the first project; the shell opens "To do".</summary>
    public event EventHandler? Finished;

    private bool CanGoNext() => _step switch
    {
        1 => _endpoint.Length > 0 && (_key.Length > 0 || !KeyState.StartsWith("No key", StringComparison.Ordinal)),
        3 => false,
        _ => true,
    };

    private void Next()
    {
        Problem = null;
        Hint = null;
        switch (_step)
        {
            case 0:
                SetupService.SetModelSource(_context.ModelsFile, _source);
                Step = UsesEndpoint ? 1 : 2;
                break;
            case 1:
                try
                {
                    Endpoint = SetupService.SetEndpoint(_context.ModelsFile, _endpoint);
                    SetupService.SetModelSource(_context.ModelsFile, _source);
                    if (_key.Length > 0)
                    {
                        _context.Setup.StoreKey(SetupService.KeyVariable(_context.ModelsFile), _key);
                        Key = "";
                    }
                }
                catch (Exception ex) when (ex is ArgumentException or PlatformNotSupportedException or InvalidOperationException)
                {
                    _context.Log.Warning("setup", "endpoint or key not saved", ex);
                    Problem = ex.Message;
                    return;
                }

                RefreshKeyState();
                Step = 2;
                break;
            case 2:
                Step = 3;
                break;
        }
    }

    private void Back()
    {
        Problem = null;
        Hint = null;
        Step = _step == 2 && !UsesEndpoint ? 0 : _step - 1;
    }

    private void RefreshKeyState()
    {
        var state = _context.Setup.KeyState(SetupService.KeyVariable(_context.ModelsFile));
        KeyState = state.Stored ? "Key stored (encrypted)"
            : state.FromEnvironment ? "Key from variable " + SetupService.KeyVariable(_context.ModelsFile)
            : "No key yet";
        NextCommand.Refresh();
    }

    private async Task CheckAsync(bool signIn)
    {
        Problem = null;
        Hint = null;
        Models.Clear();
        CheckSummary = null;
        var file = _context.ModelsFile;
        var dispatcher = _context.Dispatcher;
        var outcome = await _context.Jobs.Run("Model check", (step, _) =>
        {
            step.Report("checking the models …");
            Action<string, string>? showCode = signIn
                ? (page, code) =>
                {
                    step.Report("waiting for the sign-in …");
                    dispatcher.Post(() => SignInCode = $"Open {page} and enter {code}");
                }
                : null;
            return _context.Setup.RunModelCheck(file, showCode);
        });
        SignInCode = null;
        _needsSignIn = outcome.NeedsCopilotSignIn;
        SignInCommand.Refresh();
        if (outcome.Check is not { } check)
        {
            _context.Log.Warning("setup", $"model check: {outcome.Problem} {outcome.Hint}");
            Problem = outcome.Problem;
            Hint = outcome.Hint;
            return;
        }

        foreach (var probe in check.Probes)
        {
            Models.Add(new ModelCheckRow(
                probe.Model.Id, probe.Problem is null, probe.Problem ?? "OK",
                string.Create(CultureInfo.InvariantCulture, $"{probe.Seconds:0.0} s")));
        }

        var parts = new List<string>();
        if (check.EndpointModels > 0 || UsesEndpoint)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{check.Probes.Count(p => p.Problem is null)} of {check.EndpointModels} models available"));
        }

        if (check.CopilotModels > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"GitHub Copilot: {check.CopilotModels} models (not probed)"));
        }

        CheckSummary = string.Join(" · ", parts);
        foreach (var failed in check.Probes.Where(p => p.Problem is not null))
        {
            _context.Log.Warning("setup", $"model check: {failed.Model.Id}: {failed.Problem}");
        }

        _context.Log.Info("setup", "model check: " + CheckSummary);
    }
}
