using System.Globalization;
using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>"Settings › Assistant" and the hint after the first project (requirement "OpenCode check"). The manager
/// only opens the download page; it installs nothing itself.</summary>
public sealed class AssistantViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private AssistantInfo? _info;

    public AssistantViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        DownloadCommand = new RelayCommand(() => _context.Shell.OpenUrl(AssistantService.DownloadUrl));
        RefreshCommand = new RelayCommand(Refresh);
        Refresh();
    }

    /// <summary>"OpenCode Desktop found", "OpenCode found: &lt;path&gt;" or "OpenCode not found – rules are improved in
    /// OpenCode."</summary>
    public string OpenCodeText => _info switch
    {
        null => "Looking for OpenCode …",
        { OpenCodeDesktop: true } => "OpenCode Desktop found",
        { OpenCodeOnPath: { } path } => "OpenCode found: " + path,
        _ => "OpenCode not found – rules are improved in OpenCode.",
    };

    public bool OpenCodeMissing => _info is { OpenCodeFound: false };

    /// <summary>"YADE skills installed (&lt;n&gt;)" or "YADE skills missing in &lt;folder&gt; – reinstall YADE."</summary>
    public string SkillsText => _info switch
    {
        null => "",
        { YadeSkills: > 0 } info => string.Create(CultureInfo.InvariantCulture, $"YADE skills installed ({info.YadeSkills})"),
        _ => "YADE skills missing in " + _info.SkillsFolder + " – reinstall YADE.",
    };

    public bool SkillsMissing => _info is { YadeSkills: 0 };

    public RelayCommand DownloadCommand { get; }

    public RelayCommand RefreshCommand { get; }

    /// <summary>Looks for OpenCode and the skills in the background (registry and folders).</summary>
    public void Refresh() => Loading = LoadLatest("Looking for OpenCode …", _context.Assistant.Detect, Apply);

    private void Apply(AssistantInfo info)
    {
        _info = info;
        OnPropertyChanged(nameof(OpenCodeText));
        OnPropertyChanged(nameof(OpenCodeMissing));
        OnPropertyChanged(nameof(SkillsText));
        OnPropertyChanged(nameof(SkillsMissing));
    }
}
