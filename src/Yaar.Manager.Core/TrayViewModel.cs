using System.Collections.ObjectModel;
using Yaar.Core;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>"Start with Windows": one value under HKCU\…\Run.</summary>
public interface IAutostart
{
    bool IsEnabled { get; }

    void SetEnabled(bool enabled);
}

/// <summary>A project line of the tray menu: name and target branch.</summary>
public sealed record TrayProject(string Name, string Hint);

/// <summary>The tray menu (requirement "Tray menu"): status header, one line per project, "Open manager", "Go through
/// findings (N)", "Run review now", "Run automation now", "Pause automation" / "Resume automation", "Start with Windows",
/// "Exit" (change polish-tray-menu adds the two review lines of the concept).</summary>
public sealed class TrayViewModel : ObservableObject
{
    public const string AppName = "YAAR Manager";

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

    /// <summary>"Go through findings (7)" – the findings of the current project waiting for a decision.</summary>
    public string FindingsLabel => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Go through findings ({_main.WaitingFindings})");

    /// <summary>"Go through findings" needs a waiting finding.</summary>
    public bool CanGoThrough => _main.WaitingFindings > 0;

    /// <summary>"Run review now" needs a project and model access (decision 87).</summary>
    public bool CanRunReview => _main.Picker.Current is not null && _main.Access.IsAvailable;

    /// <summary>Opens the finding queue of the current project.</summary>
    public void GoThroughFindings() => _main.GoThroughFindings();

    /// <summary>Opens "Run review" and starts it with the last filters, as on To do.</summary>
    public void RunReviewNow() => _main.OpenRunReview(null, start: true);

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
        OnPropertyChanged(nameof(FindingsLabel));
        OnPropertyChanged(nameof(CanGoThrough));
        OnPropertyChanged(nameof(CanRunReview));
    }
}
