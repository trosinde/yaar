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

/// <summary>The tray menu (requirement "Tray menu"): status header, one line per project, "Open manager", "Start with
/// Windows", "Exit".</summary>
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
    }
}
