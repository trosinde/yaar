using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>Whether the manager can call a model, for every page (change change-model-access-optional, decision 87).
/// Actions that need a model bind their visibility to <see cref="IsAvailable"/>; the pages show <see cref="Hint"/> with
/// "Set up model access" instead. Used on the UI thread.</summary>
public sealed class ModelAccessViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private ModelAccessState _state;

    public ModelAccessViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        SetUpCommand = new RelayCommand(() => SetUpRequested?.Invoke(this, EventArgs.Empty));
        _state = Read();
    }

    public ModelAccessState State => _state;

    /// <summary>Reviews, measurements and proposals can start.</summary>
    public bool IsAvailable => _state == ModelAccessState.Available;

    /// <summary>A model source was chosen, also when its key or sign-in is missing; only then a model check makes sense.</summary>
    public bool HasSource => _state is not (ModelAccessState.NotChosen or ModelAccessState.SwitchedOff);

    /// <summary>"No model access: reviews and training are off."</summary>
    public static string Hint => ModelAccessRule.Hint;

    /// <summary>"No API key yet", or empty.</summary>
    public string Reason => ModelAccessRule.Reason(_state);

    /// <summary>"Set up model access": Settings › Model source.</summary>
    public RelayCommand SetUpCommand { get; }

    public event EventHandler? SetUpRequested;

    /// <summary>The state changed; pages read again what depends on it.</summary>
    public event EventHandler? Changed;

    /// <summary>The newest question to the Copilot runtime; tests await it.</summary>
    public Task Asking { get; private set; } = Task.CompletedTask;

    /// <summary>Reads settings, key and the known sign-in again (small local files, no network).</summary>
    public void Refresh()
    {
        var state = Read();
        if (state == _state)
        {
            return;
        }

        _state = state;
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(IsAvailable));
        OnPropertyChanged(nameof(HasSource));
        OnPropertyChanged(nameof(Reason));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Remembers whether somebody is signed in to GitHub Copilot on this computer.</summary>
    public void SignedIn(bool signedIn)
    {
        if (_context.Settings.CopilotSignedIn != signedIn)
        {
            _context.Settings = _context.Settings with { CopilotSignedIn = signedIn };
        }

        Refresh();
    }

    /// <summary>Asks the Copilot runtime once in the background when only the sign-in is missing or not known (design D2);
    /// the command line may have signed in meanwhile.</summary>
    public void AskSignIn()
    {
        if (_state == ModelAccessState.SignInMissing)
        {
            Asking = AskSignInAsync();
        }
    }

    private async Task AskSignInAsync()
    {
        var ask = _context.CopilotSignIn;
        var file = _context.ModelsFile;
        try
        {
            SignedIn(await Task.Run(() => ask(file)).ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException or OperationCanceledException or System.ComponentModel.Win32Exception)
        {
            // The last known answer stays; the model check in the settings says what is wrong.
            _context.Log.Warning("setup", "GitHub Copilot sign-in not readable", ex);
        }
    }

    private ModelAccessState Read()
    {
        try
        {
            // A model check of an earlier version that listed Copilot models proves the sign-in.
            var known = _context.Settings.CopilotSignedIn
                ?? _context.Settings.LastModelCheck?.Contains("GitHub Copilot:", StringComparison.Ordinal) == true;
            return _context.Setup.Access(_context.ModelsFile, known);
        }
        catch (InvalidOperationException ex)
        {
            // A broken settings file is an error the pages report, not missing access.
            _context.Log.Warning("setup", "model settings not readable", ex);
            return ModelAccessState.Available;
        }
    }
}
