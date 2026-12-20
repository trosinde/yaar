using System.Globalization;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>"Model source", the form of the setup assistant's first step and of the settings section (decision 71): GitHub
/// Copilot, endpoint with key, both, or none for now (decision 87). The settings add the key variable and "Clear key". The key is never shown, only
/// where it comes from.</summary>
public sealed class ModelSourceFormViewModel : ObservableObject
{
    public const int EndpointSource = 1;
    public const int CopilotSource = 2;
    public const int BothSources = 3;

    /// <summary>"None for now": YAAR works without model access.</summary>
    public const int NoSource = SetupService.NoSource;

    private readonly ManagerContext _context;
    private (int Source, string Endpoint, string KeyVariable) _stored;
    private int _source;
    private string _endpoint = "";
    private string _keyVariable = "";
    private string _key = "";
    private string _keyState = "";
    private bool _hasKey;
    private string? _message;
    private string? _problem;

    public ModelSourceFormViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        SaveCommand = new RelayCommand(() => Save());
        ClearKeyCommand = new RelayCommand(ClearKey);
        Load();
    }

    /// <summary>1 endpoint with API key, 2 GitHub Copilot only, 3 both, 4 none for now.</summary>
    public int Source
    {
        get => _source;
        set
        {
            if (Set(ref _source, value))
            {
                OnPropertyChanged(nameof(UsesEndpoint));
                OnPropertyChanged(nameof(IsComplete));
            }
        }
    }

    /// <summary>Endpoint and key are asked for only then.</summary>
    public bool UsesEndpoint => _source is EndpointSource or BothSources;

    public string Endpoint
    {
        get => _endpoint;
        set
        {
            if (Set(ref _endpoint, value?.Trim() ?? ""))
            {
                OnPropertyChanged(nameof(IsComplete));
            }
        }
    }

    /// <summary>The key typed in; stored encrypted on save, never shown again.</summary>
    public string Key
    {
        get => _key;
        set
        {
            if (Set(ref _key, value ?? ""))
            {
                OnPropertyChanged(nameof(IsComplete));
            }
        }
    }

    /// <summary>Name of the environment variable that may hold the key (<c>apiKeyEnv</c>); only in the settings.</summary>
    public string KeyVariable
    {
        get => _keyVariable;
        set => Set(ref _keyVariable, value?.Trim() ?? "");
    }

    /// <summary>"Key stored (encrypted)", "Key from variable X", "No key yet".</summary>
    public string KeyState
    {
        get => _keyState;
        private set => Set(ref _keyState, value);
    }

    /// <summary>A key is stored or comes from the environment.</summary>
    public bool HasKey
    {
        get => _hasKey;
        private set => Set(ref _hasKey, value);
    }

    /// <summary>Everything the source needs is there; only then the assistant goes on.</summary>
    public bool IsComplete => !UsesEndpoint || (_endpoint.Length > 0 && (_key.Length > 0 || HasKey));

    /// <summary>Something was typed or chosen that is not saved yet.</summary>
    public bool HasChanges => _key.Length > 0 || _stored != (_source, _endpoint, _keyVariable);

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

    public RelayCommand SaveCommand { get; }

    public RelayCommand ClearKeyCommand { get; }

    /// <summary>The source or the key changed on disk.</summary>
    public event EventHandler? Saved;

    private string File => _context.ModelsFile;

    /// <summary>Reads the files again (the command line may have changed them); typed values stay.</summary>
    public void Refresh()
    {
        if (!HasChanges)
        {
            Load();
        }
    }

    /// <summary>Reads the files again and drops typed values: an import wrote them.</summary>
    public void Reload()
    {
        Key = "";
        Message = null;
        Problem = null;
        Load();
    }

    /// <summary>Writes source, endpoint, key variable and a typed key; false with <see cref="Problem"/> when a value is wrong.</summary>
    public bool Save()
    {
        Message = null;
        Problem = null;
        var changed = HasChanges;
        try
        {
            if (UsesEndpoint)
            {
                Endpoint = SetupService.SetEndpoint(File, _endpoint);
            }

            SetupService.SetModelSource(File, _source);
            var before = SetupService.KeyVariable(File);
            if (_keyVariable != before)
            {
                KeyVariable = SetupService.SetKeyVariable(File, _keyVariable);
            }

            var typed = UsesEndpoint && _key.Length > 0;
            if (typed)
            {
                _context.Setup.StoreKey(_keyVariable, _key);
            }

            Key = "";
            _stored = (_source, _endpoint, _keyVariable);
            Message = before == _keyVariable || typed
                ? "Saved."
                : $"Saved. The key is now looked up as {_keyVariable}; a key stored for {before} is not moved – enter it again.";
        }
        catch (Exception ex) when (ex is ArgumentException or PlatformNotSupportedException or InvalidOperationException)
        {
            _context.Log.Warning("settings", "model source not saved", ex);
            Problem = ex.Message;
            return false;
        }

        if (changed)
        {
            // What the last model check said belongs to the old source.
            _context.Settings = _context.Settings with { LastModelCheck = null };
        }

        RefreshKeyState();
        _context.Access.Refresh();
        _context.Access.AskSignIn();
        _context.Log.Info("settings", string.Create(CultureInfo.InvariantCulture, $"model source {_source}, endpoint {(_endpoint.Length > 0 ? _endpoint : "none")}"));
        Saved?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void Load()
    {
        Source = SetupService.CurrentModelSource(File).Choice;
        Endpoint = SetupService.CurrentEndpoint(File) ?? "";
        KeyVariable = SetupService.KeyVariable(File);
        _stored = (_source, _endpoint, _keyVariable);
        RefreshKeyState();
    }

    private void RefreshKeyState()
    {
        var variable = SetupService.KeyVariable(File);
        var state = _context.Setup.KeyState(variable);
        HasKey = state.Stored || state.FromEnvironment;
        KeyState = state.Stored ? "Key stored (encrypted)"
            : state.FromEnvironment ? "Key from variable " + variable
            : "No key yet";
        OnPropertyChanged(nameof(IsComplete));
    }

    private void ClearKey()
    {
        Problem = null;
        Message = _context.Models.HasKeyStore && _context.Models.ClearKey(SetupService.KeyVariable(File)) ? "Key removed." : "No stored key.";
        RefreshKeyState();
        _context.Access.Refresh();
        Saved?.Invoke(this, EventArgs.Empty);
    }
}
