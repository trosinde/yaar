using System.Collections.ObjectModel;
using System.Globalization;
using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>"OpenCode", the last step of the setup assistant and the settings section (requirement "OpenCode check", decision
/// 71): whether OpenCode and the YADE skills are found, its path, how it is opened, variables for it and a try (decision 78).
/// The manager only opens the download page; it installs nothing itself.</summary>
public sealed class OpenCodeViewModel : BusyViewModel
{
    /// <summary>Harmless, and its answer shows whether OpenCode finds the YADE skills.</summary>
    public const string TryPrompt = "List the names of the YADE skills you can use. Change nothing.";

    private readonly Func<string?> _folder;
    private readonly ManagerContext _context;
    private AssistantInfo? _info;
    private string _ownPath;
    private string? _pathProblem;
    private string _variableName = "";
    private string _variableValue = "";
    private string? _variableMessage;
    private string? _tryMessage;

    /// <summary>The form on the settings of <paramref name="context"/>; looks for OpenCode at once, in the background.</summary>
    /// <param name="context">Settings, shell and services of the manager.</param>
    /// <param name="folder">Rule folder of the current project for "Open OpenCode"; null for none.</param>
    public OpenCodeViewModel(ManagerContext context, Func<string?>? folder = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _folder = folder ?? (() => null);
        _context = context;
        DownloadCommand = new RelayCommand(() => _context.Shell.OpenUrl(AssistantService.DownloadUrl));
        RefreshCommand = new RelayCommand(Refresh);
        _ownPath = context.Settings.OpenCodePath ?? "";
        SetPathCommand = new RelayCommand(SetPath);
        ClearPathCommand = new RelayCommand(ClearPath, () => _context.Settings.OpenCodePath is not null);
        SetVariableCommand = new RelayCommand(SetVariable);
        RemoveVariableCommand = new RelayCommand(v => RemoveVariable(((OpenCodeVariable)v!).Name), v => v is OpenCodeVariable);
        TryCommand = new AsyncCommand(async () => TryMessage = await OpenCodeLauncher.OpenAsync(_context, TryFolder(), TryPrompt).ConfigureAwait(true));
        ShowVariables();
        Refresh();
    }

    /// <summary>"OpenCode Desktop found", "OpenCode found: &lt;path&gt;" or "OpenCode not found – rules are improved in
    /// OpenCode."</summary>
    public string OpenCodeText => _info switch
    {
        null => "Looking for OpenCode …",
        { OpenCodeDesktop: true } => "OpenCode Desktop found",
        { OpenCodeOnPath: { } path } when path == _context.Settings.OpenCodePath => "OpenCode: your path " + path,
        { OpenCodeOnPath: { } path } => "OpenCode found: " + path,
        _ => "OpenCode not found – rules are improved in OpenCode.",
    };

    /// <summary>Where the manager looked and how to fix it; only while OpenCode is missing.</summary>
    public string OpenCodeHint => _info is { OpenCodeFound: false }
        ? "Looked at " + AssistantService.SearchedPlaces + ". Install OpenCode Desktop (link below) and press Check again; "
            + "an installation without admin rights is found as well. If it is still missing, put opencode.exe on the PATH or enter its path below."
        : "";

    public bool OpenCodeMissing => _info is { OpenCodeFound: false };

    /// <summary>"YADE skills installed (&lt;n&gt;)" or "YADE skills missing in &lt;folder&gt; – reinstall YADE."</summary>
    public string SkillsText => _info switch
    {
        null => "",
        { YadeSkills: > 0 } info => string.Create(CultureInfo.InvariantCulture, $"YADE skills installed ({info.YadeSkills})"),
        _ => "YADE skills missing in " + _info.SkillsFolder + " – reinstall YADE.",
    };

    public bool SkillsMissing => _info is { YadeSkills: 0 };

    /// <summary>Found both, something missing, or still looking.</summary>
    public StepState State => _info is null ? StepState.Unknown : OpenCodeMissing || SkillsMissing ? StepState.Missing : StepState.Done;

    /// <summary>The state in a few words.</summary>
    public string StateText => _info switch
    {
        null => OpenCodeText,
        { OpenCodeFound: false } => "OpenCode not found",
        { YadeSkills: 0 } => "YADE skills missing",
        _ => "OpenCode and the YADE skills found",
    };

    public RelayCommand DownloadCommand { get; }

    /// <summary>Path of OpenCode when the search finds nothing (owner test 19.12.2026): <c>OpenCode.exe</c> of OpenCode
    /// Desktop or <c>opencode.exe</c> of the command line. Stored in the manager's settings.</summary>
    public string OwnPath
    {
        get => _ownPath;
        set => Set(ref _ownPath, value ?? "");
    }

    /// <summary>"File not found: …", or empty.</summary>
    public string? PathProblem
    {
        get => _pathProblem;
        private set => Set(ref _pathProblem, value);
    }

    public RelayCommand SetPathCommand { get; }

    public RelayCommand ClearPathCommand { get; }

    public RelayCommand RefreshCommand { get; }

    /// <summary>The ways to open OpenCode, in the order of the drop-down.</summary>
    public static IReadOnlyList<OpenCodeWayOption> Ways { get; } =
    [
        new(OpenCodeWay.Automatic, "Automatic"),
        new(OpenCodeWay.Desktop, "OpenCode Desktop, new session with the prompt"),
        new(OpenCodeWay.DesktopFolder, "OpenCode Desktop, only the folder (older versions)"),
        new(OpenCodeWay.Program, "Program at the path below, or opencode on the PATH"),
    ];

    public OpenCodeWayOption? Way
    {
        get => Ways.First(w => w.Way == _context.Settings.OpenCodeWay);
        set
        {
            if (value is not null && value.Way != _context.Settings.OpenCodeWay)
            {
                _context.Settings = _context.Settings with { OpenCodeWay = value.Way };
                _context.Log.Info("opencode", "open with: " + value.Way);
                OnPropertyChanged();
            }
        }
    }

    /// <summary>"Open OpenCode": opens it as the rules page does, with <see cref="TryPrompt"/>.</summary>
    public AsyncCommand TryCommand { get; }

    public string? TryMessage
    {
        get => _tryMessage;
        private set => Set(ref _tryMessage, value);
    }

    /// <summary>The variables set here, with the value they have in Windows now.</summary>
    public ObservableCollection<OpenCodeVariable> Variables { get; } = [];

    public string VariableName
    {
        get => _variableName;
        set => Set(ref _variableName, value ?? "");
    }

    public string VariableValue
    {
        get => _variableValue;
        set => Set(ref _variableValue, value ?? "");
    }

    /// <summary>Why a variable was not set, or that OpenCode must be started again.</summary>
    public string? VariableMessage
    {
        get => _variableMessage;
        private set => Set(ref _variableMessage, value);
    }

    public RelayCommand SetVariableCommand { get; }

    public RelayCommand RemoveVariableCommand { get; }

    private string TryFolder() =>
        _folder() is { } folder && Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private void SetVariable()
    {
        var name = VariableName.Trim();
        if (UserVariables.Problem(name, VariableValue) is { } problem)
        {
            VariableMessage = problem;
            return;
        }

        var names = _context.Settings.OpenCodeVariables ?? [];
        var known = names.Contains(name, StringComparer.OrdinalIgnoreCase);
        if (!known && _context.UserVariables.Read(name) is not null
            && !_context.Shell.Confirm($"{name} is already set for your Windows user, not by YADE. Replace its value?"))
        {
            return;
        }

        if (Change(() => _context.UserVariables.Set(name, VariableValue)))
        {
            _context.Settings = _context.Settings with { OpenCodeVariables = known ? names : [.. names, name] };
            _context.Log.Info("opencode", "variable set: " + name);
            VariableMessage = $"{name} is set. Close OpenCode completely and open it again.";
            VariableName = "";
            VariableValue = "";
            ShowVariables();
        }
    }

    private void RemoveVariable(string name)
    {
        if (_context.Shell.Confirm($"Remove {name} from the variables of your Windows user?") && Change(() => _context.UserVariables.Remove(name)))
        {
            _context.Settings = _context.Settings with { OpenCodeVariables = [.. (_context.Settings.OpenCodeVariables ?? []).Where(n => n != name)] };
            _context.Log.Info("opencode", "variable removed: " + name);
            VariableMessage = $"{name} is removed. Close OpenCode completely and open it again.";
            ShowVariables();
        }
    }

    /// <summary>Windows may refuse the change (group policy); the message says so and nothing is remembered.</summary>
    private bool Change(Action change)
    {
        try
        {
            change();
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or IOException)
        {
            _context.Log.Warning("opencode", "variable not changed", ex);
            VariableMessage = "Windows did not accept the change: " + ex.Message;
            return false;
        }
    }

    private void ShowVariables() => InPlace.Update(Variables,
        [.. (_context.Settings.OpenCodeVariables ?? []).Select(n => new OpenCodeVariable(n, _context.UserVariables.Read(n) ?? "(removed in Windows)"))]);

    private void SetPath()
    {
        var path = OwnPath.Trim().Trim('"');
        if (!File.Exists(path))
        {
            PathProblem = "File not found: " + path;
            return;
        }

        PathProblem = null;
        _context.Settings = _context.Settings with { OpenCodePath = path };
        _context.Log.Info("opencode", "own path set: " + path);
        ClearPathCommand.Refresh();
        Refresh();
    }

    private void ClearPath()
    {
        _context.Settings = _context.Settings with { OpenCodePath = null };
        OwnPath = "";
        PathProblem = null;
        ClearPathCommand.Refresh();
        Refresh();
    }

    /// <summary>Looks for OpenCode and the skills in the background (registry and folders).</summary>
    public void Refresh() => Loading = LoadLatest("Looking for OpenCode …", _context.Assistant.Detect, Apply);

    private void Apply(AssistantInfo info)
    {
        _info = info;
        OnPropertyChanged(nameof(OpenCodeText));
        OnPropertyChanged(nameof(OpenCodeMissing));
        OnPropertyChanged(nameof(OpenCodeHint));
        OnPropertyChanged(nameof(SkillsText));
        OnPropertyChanged(nameof(SkillsMissing));
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(State));
    }
}

/// <summary>An entry of "Open with".</summary>
public sealed record OpenCodeWayOption(OpenCodeWay Way, string Text);

/// <summary>A variable the manager set for OpenCode.</summary>
public sealed record OpenCodeVariable(string Name, string Value);
