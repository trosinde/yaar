using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Yaar.Core;
using Yaar.Core.Cache;
using Yaar.Core.Review;
using Yaar.Core.Stats;

namespace Yaar.Application;

/// <summary>A decision on a finding in the manager's queue.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TriageDecision>))]
public enum TriageDecision
{
    Post,
    Wrong,
    Skip,
}

/// <summary>One decision: the finding's key (source commit, rule, file, line), the decision, an optional reason and the
/// time. Never code or finding text (change add-manager-review, design D1). Since change add-shared-triage also who decided
/// (display name and id), an id of its own, whether it is on the branch <c>yaar-stats</c> already, and for "wrong" the test
/// case it added (<paramref name="Case"/>, path in the rule folder), so a changed decision can take it back.
/// <paramref name="Occurrence"/> tells findings of one rule at the very same place apart: 0 for the first, 1 for the second
/// (change unify-finding-decisions).</summary>
public sealed record TriageEntry(
    string SourceCommit, string RuleId, string? File, int? Line, TriageDecision Decision, string? Reason, DateTimeOffset At,
    string? By = null, string? ById = null, string? Id = null, bool Shared = false, string? Case = null, int Occurrence = 0)
{
    public bool Matches(string sourceCommit, ReviewFinding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return SourceCommit.Equals(sourceCommit, StringComparison.OrdinalIgnoreCase) && RuleId == finding.RuleId
            && string.Equals(File, finding.File, StringComparison.Ordinal) && Line == finding.Line;
    }

    /// <summary>Same finding of the same commit, line for line.</summary>
    public bool SameFinding(TriageEntry other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return SourceCommit.Equals(other.SourceCommit, StringComparison.OrdinalIgnoreCase) && RuleId == other.RuleId
            && string.Equals(File, other.File, StringComparison.Ordinal) && Line == other.Line && Occurrence == other.Occurrence;
    }
}

/// <summary>What counts for a finding: the newest decision, whether people decided it differently, and whether someone
/// other than the signed-in person made the newest one (change add-shared-triage).</summary>
public sealed record TriageState(TriageEntry Latest, bool Conflict, bool ByOther)
{
    /// <summary>"posted", "wrong", "skipped".</summary>
    public string Word => WordOf(Latest.Decision);

    /// <summary>"posted", "wrong", "skipped": the word of a decision in every client and in the web database.</summary>
    public static string WordOf(TriageDecision decision) => decision switch
    {
        TriageDecision.Post => "posted",
        TriageDecision.Wrong => "wrong",
        _ => "skipped",
    };

    /// <summary>The decision of a word, or null for another word.</summary>
    public static TriageDecision? DecisionOf(string? word) => word switch
    {
        "posted" => TriageDecision.Post,
        "wrong" => TriageDecision.Wrong,
        "skipped" => TriageDecision.Skip,
        _ => null,
    };

    /// <summary>The column State of the findings list: "posted", "wrong · Demo Reviewer", "⚠ different decisions".</summary>
    public string Text => Conflict ? "⚠ different decisions"
        : ByOther && Latest.By is { Length: > 0 } by ? Word + " · " + by
        : Word;

    /// <summary>"Marked wrong by Demo Reviewer on 2026-12-21 14:02: The caller logs it." – who decided what and when; the
    /// comment as Markdown with its lines (<see cref="PlainNote"/> for tables, tooltips and the log).</summary>
    public string Note
    {
        get
        {
            var what = Latest.Decision switch
            {
                TriageDecision.Post => "Posted",
                TriageDecision.Wrong => "Marked wrong",
                _ => "Skipped",
            };
            var who = Latest.By is { Length: > 0 } by ? (ByOther ? " by " + by : " by you") : "";
            var when = Latest.At > DateTimeOffset.UnixEpoch
                ? " on " + Latest.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                : "";
            // A comment of several lines starts on a line of its own, so a list or code in it stays one (change
            // change-finding-decision-area, D6); one line stays behind the colon as before.
            var reason = Latest.Reason?.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
            var why = string.IsNullOrWhiteSpace(reason) ? "." : reason.Contains('\n', StringComparison.Ordinal) ? ":\n\n" + reason + "\n\n" : ": " + reason;
            return (what + who + when + why + (Conflict ? " Others decided this finding differently." : "")).TrimEnd('\n');
        }
    }

    /// <summary><see cref="Note"/> on one line.</summary>
    public string PlainNote => CommentMarkdown.Plain(Note);
}

