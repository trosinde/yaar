using System.Collections.ObjectModel;
using Yade.Application;
using Yade.Core;
using Yade.Core.Gym;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>A level of <c>yade.json</c> as the release panel offers it.</summary>
public sealed record LevelChoice(string Id, string Label)
{
    public string Text => $"{Id} {Label}";
}

/// <summary>The release panel (requirement "Release from the manager", design D4): level and severity proposal, release
/// with the checks of <c>yade gym release</c> as a local commit, push on request.</summary>
public sealed class ReleaseViewModel : ObservableObject
{
    public static readonly IReadOnlyList<string> SeverityNames = ["critical", "major", "minor"];

    private readonly ManagerContext _context;
    private readonly Project _project;
    private readonly RuleDetail _detail;
    private LevelChoice? _level;
    private string _severity;
    private string? _reason;
    private bool _push;
    private string? _problem;
    private string? _result;

    public ReleaseViewModel(ManagerContext context, Project project, RuleDetail detail, RuleStatus target)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(detail);
        _context = context;
        _project = project;
        _detail = detail;
        Target = target;
        foreach (var level in detail.Levels)
        {
            Levels.Add(new LevelChoice(level.Id, level.Label));
        }

        _level = Levels.FirstOrDefault(l => l.Id == detail.Rule.Level);
        _severity = GymClassify.Name(detail.Rule.Severity);
        ProposeCommand = new AsyncCommand(ProposeAsync, () => Model is not null);
        ReleaseCommand = new AsyncCommand(ReleaseAsync, () => Model is not null && _level is not null);
        CancelCommand = new RelayCommand(() => Cancelled?.Invoke(this, EventArgs.Empty));
        ProposeCommand.Failed += (_, ex) => Problem = ex.Message;
        ReleaseCommand.Failed += (_, ex) => Problem = ex.Message;
    }

    /// <summary>Whether a model can be called; what needs one is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    public RuleStatus Target { get; }

    public string Title => $"Release {_detail.Rule.Id} as {ProjectService.StatusName(Target)}";

    /// <summary>The model of the last passing measurement; null when none passed.</summary>
    public string? Model => _detail.Row.Model;

    /// <summary>What the release does, or why it cannot.</summary>
    public string Summary => Model is null
        ? "No model passed gate 1 in the last measurement: measure first."
        : $"The release keeps {Model} and writes status {ProjectService.StatusName(Target)} as a local commit in the rule repository. "
          + (Target == RuleStatus.Released
              ? "From then on the rule runs in the pipeline and may post by itself for authors on Allow."
              : "Findings are shown in reviews, never posted by themselves.");

    public ObservableCollection<LevelChoice> Levels { get; } = [];

    public LevelChoice? Level
    {
        get => _level;
        set
        {
            Set(ref _level, value);
            ReleaseCommand.Refresh();
        }
    }

    public string Severity
    {
        get => _severity;
        set => Set(ref _severity, SeverityNames.Contains(value) ? value : _severity);
    }

    /// <summary>"Proposed L3 critical: …" after the proposal.</summary>
    public string? Reason
    {
        get => _reason;
        private set => Set(ref _reason, value);
    }

    public bool PushAfterwards
    {
        get => _push;
        set => Set(ref _push, value);
    }

    public string? Problem
    {
        get => _problem;
        private set => Set(ref _problem, value);
    }

    /// <summary>What was released (and pushed).</summary>
    public string? Result
    {
        get => _result;
        private set => Set(ref _result, value);
    }

    public AsyncCommand ProposeCommand { get; }

    public AsyncCommand ReleaseCommand { get; }

    public RelayCommand CancelCommand { get; }

    public event EventHandler? Released;

    public event EventHandler? Cancelled;

    private async Task ProposeAsync()
    {
        Problem = null;
        var root = _project.Rules;
        var id = _detail.Rule.Id;
        var model = Model;
        var proposal = await _context.Jobs.Run("Propose level and severity of " + id, (_, _) => _context.Gym.Classify(root, id, model, null));
        var classification = proposal.Proposal;
        Level = Levels.FirstOrDefault(l => l.Id == classification.Level) ?? Level;
        Severity = GymClassify.Name(classification.Severity);
        Reason = $"Proposed {classification.Level} {GymClassify.Name(classification.Severity)}: {classification.Reason}"
            + (classification.Similar.Count == 0 ? "" : " Similar: " + string.Join(", ",
                classification.Similar.Select(r => $"{r.Id} ({r.Level} {GymClassify.Name(r.Severity)})")) + ".");
    }

    private async Task ReleaseAsync()
    {
        Problem = null;
        var root = _project.Rules;
        var id = _detail.Rule.Id;
        var (model, level, severity, target, push, project) = (Model, _level!.Id, Parse(_severity), Target, _push, _project);
        if (target == RuleStatus.Released && _detail.Rule.Status == RuleStatus.Observe && await NotReadyAsync(project, id) is { } reason
            && !_context.Shell.Confirm($"{id} is not ready yet ({reason}) – release anyway?"))
        {
            Result = "Not released.";
            return;
        }

        var text = await _context.Jobs.Run($"Release {id} as {ProjectService.StatusName(target)}", (step, token) =>
        {
            if (!push)
            {
                step.Report("committing …");
                var committed = _context.Gym.Release(root, id, target, model, level, severity, commit: true);
                _context.Log.Info("release", $"{id}: {committed.Message}");
                return committed.Message;
            }

            // Through a pull request into the rule branch instead of a local commit (change add-direct-push).
            step.Report("changing the rule …");
            var outcome = _context.Gym.Release(root, id, target, model, level, severity, commit: false);
            _context.Log.Info("release", $"{id}: {outcome.Message}");
            step.Report("publishing …");
            var files = outcome.ResultFile.Length == 0 ? new[] { outcome.RuleFile } : new[] { outcome.RuleFile, outcome.ResultFile };
            var published = _context.Publish.Publish(project, files, outcome.Message, "Release by YADE; completes by itself.", cancel: token);
            _context.Log.Info("release", $"{project.Name}: {published.Text}");
            return outcome.Message + ". " + published.Text;
        });
        Result = text;
        Released?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Why the rule is not "ready for released" (change add-manager-reporting), or null when it is or when it
    /// cannot be told. A hint only: the user may release anyway.</summary>
    private async Task<string?> NotReadyAsync(Project project, string id)
    {
        try
        {
            var reporting = _context.Reporting;
            var row = await Task.Run(() => reporting.Row(project, id)).ConfigureAwait(true);
            return row is { Ready: false } ? string.Join("; ", row.Readiness.Take(2).Where(c => !c.Met).Select(c => c.Text)) : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException)
        {
            _context.Log.Warning("release", "readiness not read", ex);
            return null;
        }
    }

    private static Yade.Core.Severity Parse(string name) => name switch
    {
        "critical" => Yade.Core.Severity.Critical,
        "major" => Yade.Core.Severity.Major,
        _ => Yade.Core.Severity.Minor,
    };
}
