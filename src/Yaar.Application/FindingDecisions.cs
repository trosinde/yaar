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
        var linked = ReviewService.WikiLinks(review.Findings, _rules).ToDictionary(f => f.Number);
        QueueItem Item(ReviewFinding finding) => new(review, linked[finding.Number], decided.TryGetValue(finding.Number, out var list) ? TriageMatch.State(list, IsMe) : null);
        return [.. FindingGroups.Fold<TriageDecision>(review, n => decided.TryGetValue(n, out var list) ? TriageMatch.State(list, IsMe).Latest.Decision : null)
            .Select(e => Item(e.Finding) with { Others = [.. e.Others.Select(Item)], Cause = e.Cause })];
    }

    /// <summary>Posts, turns into a good case, or skips, and keeps the decision with the person. The finding is looked at again
    /// first: what it says now counts, not what <paramref name="item"/> showed. Posting needs an answer of Azure DevOps about the
    /// comments that are there, so nothing is posted twice. A finding decided before gets the new decision: a posted comment is
    /// answered "Withdrawn: …" and closed, the test case of "wrong" is taken back. Changing the decision of someone else needs a
    /// <paramref name="reason"/> and that the person saw it (<see cref="QueueItem.State"/>). With <see cref="QueueItem.Others"/> the
    /// decision counts for the whole group with one comment; "wrong" only for the findings of the same rule, with one test case (change
    /// add-finding-groups, D8).</summary>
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

            var assigned = Assigned(review, threads ?? []);
            TriageState? StateOf(int number) => assigned.TryGetValue(number, out var known) ? TriageMatch.State(known, IsMe) : null;
            List<QueueItem> members = [item, .. item.Others.Where(o => decision != TriageDecision.Wrong || o.Finding.RuleId == finding.RuleId)];
            var before = StateOf(finding.Number);
            if (members.All(m => StateOf(m.Finding.Number)?.Latest.Decision == decision))
            {
                return new DecisionOutcome(decision == TriageDecision.Post
                    ? string.Create(CultureInfo.InvariantCulture, $"Already on pull request {pr}.")
                    : "Already " + before!.Word + By(before) + ".", before, false);
            }

            foreach (var member in members)
            {
                if (StateOf(member.Finding.Number) is not { ByOther: true } known || known.Latest.Decision == decision)
                {
                    continue;
                }

                if (member.State is null)
                {
                    throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                        $"Finding {member.Finding.Number} was decided meanwhile: {known.Word}{By(known)}. Look at it again before you change it."));
                }

                if (string.IsNullOrWhiteSpace(reason))
                {
                    throw new ArgumentException("A reason is needed to change a decision of " + (known.Latest.By ?? "someone else") + ".", nameof(reason));
                }
            }

            if (threads is null && (decision == TriageDecision.Post || members.Any(m => StateOf(m.Finding.Number) is { Latest.Decision: TriageDecision.Post })))
            {
                throw new InvalidOperationException("Azure DevOps did not say which comments are on the pull request, so nothing was changed: " + problem);
            }

            if (decision == TriageDecision.Wrong && finding.File is null)
            {
                // Before anything is taken back: a finding without a file cannot become a test case.
                throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                    $"finding {finding.Number} names no file; it cannot become a test case"));
            }

            var comments = members.SelectMany(m => TriageMatch.CommentThreads(review, m.Finding, threads ?? [], ToleranceOf(_rules))).Distinct().ToList();
            var undone = new List<string>();
            if (decision != TriageDecision.Post && comments.Count > 0 && before is { Latest.Decision: TriageDecision.Post })
            {
                // The comment that goes also spoke for findings that stay posted: they get one of their own first, so they are never without.
                var stay = Staying(review, members, StateOf, threads ?? []);
                if (stay.Count > 0)
                {
                    _service.Post(review, stay[0], stay[1..], _ => { }, _rules, _wiki?.Invoke());
                    undone.Add(stay.Count == 1 ? "The other finding of the group has a comment of its own now." : "The other findings of the group have a comment of their own now.");
                }
            }

            foreach (var member in members)
            {
                if (StateOf(member.Finding.Number) is { } known && known.Latest.Decision != decision)
                {
                    // One comment speaks for the whole group: it is withdrawn once.
                    undone.Add(known.Latest.Decision == TriageDecision.Post && comments.Count == 0 && members.Count == 1 && InGroup(review, member.Finding)
                        ? "The comment of the group still names this place."
                        : Undo(review, member.Finding, known.Latest, comments, reason));
                    if (known.Latest.Decision == TriageDecision.Post)
                    {
                        comments = [];
                    }
                }
            }

            string? added = null;
            var posted = false;
            string text;
            switch (decision)
            {
                case TriageDecision.Post when comments.Count > 0:
                    text = string.Create(CultureInfo.InvariantCulture, $"Already on pull request {pr}.");
                    break;
                case TriageDecision.Post:
                    _service.Post(review, finding, [.. item.Others.Select(o => o.Finding)], _ => posted = true, _rules, _wiki?.Invoke());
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
            foreach (var member in members.Select(m => m.Finding))
            {
                // The test case belongs to the leading finding: only changing its decision takes it back.
                _store.Record(pr, new TriageEntry(review.SourceCommit, member.RuleId, member.File, member.Line, decision, reason, DateTimeOffset.UtcNow,
                    me.Name, me.Id, TriageRecord.NewId(), Case: member.Number == finding.Number ? added : null,
                    Occurrence: TriageMatch.OccurrenceOf(review.Findings, member)), StateOf(member.Number)?.Latest);
            }

            return new DecisionOutcome(string.Join(" ", undone.Where(u => u.Length > 0).Distinct(StringComparer.Ordinal).Append(text)), before, posted);
        }
    }

    /// <summary>The posted findings of the group of <paramref name="members"/> that are not decided now and have no comment of their
    /// own.</summary>
    private List<ReviewFinding> Staying(ReviewResult review, List<QueueItem> members, Func<int, TriageState?> stateOf, IReadOnlyList<PullRequestThread> threads)
    {
        var deciding = members.Select(m => m.Finding.Number).ToHashSet();
        var tolerance = ToleranceOf(_rules);
        return [.. (review.Groups ?? []).Where(g => g.Members.Any(deciding.Contains)).SelectMany(g => g.Members).Distinct()
            .Where(n => !deciding.Contains(n) && stateOf(n) is { Latest.Decision: TriageDecision.Post })
            .Select(n => review.Findings.FirstOrDefault(f => f.Number == n)).OfType<ReviewFinding>()
            .Where(f => TriageMatch.CommentThreads(review, f, threads, tolerance).Count == 0)];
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

        // One comment speaks for its whole group (change add-finding-groups, D10): without the decision of the person who posted it,
        // the comment still says so for the other places.
        foreach (var group in review.Groups ?? [])
        {
            foreach (var number in group.Members)
            {
                if (decided.TryGetValue(number, out var list) && list.FirstOrDefault(e => TriageMatch.ThreadOf(e) is not null) is { } comment
                    && threads.FirstOrDefault(t => t.Id == TriageMatch.ThreadOf(comment)) is { } thread
                    && (thread.FirstComment.Contains(Reviewer.AlsoAt, StringComparison.Ordinal) || thread.FirstComment.Contains(Reviewer.AlsoViolates, StringComparison.Ordinal)))
                {
                    foreach (var other in group.Members.Where(n => !decided.ContainsKey(n)))
                    {
                        decided[other] = [comment];
                    }

                    break;
                }
            }
        }

        return decided;
    }

    /// <summary>Takes back what the decision before did: a posted comment is answered "Withdrawn: …" and closed, the test
    /// case of "wrong" is deleted from the rule folder (published with the next feedback). Skip leaves nothing to take back.</summary>
    private string Undo(ReviewResult review, ReviewFinding finding, TriageEntry before, List<int> comments, string? reason)
    {
        switch (before.Decision)
        {
            case TriageDecision.Post:
                foreach (var id in comments)
                {
                    _service.Withdraw(review.PullRequest, id, TriageMatch.WithdrawnReply(finding.RuleId, reason));
                }

                return comments.Count > 0 ? "Comment withdrawn."
                    : InGroup(review, finding) ? "" : "No YAAR comment found to withdraw.";
            case TriageDecision.Wrong when before.Case is { Length: > 0 } relative:
                return _rules is not null && TriageMatch.TakeBackCase(_rules, relative)
                    ? "Test case " + relative + " taken back."
                    : "The test case " + relative + " is not in your rule folder; remove it in the feedback pull request.";
            default:
                return "";
        }
    }

    private static bool InGroup(ReviewResult review, ReviewFinding finding) => (review.Groups ?? []).Any(g => g.Members.Contains(finding.Number));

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
