using System.Collections.ObjectModel;
using Yade.Core;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>"Start with Windows": one value under HKCU\…\Run.</summary>
public interface IAutostart
{
    bool IsEnabled { get; }

    void SetEnabled(bool enabled);
}

/// <summary>A project line of the tray menu: name and target branch.</summary>
public sealed record TrayProject(string Name, string Hint);

/// <summary>The tray menu (requirement "Tray menu"): status header, one line per project, "Open manager", "Run
/// automation now", "Pause automation" / "Resume automation", "Start with Windows", "Exit".</summary>
public sealed class TrayViewModel : ObservableObject
{
    public const string AppName = "YADE Manager";

    private readonly MainViewModel _main;
    private readonly IAutostart _autostart;

    public TrayViewModel(MainViewModel main, IAutostart autostart)
    {
        ArgumentNullException.ThrowIfNull(main);
        _main = main;
        _autostart = autostart;
        _main.StatusChanged += (_, _) => Refresh();
        Refresh();
    }

    /// <summary>"Pause automation" or "Resume automation".</summary>
    public string PauseLabel => _main.Automation.Paused ? "Resume automation" : "Pause automation";

    public void TogglePause() => _main.Automation.SetPaused(!_main.Automation.Paused);

    /// <summary>"Run automation now"; nothing while paused.</summary>
    public Task RunNow() => _main.Automation.RunAsync("tray");

    public ObservableCollection<TrayProject> Projects { get; } = [];

    public ManagerState State => _main.Status.State;

    public string Status => _main.Status.Text;

    public string Tooltip => _main.Status.Tooltip;

    public bool Autostart
    {
        get => _autostart.IsEnabled;
        set
        {
            _autostart.SetEnabled(value);
            OnPropertyChanged();
        }
    }

    public void Refresh()
    {
        Projects.Clear();
        foreach (Project project in _main.Picker.Projects)
        {
            Projects.Add(new TrayProject(project.Name, "→ " + (project.Branch ?? "default branch")));
        }

        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Tooltip));
        OnPropertyChanged(nameof(Autostart));
        OnPropertyChanged(nameof(PauseLabel));
    }
}
