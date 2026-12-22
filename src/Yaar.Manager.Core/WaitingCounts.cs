using Yaar.Application;

namespace Yaar.Manager.Core;

/// <summary>The numbers of the navigation for the current project (change change-navigation-areas, design D3). Every page
/// that reads pull requests or rules hands in what it read, so the numbers cost no extra request. Used on the UI thread.</summary>
public sealed class WaitingCounts
{
    private string? _project;
    private IReadOnlyList<RuleRow> _ruleRows = [];
    private bool _canTrain = true;

    /// <summary>False without model access: only next steps that are shown wait (decision 87).</summary>
    public bool CanTrain
    {
        get => _canTrain;
        set
        {
            if (_canTrain != value)
            {
                _canTrain = value;
                CountRules();
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Raised when a number changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Findings waiting for a decision.</summary>
    public int Findings { get; private set; }

    /// <summary>Rules waiting for their next step.</summary>
    public int WaitingRules { get; private set; }

    /// <summary>Open pull requests into the target branch.</summary>
    public int PullRequests { get; private set; }

    /// <summary>All rules of the project.</summary>
    public int Rules { get; private set; }

    /// <summary>Open pull requests with findings waiting for a decision, for "Go through findings" in the tray.</summary>
    public IReadOnlyList<int> FindingPullRequests { get; private set; } = [];

    /// <summary>Another project: nothing is known yet.</summary>
    public void Reset(string? project)
    {
        _project = project;
        _ruleRows = [];
        FindingPullRequests = [];
        (Findings, WaitingRules, PullRequests, Rules) = (0, 0, 0, 0);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The open pull requests of a project as just read; those of another project are dropped.</summary>
    public void Take(string project, IReadOnlyList<PullRequestRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (project != _project)
        {
            return;
        }

        PullRequests = rows.Count;
        Findings = rows.Where(r => r.Waits).Sum(r => r.Undecided);
        FindingPullRequests = [.. rows.Where(r => r.Waits && r.Undecided > 0).Select(r => r.PullRequest.Id)];
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>All rules of a project as just read; those of another project are dropped.</summary>
    public void Take(string project, IReadOnlyList<RuleRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (project != _project)
        {
            return;
        }

        _ruleRows = rows;
        CountRules();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void CountRules()
    {
        Rules = _ruleRows.Count;
        WaitingRules = _ruleRows.Count(r => r.Waits && (_canTrain || !r.NeedsModel));
    }

    /// <summary>A place left its group and is decided alone (change add-finding-groups): one more.</summary>
    public void Split(string project)
    {
        if (project == _project)
        {
            Findings++;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>A finding was decided: one less until the pull requests are read again.</summary>
    public void Decided(string project)
    {
        if (project == _project && Findings > 0)
        {
            Findings--;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Reads what waits, on a background thread. Pull requests that cannot be read are null, with the reason.</summary>
    internal static (IReadOnlyList<PullRequestRow>? Rows, string? Problem) ReadPullRequests(ManagerContext context, ReviewSession session)
    {
        try
        {
            return (session.Workflow.PullRequests(), null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException or TaskCanceledException)
        {
            context.Log.Warning("review", "pull requests not readable", ex);
            return (null, "Pull requests not readable: " + ex.Message);
        }
    }

    internal static IReadOnlyList<RuleRow> ReadRules(ReviewSession session) =>
        Directory.Exists(session.Project.Rules) ? ProjectService.Overview(session.Project.Rules, activeOnly: false).Rows : [];
}
