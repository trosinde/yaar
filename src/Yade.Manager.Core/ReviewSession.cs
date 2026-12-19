using Yade.Application;
using Yade.Core;

namespace Yade.Manager.Core;

/// <summary>Moves between the review pages.</summary>
public interface IReviewNavigator
{
    void OpenToDo();

    void OpenPullRequests();

    void OpenLastRun();

    /// <summary>The queue of undecided findings of these pull requests.</summary>
    void OpenQueue(IReadOnlyList<int> pullRequests);

    /// <summary>"Run review" for these pull requests (null: all open), started at once when asked.</summary>
    void OpenRunReview(IReadOnlyList<int>? pullRequests, bool start);

    /// <summary>Shows a run that is going or has ended again, with its lines and progress (owner test 19.12.2026: the run
    /// was gone after another page).</summary>
    void ShowRun(RunReviewViewModel run);
}

/// <summary>The review workflow of the current project, opened on first use and kept while the project stays; the
/// status options of a run.</summary>
public sealed class ReviewSession(ManagerContext context, Project project) : IDisposable
{
    public static readonly IReadOnlyList<string> StatusOptions = ["observe + released", "released only", "observe only"];

    private readonly object _gate = new();
    private ReviewWorkflow? _workflow;

    public Project Project { get; } = project;

    /// <summary>Connects to Azure DevOps on first use (background thread); throws when the repository is not reachable.</summary>
    public ReviewWorkflow Workflow
    {
        get
        {
            lock (_gate)
            {
                _workflow ??= new ReviewWorkflow(context.Environment, Project);
                _workflow.Parallel = (context.Settings.Automation ?? new()).Parallel;
                return _workflow;
            }
        }
    }

    /// <summary>The last category and status of this project, or all categories with observe and released.</summary>
    public ReviewFilter LastFilter =>
        context.Settings.ReviewFilters?.GetValueOrDefault(Project.Name) ?? new ReviewFilter(null, StatusOptions[0]);

    public void SaveFilter(ReviewFilter filter)
    {
        var all = new Dictionary<string, ReviewFilter>(context.Settings.ReviewFilters ?? new Dictionary<string, ReviewFilter>(), StringComparer.Ordinal)
        {
            [Project.Name] = filter,
        };
        context.Settings = context.Settings with { ReviewFilters = all };
    }

    public static ReviewSelection Selection(ReviewFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        RuleStatus? status = filter.Status switch
        {
            "released only" => RuleStatus.Released,
            "observe only" => RuleStatus.Observe,
            _ => null,
        };
        return new ReviewSelection(Category: filter.Category, Status: status);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _workflow?.Dispose();
            _workflow = null;
        }
    }
}
