using System.Globalization;
using Yaar.Core;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>Where the decisions on findings are kept (change unify-finding-decisions): a file next to the review on a
/// computer, shared through the rule repository, or the database of YAAR Web. Only the place differs per client; what
/// deciding does is <see cref="FindingDecisions"/>.</summary>
public interface ITriageStore
{
    /// <summary>The decisions on a pull request, also those on older commits.</summary>
    IReadOnlyList<TriageEntry> Load(int pullRequest);

    /// <summary>Keeps a decision. <paramref name="replaced"/> is the one that counted before, null for a first decision.</summary>
    void Record(int pullRequest, TriageEntry entry, TriageEntry? replaced);
}

/// <summary>The decisions of this computer in the file next to the saved review (<see cref="TriageStore"/>), as the command
/// line uses them; the manager shares them with its next reading.</summary>
public sealed class LocalTriageStore(string reviews, string repositoryUrl) : ITriageStore
{
    public IReadOnlyList<TriageEntry> Load(int pullRequest) => TriageStore.Load(reviews, repositoryUrl, pullRequest);

    public void Record(int pullRequest, TriageEntry entry, TriageEntry? replaced) => TriageStore.Record(reviews, repositoryUrl, pullRequest, entry);
}

/// <summary>What a decision did.</summary>
/// <param name="Text">What happened, for the user: "Comment withdrawn. Skipped.".</param>
/// <param name="Before">What counted before, null when the finding was open.</param>
/// <param name="Posted">A comment went to the pull request.</param>
public sealed record DecisionOutcome(string Text, TriageState? Before, bool Posted);

/// <summary>The one workflow for decisions on findings – post, wrong, skip, change – for manager, YAAR Web and command line
/// (change unify-finding-decisions, decision 97). A finding is known by commit, rule, file and line, never by its number; a
/// comment already on the pull request is not posted again; two people who decide at the same moment act one after the other.</summary>
public sealed class FindingDecisions
{
    /// <summary>One decision at a time per pull request and process, so the second person sees what the first one did.</summary>
    private static readonly Lock[] Gates = [.. Enumerable.Range(0, 64).Select(_ => new Lock())];

    private readonly ReviewService _service;
    private readonly ITriageStore _store;
    private readonly string? _rules;
    private readonly Func<SignedInUser> _me;
    private readonly Func<WikiSettings?>? _wiki;

