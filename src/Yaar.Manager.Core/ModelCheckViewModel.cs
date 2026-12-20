using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>A model as the model check shows it: id, whether it answered, OK or the problem, and the time.</summary>
public sealed record ModelCheckRow(string Model, bool Ok, string Answer, string Time)
{
    public StepState State => Ok ? StepState.Done : StepState.Missing;
}

/// <summary>"Models", the second step of the setup assistant and the settings section (decision 71): lists the models, sends
/// each endpoint model a tiny question and signs in to GitHub Copilot. The settings add the prices.</summary>
public sealed class ModelCheckViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private StepState _state;
    private string _stateText = "";
    private bool _usesCopilot;
    private string? _summary;
    private string? _problem;
    private string? _hint;
    private string? _signInCode;

    public ModelCheckViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        CheckCommand = new AsyncCommand(() => CheckAsync(signIn: false));
        SignInCommand = new AsyncCommand(() => CheckAsync(signIn: true), () => _usesCopilot);
        foreach (var command in new[] { CheckCommand, SignInCommand })
        {
            command.Failed += (_, ex) => Problem = ex.Message;
        }

        Refresh();
    }

    public ObservableCollection<ModelCheckRow> Models { get; } = [];

    /// <summary>There is something to check only with a model source (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    /// <summary>GitHub Copilot is one of the sources; the sign-in is shown only then.</summary>
    public bool UsesCopilot
    {
        get => _usesCopilot;
        private set => Set(ref _usesCopilot, value);
    }

    /// <summary>"5 of 6 models available · GitHub Copilot: 12 models (not probed)".</summary>
    public string? Summary
    {
        get => _summary;
        private set => Set(ref _summary, value);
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

    /// <summary>"Open https://github.com/login/device and enter ABCD-1234" while the sign-in waits.</summary>
    public string? SignInCode
    {
        get => _signInCode;
        private set => Set(ref _signInCode, value);
    }

    /// <summary>What the last check of this model source said, also after a restart.</summary>
    public StepState State
    {
        get => _state;
        private set => Set(ref _state, value);
    }

    public string StateText
    {
        get => _stateText;
        private set => Set(ref _stateText, value);
    }

    public AsyncCommand CheckCommand { get; }

    public AsyncCommand SignInCommand { get; }

    /// <summary>A check ended, or the model source changed.</summary>
    public event EventHandler? Changed;

    /// <summary>The model source was saved: what the last check said about the old one is gone.</summary>
    public void SourceChanged()
    {
        if (_context.Settings.LastModelCheck is null)
        {
            Clear();
            State = StepState.Unknown;
        }

        Refresh();
    }

    public void Refresh()
    {
        UsesCopilot = SetupService.CurrentModelSource(_context.ModelsFile) is { SettingsExist: true, Choice: ModelSourceFormViewModel.CopilotSource or ModelSourceFormViewModel.BothSources };
        SignInCommand.Refresh();
        if (!_context.Access.HasSource)
        {
            Show(StepState.Unknown, NeedsAccess);
            return;
        }

        if (_context.Settings.LastModelCheck is { } last)
        {
            Show(StepState.Done, last);
        }
        else if (State != StepState.Missing)
        {
            Show(StepState.Unknown, "Not checked yet");
        }
    }

    /// <summary>State of the steps that make no sense without a model source.</summary>
    public const string NeedsAccess = "Needs model access";

    private void Show(StepState state, string text)
    {
        State = state;
        StateText = text;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Clear()
    {
        Problem = null;
        Hint = null;
        Summary = null;
        Models.Clear();
    }

    private async Task CheckAsync(bool signIn)
    {
        Clear();
        var file = _context.ModelsFile;
        var dispatcher = _context.Dispatcher;
        var outcome = await _context.Jobs.Run(signIn ? "GitHub Copilot sign-in" : "Model check", (step, _) =>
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
        if (outcome.NeedsCopilotSignIn)
        {
            _context.Access.SignedIn(false);
        }

        if (outcome.Check is not { } check)
        {
            _context.Log.Warning("setup", $"model check: {outcome.Problem} {outcome.Hint}");
            Problem = outcome.Problem;
            Hint = outcome.Hint;
            Finish(null, outcome.Problem ?? "The model check failed");
            return;
        }

        foreach (var probe in check.Probes)
        {
            Models.Add(new ModelCheckRow(
                probe.Model.Id, probe.Problem is null, probe.Problem ?? "OK",
                string.Create(CultureInfo.InvariantCulture, $"{probe.Seconds:0.0} s")));
            if (probe.Problem is not null)
            {
                _context.Log.Warning("setup", $"model check: {probe.Model.Id}: {probe.Problem}");
            }
        }

        if (check.CopilotModels > 0)
        {
            _context.Access.SignedIn(true);
        }

        var answered = check.Probes.Count(p => p.Problem is null);
        var parts = new List<string>();
        if (check.EndpointModels > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{answered} of {check.EndpointModels} models available"));
        }

        if (check.CopilotModels > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"GitHub Copilot: {check.CopilotModels} models (not probed)"));
        }

        var summary = parts.Count > 0 ? string.Join(" · ", parts) : "No models listed";
        _context.Log.Info("setup", "model check: " + summary);

        // Stays next to the button (owner test 19.12.2026: after the sign-in nothing was visible).
        Summary = signIn && check.CopilotModels > 0 ? "Signed in to GitHub Copilot. " + summary : summary;
        if (signIn && check.CopilotModels == 0)
        {
            Problem = "The sign-in finished, but GitHub Copilot lists no models.";
        }

        Finish(answered + check.CopilotModels > 0 ? summary : null, "No model answered");
    }

    private void Finish(string? available, string problem)
    {
        _context.Settings = _context.Settings with { LastModelCheck = available };
        Show(available is null ? StepState.Missing : StepState.Done, available ?? problem);
    }
}