/// <summary>Decisions per pull request in a file next to the saved review: the decisions made on this computer, also the
/// outbox of those not shared yet (change add-shared-triage, design D3).</summary>
public static class TriageStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static string PathOf(string reviews, string repositoryUrl, int pullRequest) =>
        Path.Join(reviews, CacheLayout.Key(new Uri(repositoryUrl)) + "-pr" + pullRequest.ToString(CultureInfo.InvariantCulture) + "-triage.json");

    /// <summary>The decisions of a pull request. A file that is none is set aside as <c>&lt;name&gt;.damaged</c>, never read as "no
    /// decision yet" and written over (change lock-shared-files).</summary>
    public static IReadOnlyList<TriageEntry> Load(string reviews, string repositoryUrl, int pullRequest)
    {
        var file = PathOf(reviews, repositoryUrl, pullRequest);
        try
        {
            return Read(file);
        }
        catch (JsonException)
        {
            using (Lock(reviews, repositoryUrl, pullRequest))
            {
                return ReadOrSetAside(file);
            }
        }
    }

    /// <summary>Adds a decision; a decision on the same finding of the same commit replaces the older one.</summary>
    public static void Record(string reviews, string repositoryUrl, int pullRequest, TriageEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Update(reviews, repositoryUrl, pullRequest, all => [.. all.Where(e => !e.SameFinding(entry)), entry]);
    }

    /// <summary>Reads, changes and writes the decisions in one step, so a decision another process makes at the same time is
    /// kept; returns what was written.</summary>
    public static IReadOnlyList<TriageEntry> Update(string reviews, string repositoryUrl, int pullRequest,
        Func<IReadOnlyList<TriageEntry>, IReadOnlyList<TriageEntry>> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        using (Lock(reviews, repositoryUrl, pullRequest))
        {
            var file = PathOf(reviews, repositoryUrl, pullRequest);
            var changed = change(ReadOrSetAside(file));
            SharedFile.WriteText(file, JsonSerializer.Serialize(changed, Json));
            return changed;
        }
    }

    private static IDisposable Lock(string reviews, string repositoryUrl, int pullRequest) => SharedFile.Lock(
        Path.Join(reviews, "locks", Path.GetFileNameWithoutExtension(PathOf(reviews, repositoryUrl, pullRequest)) + ".lock"),
        string.Create(CultureInfo.InvariantCulture, $"decisions of pull request {pullRequest}"), TimeSpan.FromSeconds(30));

    private static List<TriageEntry> Read(string file) =>
        File.Exists(file) ? JsonSerializer.Deserialize<List<TriageEntry>>(SharedFile.ReadText(file), Json) ?? [] : [];

    private static List<TriageEntry> ReadOrSetAside(string file)
    {
        try
        {
            return Read(file);
        }
        catch (JsonException)
        {
            File.Move(file, file + ".damaged", overwrite: true);
            return [];
        }
    }

    /// <summary>The pull requests of the repository that have a decision file on this computer.</summary>
    public static IReadOnlyList<int> PullRequests(string reviews, string repositoryUrl)
    {
        if (!Directory.Exists(reviews))
        {
            return [];
        }

        var prefix = CacheLayout.Key(new Uri(repositoryUrl)) + "-pr";
        var list = new List<int>();
        foreach (var file in Directory.EnumerateFiles(reviews, prefix + "*-triage.json"))
        {
            var name = Path.GetFileName(file);
            var number = name[prefix.Length..^"-triage.json".Length];
            if (int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var pr))
            {
                list.Add(pr);
            }
        }

        return [.. list.Order()];
    }
}

/// <summary>A decision as it is shared on the branch <c>yaar-stats</c>, folder <c>triage/</c> (change add-shared-triage,
/// design D2): ids, place, decision, reason, person and time. No code, no finding text.</summary>
public sealed record TriageRecord(
    string Id, DateTimeOffset At, string Repository, int PullRequest, string SourceCommit, string RuleId, string? File, int? Line,
    TriageDecision Decision, string? Reason, string? By, string? ById, string Yaar, string? Case = null, int Occurrence = 0)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower) },
    };

    /// <summary>The folder of the decisions of one repository on the branch.</summary>
    public static string FolderOf(string repositoryUrl) => "triage/" + CacheLayout.Key(new Uri(repositoryUrl));

    /// <summary><c>triage/&lt;repository key&gt;/pr&lt;N&gt;/&lt;time&gt;-&lt;id&gt;.json</c>.</summary>
    public string BranchPath => string.Create(CultureInfo.InvariantCulture,
        $"{FolderOf(Repository)}/pr{PullRequest}/{At.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}-{Id}.json");

    /// <summary>The record of a local decision; the entry needs its id.</summary>
    public static TriageRecord From(string repositoryUrl, int pullRequest, TriageEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Id);
        return new TriageRecord(entry.Id, entry.At.ToUniversalTime(), repositoryUrl, pullRequest, entry.SourceCommit, entry.RuleId, entry.File,
            entry.Line, entry.Decision, entry.Reason, entry.By, entry.ById, Version, entry.Case, entry.Occurrence);
    }

    /// <summary>The decision as the workflow reads it.</summary>
    public TriageEntry ToEntry() => new(SourceCommit, RuleId, File, Line, Decision, Reason, At, By, ById, Id, Shared: true, Case, Occurrence);

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>Reads a record; null for a file that is none.</summary>
    public static TriageRecord? TryParse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<TriageRecord>(json, Options) is { Id.Length: > 0, RuleId.Length: > 0, SourceCommit.Length: > 0, Repository.Length: > 0 } record
                ? record
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>A new id for a decision.</summary>
    public static string NewId() => Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);

    private static string Version { get; } =
        typeof(TriageRecord).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0-dev";
}

