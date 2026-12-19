using System.Collections.ObjectModel;
using System.Globalization;
using Yade.Application;
using Yade.Core;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>The project form of the setup assistant ("First project") and of Settings › Projects: the same checks as
/// <c>yade projects add|edit</c>, saved only on "Save".</summary>
public sealed class ProjectFormViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private readonly Project? _existing;
    private string _name;
    private string _repository;
    private string? _targetBranch;
    private string _rulesRepository;
    private string? _ruleBranch;
    private string _folder;
    private string? _repositoryCheck;
    private string? _rulesCheck;
    private string? _result;
    private string? _problem;

    public ProjectFormViewModel(ManagerContext context, Project? existing = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _existing = existing;
        _name = existing?.Name ?? "";
        _repository = existing?.Repository ?? "";
        _targetBranch = existing?.Branch;
        _rulesRepository = existing?.RulesRepository ?? "";
        _ruleBranch = existing?.RulesBranch;
        _folder = existing?.Rules ?? "";
        if (_targetBranch is not null)
        {
            Branches.Add(_targetBranch);
        }

        if (_ruleBranch is not null)
        {
            RuleBranches.Add(_ruleBranch);
        }

        RepositorySettings = existing is not null && Directory.Exists(existing.Rules) ? new RepositorySettingsViewModel(context, existing.Rules) : null;
        CheckRepositoryCommand = new AsyncCommand(CheckRepositoryAsync, () => Repository.Length > 0);
        CheckRulesCommand = new AsyncCommand(CheckRulesAsync, () => RulesRepository.Length > 0);
        SaveCommand = new AsyncCommand(SaveAsync, CanSave);
        foreach (var command in new[] { CheckRepositoryCommand, CheckRulesCommand, SaveCommand })
        {
            command.Failed += (_, ex) => Problem = ex.Message; // the job registry logged it
        }
    }

    public bool IsEdit => _existing is not null;

    /// <summary>Everything of <c>yade.json</c> in the rule folder, when an existing project is edited.</summary>
    public RepositorySettingsViewModel? RepositorySettings { get; }

    public string Title => IsEdit ? $"Edit project '{_existing!.Name}'" : "New project";

    public string Name
    {
        get => _name;
        set
        {
            if (Set(ref _name, value?.Trim() ?? "") && !IsEdit && _rulesRepository.Length > 0)
            {
                Folder = Path.Join(ProjectService.DefaultRulesRoot, _name);
            }

            SaveCommand.Refresh();
        }
    }

    public string Repository
    {
        get => _repository;
        set
        {
            Set(ref _repository, value?.Trim() ?? "");
            CheckRepositoryCommand.Refresh();
            SaveCommand.Refresh();
        }
    }

    public ObservableCollection<string> Branches { get; } = [];

    /// <summary>Only pull requests into this branch are reviewed.</summary>
    public string? TargetBranch
    {
        get => _targetBranch;
        set => Set(ref _targetBranch, value);
    }

    /// <summary>Git URL of the rule repository; empty for a local folder.</summary>
    public string RulesRepository
    {
        get => _rulesRepository;
        set
        {
            Set(ref _rulesRepository, value?.Trim() ?? "");
            if (!IsEdit && _rulesRepository.Length > 0 && _folder.Length == 0 && _name.Length > 0)
            {
                Folder = Path.Join(ProjectService.DefaultRulesRoot, _name);
            }

            CheckRulesCommand.Refresh();
            SaveCommand.Refresh();
        }
    }

    public ObservableCollection<string> RuleBranches { get; } = [];

    public string? RuleBranch
    {
        get => _ruleBranch;
        set => Set(ref _ruleBranch, value);
    }

    /// <summary>Working folder of the cloned rules, or the local rule folder.</summary>
    public string Folder
    {
        get => _folder;
        set
        {
            Set(ref _folder, value?.Trim() ?? "");
            SaveCommand.Refresh();
        }
    }

    public string? RepositoryCheck
    {
        get => _repositoryCheck;
        private set => Set(ref _repositoryCheck, value);
    }

    public string? RulesCheck
    {
        get => _rulesCheck;
        private set => Set(ref _rulesCheck, value);
    }

    /// <summary>What was saved: rules found and gym models of <c>yade.json</c>.</summary>
    public string? Result
    {
        get => _result;
        private set => Set(ref _result, value);
    }

    public string? Problem
    {
        get => _problem;
        private set => Set(ref _problem, value);
    }

    public AsyncCommand CheckRepositoryCommand { get; }

    public AsyncCommand CheckRulesCommand { get; }

    public AsyncCommand SaveCommand { get; }

    public event EventHandler<Project>? Saved;

    private bool CanSave() => Name.Length > 0 && Repository.Length > 0 && (RulesRepository.Length > 0 || Folder.Length > 0);

    private async Task CheckRepositoryAsync()
    {
        Problem = null;
        var url = Repository;
        var check = await _context.Jobs.Run("Check code repository", (_, _) => _context.Projects.CheckCodeRepository(url));
        Branches.Clear();
        foreach (var branch in check.Branches)
        {
            Branches.Add(branch);
        }

        TargetBranch ??= check.DefaultBranch;
        var pulls = check.OpenPullRequests is { } open
            ? string.Create(CultureInfo.InvariantCulture, $", {open} open pull requests")
            : "; open pull requests not readable: " + check.PullRequestProblem;
        RepositoryCheck = $"ok ({check.SignIn}), default branch {check.DefaultBranch ?? "none"}{pulls}";
    }

    private async Task CheckRulesAsync()
    {
        Problem = null;
        var url = RulesRepository;
        var check = await _context.Jobs.Run("Check rule repository", (_, _) => _context.Projects.CheckRulesRepository(url));
        RuleBranches.Clear();
        foreach (var branch in check.Branches)
        {
            RuleBranches.Add(branch);
        }

        RuleBranch ??= check.DefaultBranch ?? "main";
        RulesCheck = "ok, branches: " + string.Join(", ", check.Branches);
    }

    private async Task SaveAsync()
    {
        Problem = null;
        var name = Name;
        var request = new ProjectRequest(
            name, Repository, TargetBranch, Folder.Length > 0 ? Folder : null,
            RulesRepository.Length > 0 ? RulesRepository : null, RuleBranch, ProjectService.DefaultRulesRoot);
        var file = _context.ProjectsFile;
        var existing = _existing;
        var saved = await _context.Jobs.Run("Save project " + name, (_, _) => existing is null ? _context.Projects.Add(file, request) : _context.Projects.Replace(file, request, existing));
        var check = ProjectService.CheckRules(saved.Rules);
        var details = ProjectService.Details(file, saved.Name);
        Result = string.Create(CultureInfo.InvariantCulture,
            $"Saved. {check.Rules} rules: {check.Released} released, {check.Observe} observe, {check.Draft} draft; {check.Errors} errors. Gym models: {(details.GymModels.Count == 0 ? "none" : string.Join(", ", details.GymModels))}");
        _context.Log.Info("projects", $"project '{saved.Name}' saved: {saved.Repository} → {saved.Branch ?? "default branch"}, rules {saved.Rules} on {saved.RulesBranch ?? "local folder"}");
        Saved?.Invoke(this, saved);
    }
}
