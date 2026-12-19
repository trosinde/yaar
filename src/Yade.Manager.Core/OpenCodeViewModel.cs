using System.Globalization;
using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>"OpenCode", the last step of the setup assistant and the settings section (requirement "OpenCode check", decision
/// 71): whether OpenCode and the YADE skills are found. The settings add an own path. The manager only opens the download
/// page; it installs nothing itself.</summary>
public sealed class OpenCodeViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private AssistantInfo? _info;
    private string _ownPath;
    private string? _pathProblem;

    public OpenCodeViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        DownloadCommand = new RelayCommand(() => _context.Shell.OpenUrl(AssistantService.DownloadUrl));
        RefreshCommand = new RelayCommand(Refresh);
        _ownPath = context.Settings.OpenCodePath ?? "";
        SetPathCommand = new RelayCommand(SetPath);
        ClearPathCommand = new RelayCommand(ClearPath, () => _context.Settings.OpenCodePath is not null);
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
            + "an installation without admin rights is found as well. If it is still missing, put opencode.exe on the PATH or give its path in Settings › OpenCode."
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
