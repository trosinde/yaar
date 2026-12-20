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

    /// <summary>Reporting › Quality report ("Open reporting" on To do, change add-todo-report-tiles).</summary>
    void OpenQualityReport();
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

    /// <summary>The observe rules by id with how ready they are for released (change show-ready-for-released), on a background
    /// thread. Empty when the reviews cannot be read: the hint is missing then, nothing else.</summary>
    public IReadOnlyDictionary<string, EffectivenessRow> Readiness()
    {
        try
        {
            return Directory.Exists(Project.Rules) ? ReportingService.Observed(Workflow, Project) : new Dictionary<string, EffectivenessRow>();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException or UnauthorizedAccessException or HttpRequestException or TaskCanceledException)
        {
            context.Log.Warning("rules", "readiness for released not readable", ex);
            return new Dictionary<string, EffectivenessRow>();
        }
    }

    /// <summary>The numbers on To do (change add-todo-report-tiles), on a background thread; null when the saved reviews
    /// cannot be read.</summary>
    public ReviewPulse? Pulse()
    {
        try
        {
            return ReportingService.Pulse(Workflow, Project, DateTimeOffset.Now);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException or UnauthorizedAccessException)
        {
            context.Log.Warning("review", "numbers of To do not readable", ex);
            return null;
        }
    }

    /// <summary>Hands the readiness to the rows of a table; without an observe rule nothing is read.</summary>
    internal async Task JudgeAsync(IReadOnlyList<RuleRowViewModel> rows)
    {
        if (!rows.Any(r => r.Row.Action == RuleAction.ReleaseReleased))
        {
            return;
        }

        var ready = await Task.Run(Readiness).ConfigureAwait(true);
        foreach (var row in rows)
        {
            row.Readiness = ready.GetValueOrDefault(row.Row.Id);
        }
    }

    private bool _publishing;
    private bool _publishAgain;

    /// <summary>Brings new feedback files (change explain-false-positives) to the rule branch as a job, like gym results:
    /// one pull request that completes by itself. Feedback that comes while it runs goes with the next one.
    /// <paramref name="say"/> gets what happened. Called on the UI thread.</summary>
    public async Task PublishFeedbackAsync(Action<string> say)
    {
        ArgumentNullException.ThrowIfNull(say);
        if (_publishing)
        {
            _publishAgain = true;
            return;
        }

        _publishing = true;
        try
        {
            do
            {
                _publishAgain = false;
                var outcome = await context.Jobs.Run("Publish review feedback", (step, token) =>
                {
                    step.Report("publishing the test cases …");
                    var files = context.Publish.FeedbackFiles(Project.Rules);
                    var removed = context.Publish.DeletedFeedbackFiles(Project.Rules);
                    var count = files.Count + removed.Count;
                    return context.Publish.Publish(Project, files, removed, "yade review feedback: " + (count == 1 ? "1 test case" : count + " test cases"),
                        "Test cases from reviews, with the reason why a finding was wrong. Opened by YADE; completes by itself.", cancel: token);
                }, canStop: true);
                var text = outcome.Describe("Test case", "Test cases");
                context.Log.Info("triage", $"{Project.Name}: {text}");
                say(text);
            }
            while (_publishAgain);
        }
        catch (OperationCanceledException)
        {
            say("Test cases stay local: stopped. They go with the next one.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or HttpRequestException or ArgumentException or UnauthorizedAccessException)
        {
            say("Test cases stay local: " + ex.Message);
        }
        finally
        {
            _publishing = false;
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
