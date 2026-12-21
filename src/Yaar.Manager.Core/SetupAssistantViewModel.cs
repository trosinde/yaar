using System.ComponentModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>The setup assistant (requirement "Setup assistant"): the first five settings sections one after the other, in the
/// same order and with the same forms (decision 71). It asks only for what is needed; "More in Settings" opens the section of
/// the step. Skills and PATH are not part of it; the installer does them.</summary>
public sealed class SetupAssistantViewModel : ObservableObject
{
    public static readonly IReadOnlyList<string> StepTitles = SettingsViewModel.StepSections;

    private const int ModelSourceStep = 0;
    private const int ProjectStep = 2;
    private const int GymModelsStep = 3;
    private const int SharedResultsStep = 5;

    private readonly ManagerContext _context;
    private ProjectFormViewModel? _form;
    private int _step;
    private string? _note;
    private string? _problem;

    public SetupAssistantViewModel(ManagerContext context, SettingsViewModel settings)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(settings);
        _context = context;
        Settings = settings;
        NextCommand = new AsyncCommand(NextAsync, CanGoNext);
        NextCommand.Failed += (_, ex) => Problem = ex.Message;
        BackCommand = new RelayCommand(() => Open(_step - 1), () => _step > 0);
        GoToCommand = new RelayCommand(s => Open(IndexOf(s)), s => CanOpen(IndexOf(s)));
        DetailsCommand = new RelayCommand(() => DetailsRequested?.Invoke(this, StepTitle));
        ImportCommand = new RelayCommand(() => DetailsRequested?.Invoke(this, SettingsViewModel.TransferSection));

        settings.ModelSource.PropertyChanged += OnFormChanged;
        settings.GymModels.PropertyChanged += OnFormChanged;
        settings.Projects.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectsSettingsViewModel.Form))
            {
                FollowForm();
                RefreshCommands();
            }
        };
        settings.StepsRefreshed += (_, _) => RefreshCommands();
        FollowForm();
        Open(0);
    }

    /// <summary>The forms, shared with the settings sections: typed values stay when the user changes between the two.</summary>
    public SettingsViewModel Settings { get; }

    /// <summary>The steps with their state, for the row at the top.</summary>
    public IReadOnlyList<SetupStepViewModel> Steps => Settings.Steps;

    /// <summary>Index into <see cref="StepTitles"/>.</summary>
    public int Step => _step;

    public string StepTitle => StepTitles[_step];

    /// <summary>"Step 2 of 5".</summary>
    public string StepText => string.Create(CultureInfo.InvariantCulture, $"Step {_step + 1} of {StepTitles.Count}");

    /// <summary>"More in Settings › Models: prices".</summary>
    public string DetailsText => Steps[_step].Details is { Length: > 0 } details
        ? $"More in Settings › {StepTitle}: {details}"
        : $"The same form is in Settings › {StepTitle}";

    /// <summary>"Next", on the last step "Done".</summary>
    public string NextLabel => IsLast ? "Done" : "Next";

    /// <summary>What the step before stored, for example the saved project with its rules.</summary>
    public string? Note
    {
        get => _note;
        private set => Set(ref _note, value);
    }

    public string? Problem
    {
        get => _problem;
        private set => Set(ref _problem, value);
    }

    /// <summary>Stores the step and goes on; on the last step leaves the assistant for "To do".</summary>
    public AsyncCommand NextCommand { get; }

    public RelayCommand BackCommand { get; }

    /// <summary>A click on a step (<see cref="SetupStepViewModel"/>); open while the steps before it have what it needs.</summary>
    public RelayCommand GoToCommand { get; }

    public RelayCommand DetailsCommand { get; }

    /// <summary>"Import settings from a file…" on the first step: somebody who has an export does not type anything again.</summary>
    public RelayCommand ImportCommand { get; }

    public bool ShowsImport => _step == ModelSourceStep && SettingsTransferService.IsAvailable;

    /// <summary>The user clicked "Done".</summary>
    public event EventHandler? Finished;

    /// <summary>The user wants the settings section of the step.</summary>
    public event EventHandler<string>? DetailsRequested;

    private bool IsLast => _step == StepTitles.Count - 1;

    /// <summary>Shows a step with what the files say now.</summary>
    public void Open(int step)
    {
        _step = Math.Clamp(step, 0, StepTitles.Count - 1);
        Note = null;
        Problem = null;
        Settings.Show(StepTitle);
        for (var i = 0; i < Steps.Count; i++)
        {
            Steps[i].IsCurrent = i == _step;
        }

        // The models are listed at once: on this step there is nothing else to do (owner test 19.12.2026: the choice behind
        // a button was not found).
        if (_step == GymModelsStep && !Settings.GymModels.IsOpen && _context.Access.HasSource)
        {
            Settings.GymModels.OpenCommand.Execute(null);
        }

        OnPropertyChanged(nameof(Step));
        OnPropertyChanged(nameof(StepTitle));
        OnPropertyChanged(nameof(StepText));
        OnPropertyChanged(nameof(DetailsText));
        OnPropertyChanged(nameof(NextLabel));
        OnPropertyChanged(nameof(ShowsImport));
        RefreshCommands();
    }

    private int IndexOf(object? step) => step is SetupStepViewModel s ? Steps.ToList().IndexOf(s) : -1;

    private bool CanOpen(int step) =>
        step >= 0 && (step <= _step || Steps.Take(step).All(s => !s.Required || s.State == StepState.Done));

    private bool CanGoNext() => _step switch
    {
        ModelSourceStep => Settings.ModelSource.IsComplete,
        ProjectStep => _form is { } form && (!NeedsSave(form) || form.IsComplete),
        GymModelsStep => !Settings.GymModels.HasChanges || Settings.GymModels.HasChosen,
        SharedResultsStep => true, // optional: "Done" without a server is fine
        _ => true,
    };

    private static bool NeedsSave(ProjectFormViewModel form) => !form.IsEdit || form.HasChanges;

    private async Task NextAsync()
    {
        Problem = null;
        string? note = null;
        switch (_step)
        {
            case ModelSourceStep when !Settings.ModelSource.Save():
                return;
            case ProjectStep when _form is { } form && NeedsSave(form):
                await form.SaveCommand.ExecuteAsync();
                if (form.Result is null)
                {
                    return; // the form says what is wrong
                }

                note = Settings.Projects.Message;
                break;
            case GymModelsStep when Settings.GymModels.HasChanges:
                await Settings.GymModels.SaveCommand.ExecuteAsync();
                if (Settings.GymModels.IsOpen)
                {
                    return; // the card says what is wrong
                }

                note = Settings.GymModels.Message;
                break;
            case SharedResultsStep when Settings.ResultsServer.HasChanges && !Settings.ResultsServer.Save():
                return; // the form says what is wrong
        }

        if (IsLast)
        {
            _context.Log.Info("setup", "setup assistant finished");
            Finished?.Invoke(this, EventArgs.Empty);
            return;
        }

        Open(_step + 1);
        Note = note;
    }

    private void FollowForm()
    {
        if (_form is not null)
        {
            _form.PropertyChanged -= OnFormChanged;
        }

        _form = Settings.Projects.Form;
        if (_form is not null)
        {
            _form.PropertyChanged += OnFormChanged;
        }
    }

    private void OnFormChanged(object? sender, PropertyChangedEventArgs e) => NextCommand.Refresh();

    private void RefreshCommands()
    {
        NextCommand.Refresh();
        BackCommand.Refresh();
        GoToCommand.Refresh();
    }
}
