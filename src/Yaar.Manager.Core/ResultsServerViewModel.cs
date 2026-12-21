using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>Step and settings section "Shared results" (change add-review-results-sync): the YAAR server of the current project –
/// address, the project's name there and its results key – with "Test connection". A self-signed certificate is shown with its
/// fingerprint and used only after "Trust this certificate". Optional: people who work alone leave it empty.</summary>
public sealed class ResultsServerViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private readonly Func<Project?> _current;
    private string _address = "";
    private string _serverProject = "";
    private string _key = "";
    private string? _confirmed;
    private string? _offered;
    private string? _message;
    private string? _problem;
    private bool _hasServer;
    private bool _hasKey;
    private bool _loading;

    public ResultsServerViewModel(ManagerContext context, Func<Project?> current)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(current);
        _context = context;
        _current = current;
        TestCommand = new AsyncCommand(TestAsync, () => Project is not null && _address.Trim().Length > 0 && _serverProject.Trim().Length > 0);
        TestCommand.Failed += (_, ex) => Problem = ex.Message;
        TrustCommand = new RelayCommand(Trust, () => _offered is not null);
        SaveCommand = new RelayCommand(() => Save(), () => Project is not null && HasChanges);
        RemoveCommand = new RelayCommand(Remove, () => _hasServer);
        Refresh();
    }

    private Project? Project => _current();

    /// <summary>"Shared results of demo", or a hint without a project.</summary>
    public string Heading => Project is { } project ? "Shared results of " + project.Name : "Add a project first";

    public string Address
    {
        get => _address;
        set => Edit(ref _address, value);
    }

    /// <summary>Name of the project in YAAR Web.</summary>
    public string ServerProject
    {
        get => _serverProject;
        set => Edit(ref _serverProject, value);
    }

    /// <summary>A newly typed results key; empty keeps the stored one.</summary>
    public string Key
    {
        get => _key;
        set => Edit(ref _key, value);
    }

    /// <summary>"stored" or "missing", for the label of the key box.</summary>
    public string KeyState => _hasKey ? "stored – paste to replace" : "missing";

    /// <summary>The confirmed fingerprint of a self-signed certificate; null when the system trusts the server.</summary>
    public string? Confirmed
    {
        get => _confirmed;
        private set => Set(ref _confirmed, value);
    }

    /// <summary>A fingerprint the server showed that is not confirmed yet.</summary>
    public string? Offered
    {
        get => _offered;
        private set
        {
            if (Set(ref _offered, value))
            {
                TrustCommand.Refresh();
            }
        }
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public string? Problem
    {
        get => _problem;
        private set => Set(ref _problem, value);
    }

    /// <summary>Typed values differ from what is saved.</summary>
    public bool HasChanges { get; private set; }

    /// <summary>For the step: done when a server and a key are set; otherwise optional.</summary>
    public StepState State => _hasServer && _hasKey ? StepState.Done : StepState.Unknown;

    public string StateText => _hasServer && _hasKey ? "Shared with " + _serverProject : "Optional – not set";

    public AsyncCommand TestCommand { get; }

    public RelayCommand TrustCommand { get; }

    public RelayCommand SaveCommand { get; }

    public RelayCommand RemoveCommand { get; }

    /// <summary>Saved or removed.</summary>
    public event EventHandler? Changed;

    /// <summary>Reads the settings of the current project again.</summary>
    public void Refresh()
    {
        _loading = true;
        var project = Project;
        var sync = _context.ResultsSync;
        var server = project is null ? null : sync.Server(project.Name);
        _hasServer = server is not null;
        _hasKey = project is not null && sync.HasKey(project.Name);
        Address = server?.Address ?? "";
        ServerProject = server?.Project ?? project?.Name ?? "";
        Key = "";
        Confirmed = server?.Fingerprint;
        Offered = null;
        Message = null;
        Problem = null;
        _loading = false;
        HasChanges = false;
        OnPropertyChanged(nameof(Heading));
        OnPropertyChanged(nameof(KeyState));
        OnPropertyChanged(nameof(HasChanges));
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(StateText));
        Commands();
    }

    /// <summary>Saves what was typed; false with a problem when it cannot.</summary>
    public bool Save()
    {
        Problem = null;
        if (Project is not { } project)
        {
            return false;
        }

        if (ReviewResultsSync.CheckAddress(_address) is { } problem)
        {
            Problem = problem;
            return false;
        }

        if (!_hasKey && _key.Trim().Length == 0)
        {
            Problem = "Paste the results key the project admin made on Admin › Settings of YAAR Web.";
            return false;
        }

        try
        {
            _context.ResultsSync.Configure(project.Name, new ResultsServer(_address, _serverProject, _confirmed), _key.Trim().Length > 0 ? _key : null);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException)
        {
            Problem = ex.Message;
            return false;
        }

        _context.Log.Info("settings", "YAAR server of " + project.Name + " saved");
        Refresh();
        Message = "Saved. Reviews are shared from now on; Open pull requests has \"Sync\".";
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private async Task TestAsync()
    {
        Message = null;
        Problem = null;
        Offered = null;
        var project = Project!;
        var server = new ResultsServer(_address.Trim(), _serverProject.Trim(), _confirmed);
        var sync = _context.ResultsSync;
        var key = _key;
        var probe = await _context.Jobs.Run("Test YAAR server", (_, cancel) => sync.ProbeAsync(server, key, project.Name, cancel).GetAwaiter().GetResult());
        if (probe.NeedsConfirmation)
        {
            Offered = probe.Fingerprint;
            Problem = probe.Problem;
        }
        else if (!probe.Ok)
        {
            Problem = probe.Problem;
        }
        else
        {
            Message = string.Create(CultureInfo.InvariantCulture, $"Connected. The server has reviews of {probe.PullRequests} pull requests.")
                + (_confirmed is null ? "" : " Certificate: the confirmed one.");
        }
    }

    private void Trust()
    {
        Confirmed = _offered;
        Offered = null;
        Problem = null;
        HasChanges = true;
        OnPropertyChanged(nameof(HasChanges));
        Message = "Certificate confirmed. Save, then test again.";
        Commands();
    }

    private void Remove()
    {
        if (Project is not { } project || !_context.Shell.Confirm($"Stop sharing the reviews of {project.Name}? The results key is removed from this computer."))
        {
            return;
        }

        _context.ResultsSync.Configure(project.Name, null);
        Refresh();
        Message = "Removed. Reviews of this project stay on this computer only.";
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Edit(ref string field, string? value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (Set(ref field, value ?? "", name) && !_loading)
        {
            HasChanges = true;
            OnPropertyChanged(nameof(HasChanges));
            Commands();
        }
    }

    private void Commands()
    {
        TestCommand.Refresh();
        TrustCommand.Refresh();
        SaveCommand.Refresh();
        RemoveCommand.Refresh();
    }
}