/// <summary>Which decisions belong to which finding (change add-shared-triage, design D4 and D5).</summary>
public static partial class TriageMatch
{
    /// <summary>The decisions made here and those of the team, per finding and commit only the newest of each person (change
    /// add-shared-triage; the same for the files of the manager and the database of YAAR Web, change share-web-decisions).</summary>
    public static IReadOnlyList<TriageEntry> Merge(IReadOnlyList<TriageEntry> own, IReadOnlyList<TriageEntry> team)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(team);
        var ids = own.Select(e => e.Id).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return [.. own.Concat(team.Where(e => e.Id is null || !ids.Contains(e.Id)))
            .GroupBy(e => (Commit: e.SourceCommit.ToUpperInvariant(), e.RuleId, e.File, e.Line, e.Occurrence, Person: (e.ById ?? e.By ?? "").ToUpperInvariant()))
            .Select(g => g.MaxBy(e => e.At)!)];
    }

    /// <summary>The decisions of each finding, by finding number: a decision of the same source commit, rule and file
    /// belongs to the finding whose line is nearest and at most <paramref name="tolerance"/> lines away (on a tie the lower
    /// number). Findings of one rule on the very same line are told apart by <see cref="TriageEntry.Occurrence"/>. A decision of
    /// another commit belongs to none.</summary>
    public static IReadOnlyDictionary<int, IReadOnlyList<TriageEntry>> Assign(
        string sourceCommit, IReadOnlyList<ReviewFinding> findings, IEnumerable<TriageEntry> entries, int tolerance)
    {
        ArgumentNullException.ThrowIfNull(sourceCommit);
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(entries);
        var ordered = findings.OrderBy(f => f.Number).ToList();
        var result = new Dictionary<int, List<TriageEntry>>();
        foreach (var entry in entries)
        {
            if (!entry.SourceCommit.Equals(sourceCommit, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ReviewFinding? best = null;
            var nearest = int.MaxValue;
            foreach (var finding in ordered)
            {
                if (finding.RuleId != entry.RuleId || !SameFile(finding.File, entry.File))
                {
                    continue;
                }

                var distance = Distance(finding.Line, entry.Line);
                if (distance <= tolerance && distance < nearest)
                {
                    best = finding;
                    nearest = distance;
                }
            }

            if (best is not null)
            {
                best = SamePlace(ordered, best).ElementAtOrDefault(entry.Occurrence) ?? best;
                (result.TryGetValue(best.Number, out var list) ? list : result[best.Number] = []).Add(entry);
            }
        }

        return result.ToDictionary(r => r.Key, r => (IReadOnlyList<TriageEntry>)r.Value);
    }

    /// <summary>The decisions on a review without those that only repeat one on the same group (change add-finding-groups, D8): five places
    /// of one rule marked wrong together are one false alarm, not five.</summary>
    public static IReadOnlyList<TriageEntry> OncePerGroup(ReviewResult review, IReadOnlyList<TriageEntry> entries, int tolerance)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(entries);
        if (review.Groups is not { Count: > 0 } groups)
        {
            return entries;
        }

        var assigned = Assign(review.SourceCommit, review.Findings, entries, tolerance);
        var rules = review.Findings.DistinctBy(f => f.Number).ToDictionary(f => f.Number, f => f.RuleId);
        var repeated = new HashSet<TriageEntry>(ReferenceEqualityComparer.Instance);
        foreach (var group in groups)
        {
            var seen = new HashSet<(string Rule, TriageDecision Decision, string Person)>();
            foreach (var number in group.Members.Where(rules.ContainsKey))
            {
                foreach (var entry in assigned.GetValueOrDefault(number, []))
                {
                    if (!seen.Add((rules[number], entry.Decision, (entry.ById ?? entry.By ?? "").ToUpperInvariant())))
                    {
                        repeated.Add(entry);
                    }
                }
            }
        }

        return [.. entries.Where(e => !repeated.Contains(e))];
    }

    /// <summary>Which of the findings of the same rule at the very same place this one is: 0 for the first.</summary>
    public static int OccurrenceOf(IReadOnlyList<ReviewFinding> findings, ReviewFinding finding)
    {
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(finding);
        return SamePlace(findings, finding).Count(f => f.Number < finding.Number);
    }

    /// <summary>What a finding is, whatever its number: commit, rule, file, line and occurrence as a short text a page can send
    /// back (change unify-finding-decisions). A review that ran again gives the numbers anew, never this.</summary>
    public static string KeyOf(ReviewResult review, ReviewFinding finding)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(finding);
        var place = string.Join('\n', review.SourceCommit.ToUpperInvariant(), finding.RuleId, Normal(finding.File) ?? "",
            finding.Line?.ToString(CultureInfo.InvariantCulture) ?? "", OccurrenceOf(review.Findings, finding).ToString(CultureInfo.InvariantCulture));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(place)))[..16];
    }

    /// <summary>The same for an item with its group (change add-finding-groups): other places give another key, so a decision never counts for
    /// places the person did not see.</summary>
    public static string KeyOf(QueueItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var keys = item.All.Select(i => KeyOf(i.Review, i.Finding)).ToList();
        return keys.Count == 1 ? keys[0] : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', keys))))[..16];
    }

    private static IEnumerable<ReviewFinding> SamePlace(IReadOnlyList<ReviewFinding> findings, ReviewFinding finding) =>
        findings.Where(f => f.RuleId == finding.RuleId && SameFile(f.File, finding.File) && f.Line == finding.Line).OrderBy(f => f.Number);

    /// <summary>YAAR comments already on the pull request as "posted" decisions: a thread with YAAR's mark whose first line
    /// names the rule of one of <paramref name="findings"/>. They hold the commenter, the time of the comment and the id
    /// <c>comment-&lt;thread&gt;</c>. A closed thread is a withdrawn comment and counts as none.</summary>
    public static IReadOnlyList<TriageEntry> FromComments(string sourceCommit, IReadOnlyList<PullRequestThread> threads, IReadOnlyList<ReviewFinding> findings)
    {
        ArgumentNullException.ThrowIfNull(threads);
        ArgumentNullException.ThrowIfNull(findings);
        var rules = findings.Select(f => f.RuleId).Distinct(StringComparer.Ordinal).ToList();
        var list = new List<TriageEntry>();
        foreach (var thread in threads.OrderBy(t => t.Id).Where(t => ReviewComments.IsYaar(t.FirstComment) && !t.Status.Equals("closed", StringComparison.OrdinalIgnoreCase)))
        {
            var first = thread.FirstComment.Split('\n', 2)[0];
            var rule = rules.FirstOrDefault(id => NamesRule(first, id));
            if (rule is not null)
            {
                // Two comments of one rule at the same place belong to two findings there.
                var before = list.Count(e => e.RuleId == rule && SameFile(e.File, thread.File) && e.Line == thread.Line);
                list.Add(new TriageEntry(sourceCommit, rule, thread.File, thread.Line, TriageDecision.Post, null,
                    thread.Published ?? DateTimeOffset.UnixEpoch, thread.Author, thread.AuthorId,
                    "comment-" + thread.Id.ToString(CultureInfo.InvariantCulture), Shared: true, Occurrence: before));
            }
        }

        return list;
    }

    /// <summary>The answer YAAR leaves on a comment it withdraws: "Withdrawn: &lt;reason&gt;" with YAAR's mark.</summary>
    public static string WithdrawnReply(string ruleId, string? reason) =>
        "Withdrawn: " + (string.IsNullOrWhiteSpace(reason) ? "the decision on this finding changed." : reason.Trim())
        + "\n\n_YAAR · rule " + ruleId + "_";

    /// <summary>The YAAR comment threads on the pull request that belong to <paramref name="finding"/> (nearest finding of
    /// the same rule and file within <paramref name="tolerance"/> lines).</summary>
    public static IReadOnlyList<int> CommentThreads(ReviewResult review, ReviewFinding finding, IReadOnlyList<PullRequestThread> threads, int tolerance)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(finding);
        var comments = FromComments(review.SourceCommit, threads, review.Findings);
        return [.. Assign(review.SourceCommit, review.Findings, comments, tolerance)
            .GetValueOrDefault(finding.Number, [])
            .Select(ThreadOf).OfType<int>().Distinct()];
    }

    /// <summary>Deletes the test case a "wrong" decision added (<paramref name="relative"/> below the rule folder); false
    /// when it is not there (any more) or the path leaves the rule folder.</summary>
    public static bool TakeBackCase(string rulesRoot, string relative)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rulesRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(relative);
        var file = Path.GetFullPath(Path.Join(rulesRoot, relative));
        var root = Path.GetFullPath(rulesRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
        {
            return false;
        }

        File.Delete(file);
        return true;
    }

    /// <summary>The thread of a decision made from a YAAR comment (<see cref="FromComments"/>); null for other decisions.</summary>
    public static int? ThreadOf(TriageEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Id is { } id && id.StartsWith("comment-", StringComparison.Ordinal)
            && int.TryParse(id["comment-".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var thread) ? thread : null;
    }

    /// <summary>What counts for a finding from its decisions; <paramref name="isMe"/> tells the signed-in person's own.</summary>
    public static TriageState State(IReadOnlyList<TriageEntry> decisions, Func<TriageEntry, bool> isMe)
    {
        ArgumentNullException.ThrowIfNull(decisions);
        ArgumentNullException.ThrowIfNull(isMe);
        var latest = decisions.MaxBy(d => d.At) ?? throw new ArgumentException("no decision", nameof(decisions));
        var people = decisions.Select(d => (d.ById ?? d.By ?? "").ToUpperInvariant()).Distinct(StringComparer.Ordinal).Count();
        var conflict = people > 1 && decisions.Select(d => d.Decision).Distinct().Count() > 1;
        return new TriageState(latest, conflict, !isMe(latest));
    }

    private static bool SameFile(string? a, string? b) => string.Equals(Normal(a), Normal(b), StringComparison.Ordinal);

    private static string? Normal(string? file) => file?.Replace('\\', '/').TrimStart('/');

    private static int Distance(int? a, int? b) => a is { } x && b is { } y ? Math.Abs(x - y) : a is null && b is null ? 0 : int.MaxValue;

    private static bool NamesRule(string line, string ruleId) =>
        RuleWord().Matches(line).Any(m => m.Value.Equals(ruleId, StringComparison.Ordinal));

    [GeneratedRegex(@"[\p{L}\p{N}_.-]+", RegexOptions.CultureInvariant)]
    private static partial Regex RuleWord();
}

