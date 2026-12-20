using System.Collections.ObjectModel;
using Yaar.Application;
using Yaar.Core;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>The project picker of the navigation (requirement "Project picker"): projects of <c>projects.json</c>,
/// the current one kept in <c>manager.json</c>, and the branch check of its rule folder. The manager never switches the
/// branch itself.</summary>
public sealed class ProjectPickerViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private Project? _current;
    private string? _branchProblem;
    private string? _branchCommand;
    private string? _loadProblem;
    private bool _reloading;

    public ProjectPickerViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        CopyCommand = new RelayCommand(() => _context.Shell.CopyText(_branchCommand!), () => _branchCommand is not null);
        Reload();
    }

    public ObservableCollection<Project> Projects { get; } = [];

    public RelayCommand CopyCommand { get; }

    public Project? Current
    {
        get => _current;
        set
        {
            // While the list changes, the drop-down may choose nothing for a moment; Reload decides then.
            if (_reloading || !Set(ref _current, value))
            {
                return;
            }

            OnPropertyChanged(nameof(Details));
            CheckBranch();
            if (value is not null && value.Name != _context.Settings.LastProject)
            {
                _context.Settings = _context.Settings with { LastProject = value.Name };
            }

            CurrentChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>"app → main · rules on main".</summary>
    public string Details => _current is null
        ? "No project"
        : $"{RepositoryName(_current.Repository)} → {_current.Branch ?? "default branch"} · rules on {_current.RulesBranch ?? "local folder"}";

    /// <summary>"Rule folder is on 'x', project expects 'y': git checkout y", or null.</summary>
    public string? BranchProblem
    {
        get => _branchProblem;
        private set => Set(ref _branchProblem, value);
    }

    /// <summary>Why <c>projects.json</c> could not be read, or null.</summary>
    public string? LoadProblem
    {
        get => _loadProblem;
        private set => Set(ref _loadProblem, value);
    }

    public event EventHandler? CurrentChanged;

    /// <summary>Reads <c>projects.json</c> again (window activated, project saved) and keeps the current project when it
    /// still exists, else the last one of <c>manager.json</c>, else the first. An unchanged project raises nothing: coming
    /// back to the window must not reset the page (owner test 19.12.2026).</summary>
    public void Reload()
    {
        IReadOnlyList<Project> list;
        try
        {
            list = ProjectService.List(_context.ProjectsFile);
            LoadProblem = null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            list = [];
            LoadProblem = ex.Message;
            _context.Log.Error("projects", "projects.json not readable: " + _context.ProjectsFile, ex);
        }

        var keep = _current?.Name ?? _context.Settings.LastProject;
        _reloading = true;
        try
        {
            InPlace.Update(Projects, list);
        }
        finally
        {
            _reloading = false;
        }

        var chosen = list.FirstOrDefault(p => p.Name == keep) ?? (list.Count > 0 ? list[0] : null);
        if (chosen is not null && chosen.Equals(_current))
        {
            OnPropertyChanged(nameof(Current)); // the drop-down shows it again, should it have lost it
            CheckBranch();
            return;
        }

        Current = chosen;
    }

    /// <summary>Checks the branch of the rule folder in the background (git), so the window stays responsive.</summary>
    private void CheckBranch()
    {
        var project = _current;
        if (project is not { RulesBranch: { } expected } || !Directory.Exists(project.Rules))
        {
            _branchCommand = null;
            BranchProblem = null;
            CopyCommand.Refresh();
            return;
        }

        Loading = LoadLatest("Checking the rule branch …", () => _context.Projects.LocalRulesFolder(project.Rules), info =>
        {
            var before = _branchProblem;
            string? problem = null;
            _branchCommand = null;
            if (info.IsGitWorkTree && info.CurrentBranch is { } actual && actual != expected)
            {
                _branchCommand = "git checkout " + expected;
                problem = $"Rule folder is on '{actual}', project expects '{expected}': {_branchCommand}";
            }

            BranchProblem = problem;
            if (problem is not null && problem != before)
            {
                _context.Log.Warning("projects", $"{project.Name}: {problem}");
            }

            CopyCommand.Refresh();
        });
    }

    private static string RepositoryName(string url)
    {
        var trimmed = url.TrimEnd('/');
        var slash = trimmed.LastIndexOf('/');
        return slash < 0 ? trimmed : trimmed[(slash + 1)..];
    }
}