    /// <summary>The workflow for one repository, one store and one person.</summary>
    /// <param name="service">The repository the pull requests belong to.</param>
    /// <param name="store">Where the decisions are kept.</param>
    /// <param name="rulesRoot">The rule folder for test cases, wiki links and the line tolerance; null without one.</param>
    /// <param name="me">The person who decides.</param>
    /// <param name="wiki">The address of the rules' wiki pages for posted comments; null takes the one of <c>yaar.json</c>.</param>
    public FindingDecisions(ReviewService service, ITriageStore store, string? rulesRoot, Func<SignedInUser> me, Func<WikiSettings?>? wiki = null)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(me);
        _service = service;
        _store = store;
        _rules = rulesRoot;
        _me = me;
        _wiki = wiki;
    }

    /// <summary>The lines a decision may be off, from <c>triage.lineTolerance</c> of the rule folder.</summary>
    public static int ToleranceOf(string? rulesRoot) =>
        rulesRoot is not null && Directory.Exists(rulesRoot) ? RuleConfigFile.Load(rulesRoot).Triage.LineTolerance : TriageSettings.Default.LineTolerance;

    /// <summary>The findings of a review, each with what counts for it: the decisions of the store and YAAR comments already on
    /// the pull request. When Azure DevOps does not answer, the decisions of the store alone count.</summary>
    public IReadOnlyList<QueueItem> Items(ReviewResult review)
    {
        ArgumentNullException.ThrowIfNull(review);
        IReadOnlyList<PullRequestThread> threads = [];
        if (review.Findings.Count > 0)
        {
            try
            {
                threads = _service.Threads(review.PullRequest);
            }
            catch (Exception ex) when (NoAnswer(ex))
            {
                // Reading goes on without the comments; posting does not (see Decide).
            }
        }

        var decided = Assigned(review, threads);
        return [.. ReviewService.WikiLinks(review.Findings, _rules).Select(f => new QueueItem(review, f,
            decided.TryGetValue(f.Number, out var list) ? TriageMatch.State(list, IsMe) : null))];
    }

    /// <summary>Posts, turns into a good case, or skips, and keeps the decision with the person. The finding is looked at again
    /// first: what it says now counts, not what <paramref name="item"/> showed. Posting needs an answer of Azure DevOps about the
    /// comments that are there, so nothing is posted twice. A finding decided before gets the new decision: a posted comment is
    /// answered "Withdrawn: …" and closed, the test case of "wrong" is taken back. Changing the decision of someone else needs a
    /// <paramref name="reason"/> and that the person saw it (<see cref="QueueItem.State"/>).</summary>
    public DecisionOutcome Decide(QueueItem item, TriageDecision decision, string? reason)
    {
        ArgumentNullException.ThrowIfNull(item);
        var review = item.Review;
        var finding = item.Finding;
        var pr = review.PullRequest;
        lock (GateOf(review))
        {
            IReadOnlyList<PullRequestThread>? threads = null;
            string? problem = null;
            try
            {
                threads = _service.Threads(pr);
            }
            catch (Exception ex) when (NoAnswer(ex))
            {
                problem = ex.Message;
            }

            var before = Assigned(review, threads ?? []).TryGetValue(finding.Number, out var known) ? TriageMatch.State(known, IsMe) : null;
            if (before is not null && before.Latest.Decision == decision)
            {
                return new DecisionOutcome(decision == TriageDecision.Post
                    ? string.Create(CultureInfo.InvariantCulture, $"Already on pull request {pr}.")
                    : "Already " + before.Word + By(before) + ".", before, false);
            }

            if (before is { ByOther: true })
            {
                if (item.State is null)
                {
                    throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                        $"Finding {finding.Number} was decided meanwhile: {before.Word}{By(before)}. Look at it again before you change it."));
                }

                if (string.IsNullOrWhiteSpace(reason))
                {
                    throw new ArgumentException("A reason is needed to change a decision of " + (before.Latest.By ?? "someone else") + ".", nameof(reason));
                }
            }

            if (threads is null && (decision == TriageDecision.Post || before is { Latest.Decision: TriageDecision.Post }))
            {
                throw new InvalidOperationException("Azure DevOps did not say which comments are on the pull request, so nothing was changed: " + problem);
            }

            if (decision == TriageDecision.Wrong && finding.File is null)
            {
                // Before anything is taken back: a finding without a file cannot become a test case.
                throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                    $"finding {finding.Number} names no file; it cannot become a test case"));
            }

            var comments = TriageMatch.CommentThreads(review, finding, threads ?? [], ToleranceOf(_rules));
            var undone = before is null ? "" : Undo(item, before.Latest, comments, reason);
            string? added = null;
            var posted = false;
            string text;
            switch (decision)
            {
                case TriageDecision.Post when comments.Count > 0:
                    text = string.Create(CultureInfo.InvariantCulture, $"Already on pull request {pr}.");
                    break;
                case TriageDecision.Post:
                    _service.Post(review, [finding], _ => posted = true, _rules, _wiki?.Invoke());
                    text = string.Create(CultureInfo.InvariantCulture, $"Posted on pull request {pr}.");
                    break;
                case TriageDecision.Wrong:
                    var made = ReviewService.FalsePositive(_rules ?? throw new InvalidOperationException("a wrong finding needs the rule folder for its test case"),
                        review, finding, reason);
                    added = made.File;
                    text = $"{made.RuleId}: test case '{made.Name}' added.";
                    break;
                default:
                    text = "Skipped.";
                    break;
            }

            var me = _me();
            _store.Record(pr, new TriageEntry(review.SourceCommit, finding.RuleId, finding.File, finding.Line, decision, reason, DateTimeOffset.UtcNow,
                me.Name, me.Id, TriageRecord.NewId(), Case: added, Occurrence: TriageMatch.OccurrenceOf(review.Findings, finding)), before?.Latest);
            return new DecisionOutcome(undone.Length > 0 ? undone + " " + text : text, before, posted);
        }
    }

    /// <summary>What counts for each finding, by its number. A YAAR comment says "posted" only where nobody's decision does: the
    /// person who decided is worth more than the account that wrote the comment.</summary>
    private Dictionary<int, IReadOnlyList<TriageEntry>> Assigned(ReviewResult review, IReadOnlyList<PullRequestThread> threads)
    {
        var tolerance = ToleranceOf(_rules);
        var decided = TriageMatch.Assign(review.SourceCommit, review.Findings, _store.Load(review.PullRequest), tolerance).ToDictionary(d => d.Key, d => d.Value);
        var comments = TriageMatch.FromComments(review.SourceCommit, threads, review.Findings);
        foreach (var (number, posted) in TriageMatch.Assign(review.SourceCommit, review.Findings, comments, tolerance))
        {
            if (!decided.TryGetValue(number, out var known))
            {
                decided[number] = posted;
            }
            else if (known.All(e => e.Decision != TriageDecision.Post))
            {
                decided[number] = [.. known, .. posted];
            }
        }

        return decided;
    }

    /// <summary>Takes back what the decision before did: a posted comment is answered "Withdrawn: …" and closed, the test
    /// case of "wrong" is deleted from the rule folder (published with the next feedback). Skip leaves nothing to take back.</summary>
    private string Undo(QueueItem item, TriageEntry before, IReadOnlyList<int> comments, string? reason)
    {
        switch (before.Decision)
        {
            case TriageDecision.Post:
                foreach (var id in comments)
                {
                    _service.Withdraw(item.Review.PullRequest, id, TriageMatch.WithdrawnReply(item.Finding.RuleId, reason));
                }

                return comments.Count > 0 ? "Comment withdrawn." : "No YAAR comment found to withdraw.";
            case TriageDecision.Wrong when before.Case is { Length: > 0 } relative:
                return _rules is not null && TriageMatch.TakeBackCase(_rules, relative)
                    ? "Test case " + relative + " taken back."
                    : "The test case " + relative + " is not in your rule folder; remove it in the feedback pull request.";
            default:
                return "";
        }
    }

    private bool IsMe(TriageEntry entry)
    {
        if (entry.By is null && entry.ById is null)
        {
            return true;
        }

        var me = _me();
        return (entry.ById is not null && me.Id is not null && entry.ById.Equals(me.Id, StringComparison.OrdinalIgnoreCase))
            || string.Equals(entry.By, me.Name, StringComparison.OrdinalIgnoreCase);
    }

    private static string By(TriageState state) => state.ByOther && state.Latest.By is { Length: > 0 } by ? " by " + by : "";

    private static Lock GateOf(ReviewResult review) =>
        Gates[(int)((uint)HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(review.RepositoryUrl), review.PullRequest) % (uint)Gates.Length)];

    private static bool NoAnswer(Exception ex) =>
        ex is InvalidOperationException or HttpRequestException or IOException or TaskCanceledException or System.Text.Json.JsonException;
}