/// <summary>The decisions of the team on the branch <c>yaar-stats</c> of the rule repository, through a clone of its own
/// below the statistics folder (change add-shared-triage, design D1). <see cref="StatsBranch"/> lets one push or read at a time
/// into the clone.</summary>
public sealed class TriageSharing(YaarEnvironment environment, string rulesRoot, string? statsFolder = null)
{
    /// <summary>The rule repository's <c>origin</c>, or null when decisions stay on the computer: <c>triage.shared</c> is
    /// false, or the rule folder has no remote.</summary>
    public string? Remote()
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (!Directory.Exists(rulesRoot) || !RuleConfigFile.Load(rulesRoot).Triage.Shared)
        {
            return null;
        }

        var remote = environment.Git.Run(rulesRoot, "remote", "get-url", "origin");
        return remote.Succeeded && remote.Output.Length > 0 ? remote.Output : null;
    }

    /// <summary>The shared decisions of <paramref name="repositoryUrl"/>; files that are no decision go to
    /// <paramref name="problems"/>.</summary>
    public IReadOnlyList<TriageRecord> Read(string remote, string repositoryUrl, ICollection<string>? problems = null)
    {
        var list = new List<TriageRecord>();
        foreach (var file in Branch().ReadFolder(remote, TriageRecord.FolderOf(repositoryUrl)))
        {
            if (TriageRecord.TryParse(file.Text) is { } record)
            {
                list.Add(record);
            }
            else
            {
                problems?.Add(file.Path + ": not a decision");
            }
        }

        return list;
    }

    /// <summary>Pushes the records; returns how many were new on the branch.</summary>
    public int Push(string remote, IReadOnlyList<TriageRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        return Branch().Store(remote, "triage", [.. records.Select(r => new BranchFile(r.BranchPath, r.ToJson()))],
            n => string.Create(CultureInfo.InvariantCulture, $"yaar triage: {n} decisions"));
    }

    private StatsBranch Branch() => new(environment.Git, Path.Join(UsageOutbox.ResolveFolder(statsFolder, environment.Variables), "triage"));
}
