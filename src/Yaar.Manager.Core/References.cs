using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>Where the id of a rule and the number of a pull request lead, the same on every page (change add-reference-links, decision 134):
/// a rule to Train, a pull request to its review in YAAR, one without a review to the browser. The two link controls ask here; what is not
/// known yet is read in the background, and <see cref="Changed"/> tells the links.</summary>
public sealed class References
{
    private readonly Lock _gate = new();
    private readonly ManagerContext _context;
    private readonly Func<Project?> _project;
    private readonly Func<ReviewSession?> _session;
    private readonly Dictionary<int, bool> _reviewed = [];
    private readonly HashSet<int> _wanted = [];
    private readonly HashSet<int> _fresh = [];
    private HashSet<string>? _rules;
    private bool _rulesFresh;
    private bool _rulesWanted;
    private bool _reading;

    public References(ManagerContext context, Func<Project?> project, Func<ReviewSession?> session, ITrainNavigator train, IReviewNavigator review)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentNullException.ThrowIfNull(review);
        _context = context;
        _project = project;
        _session = session;
        OpenRuleCommand = new RelayCommand(r => train.OpenRule((string)r!), r => r is string id && IsRule(id));
        OpenPullRequestCommand = new RelayCommand(p =>
        {
            var id = (int)p!;
            if (IsReviewed(id))
            {
                review.OpenQueue([id]);
            }
            else
            {
                _context.Shell.OpenUrl(_session()!.Workflow.Url(id));
            }
        }, p => p is int && _session() is not null);
    }

    /// <summary>Something was read or may be different now: links on the page look again.</summary>
    public event EventHandler? Changed;

    /// <summary>Opens a rule; the parameter is its id.</summary>
    public RelayCommand OpenRuleCommand { get; }

    /// <summary>Opens a pull request; the parameter is its number.</summary>
    public RelayCommand OpenPullRequestCommand { get; }

    /// <summary>The newest reading; tests await it.</summary>
    public Task Reading { get; private set; } = Task.CompletedTask;

    /// <summary>False for a rule that is not in the rule folder any more (an old report, a new name); true until it is read.</summary>
    public bool IsRule(string id)
    {
        lock (_gate)
        {
            if (_rules?.Contains(id) == true)
            {
                return true;
            }

            if (_rulesFresh)
            {
                return false;
            }

            _rulesWanted = true;
        }

        Read();
        return true;
    }

    /// <summary>True only for a rule that is there for sure; asks for the rules when they were not read yet.</summary>
    public bool IsKnownRule(string id)
    {
        lock (_gate)
        {
            if (_rules is not null)
            {
                return _rules.Contains(id);
            }
        }

        IsRule(id);
        return false;
    }

    /// <summary>False for a pull request without a saved review, whose link leaves YAAR; true until it is read.</summary>
    public bool IsReviewed(int pullRequest)
    {
        bool known;
        lock (_gate)
        {
            known = !_reviewed.TryGetValue(pullRequest, out var saved) || saved;
            if (_fresh.Contains(pullRequest))
            {
                return known;
            }

            _wanted.Add(pullRequest);
        }

        Read();
        return known;
    }

    /// <summary>"Findings of #42" or "Open #42 in the browser".</summary>
    public string PullRequestToolTip(int pullRequest) => IsReviewed(pullRequest)
        ? string.Create(CultureInfo.InvariantCulture, $"Findings of #{pullRequest}")
        : string.Create(CultureInfo.InvariantCulture, $"Not reviewed: opens #{pullRequest} in the browser");

    public string RuleToolTip(string id) => IsRule(id) ? "Open rule " + id : "Not in the rule folder any more";

    /// <summary>Another page is shown or a job ended: a review or a rule may be new.</summary>
    public void Refresh()
    {
        lock (_gate)
        {
            _fresh.Clear();
            _rulesFresh = false;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Another project: nothing known counts any more.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _reviewed.Clear();
            _rules = null;
        }

        Refresh();
    }

    private void Read()
    {
        lock (_gate)
        {
            if (_reading)
            {
                return;
            }

            _reading = true;
            Reading = ReadAsync();
        }
    }

    private async Task ReadAsync()
    {
        // Links ask one by one while a page is drawn; all of them are one reading.
        await Task.Yield();
        while (true)
        {
            int[] wanted;
            bool rules;
            var project = _project();
            lock (_gate)
            {
                wanted = [.. _wanted];
                rules = _rulesWanted;
                _wanted.Clear();
                _rulesWanted = false;
                if (wanted.Length == 0 && !rules)
                {
                    _reading = false;
                    break;
                }
            }

            var session = wanted.Length > 0 ? _session() : null;
            var (ids, reviewed) = await Task.Run(() => (rules && project is not null ? RuleIds(project) : null, Reviewed(session, wanted))).ConfigureAwait(true);
            lock (_gate)
            {
                if (!Equals(project, _project()))
                {
                    continue; // the answer is about the project before
                }

                if (rules)
                {
                    _rules = ids ?? _rules;
                    _rulesFresh = ids is not null;
                }

                foreach (var (id, known) in reviewed)
                {
                    _reviewed[id] = known;
                }

                _fresh.UnionWith(wanted);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private HashSet<string>? RuleIds(Project project)
    {
        try
        {
            return [.. ProjectService.Overview(project.Rules, activeOnly: false).Rows.Select(r => r.Id)];
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException or UnauthorizedAccessException)
        {
            _context.Log.Warning("navigation", "rules not readable, their ids stay links", ex);
            return null;
        }
    }

    private Dictionary<int, bool> Reviewed(ReviewSession? session, IReadOnlyList<int> pullRequests)
    {
        try
        {
            return session is null ? [] : pullRequests.ToDictionary(p => p, p => session.Workflow.SavedReview(p) is not null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException or UnauthorizedAccessException or HttpRequestException)
        {
            _context.Log.Warning("navigation", "reviews not readable, their numbers lead to the findings", ex);
            return [];
        }
    }
}

/// <summary>A piece of a line that YAAR wrote: plain, or the id of a rule or pull request with its link.</summary>
public sealed record TextPiece(string Text, string? RuleId = null, int? PullRequest = null);

/// <summary>Finds the ids in lines YAAR wrote itself ("✓ Clean: #43 …", "○ Rules without a hit: DEMO-003 …"). Only ids that are known count, so
/// a number of a work item in a title stays text.</summary>
public static partial class ReferenceText
{
    public static IReadOnlyList<TextPiece> Split(string text, IReadOnlySet<int> pullRequests, Func<string, bool> isRule)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(pullRequests);
        ArgumentNullException.ThrowIfNull(isRule);
        var pieces = new List<TextPiece>();
        var start = 0;
        foreach (System.Text.RegularExpressions.Match match in Id().Matches(text))
        {
            var number = match.Groups["pr"] is { Success: true } pr && int.TryParse(pr.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && pullRequests.Contains(n) ? n : (int?)null;
            var rule = match.Groups["rule"] is { Success: true } r && isRule(r.Value) ? r.Value : null;
            if (number is null && rule is null)
            {
                continue;
            }

            if (match.Index > start)
            {
                pieces.Add(new TextPiece(text[start..match.Index]));
            }

            pieces.Add(new TextPiece(match.Value, rule, number));
            start = match.Index + match.Length;
        }

        if (start < text.Length)
        {
            pieces.Add(new TextPiece(text[start..]));
        }

        return pieces;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"(?<!\w)#(?<pr>\d+)(?!\w)|(?<![\w-])(?<rule>[A-Za-z]\w*(?:-\w+)+)(?![\w-])")]
    private static partial System.Text.RegularExpressions.Regex Id();
}
