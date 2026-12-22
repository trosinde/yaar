using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Yaar.Core.Cache;
using Yaar.Core.Gym;
using Yaar.Core.Models;

namespace Yaar.Core.Review;

/// <summary>One finding of a review, numbered for approval.</summary>
/// <param name="RuleUrl">Wiki page of the rule (decision 46); null without <c>wiki.pageUrl</c> and in reviews saved before.</param>
/// <param name="Code">The line of the file the finding is about (decision 80); null when the model named none that stands in
/// the file, and in reviews saved before.</param>
/// <param name="CodeFound">Whether the quoted line stands in the file; null in reviews saved before.</param>
public sealed record ReviewFinding(
    int Number, string RuleId, string RuleTitle, string Level, Severity Severity, RuleStatus Status,
    string? File, int? Line, string Message, string? Fix, string? RuleUrl = null, string? Code = null, bool? CodeFound = null)
{
    /// <summary>Shown to the person who decides, never posted; null when the finding names its place.</summary>
    [JsonIgnore]
    public string? CodeWarning => CodeFound == false ? "The model quoted no line that stands in the file. Check the place before you post." : null;
}

/// <summary>Result of reviewing one pull request; saved so findings can be applied one by one.</summary>
/// <param name="BaseCommit">Merge base of target and source; the change is <c>git diff BaseCommit SourceCommit</c>.</param>
/// <param name="RulesCommit">Commit of the rule repository, when it is a git work tree.</param>
/// <param name="Runs">One entry per rule (change add-rule-usage-stats); null in reviews saved before.</param>
/// <param name="Author">Author of the pull request (change add-review-batch-skill); null in reviews saved before.</param>
/// <param name="Selection">Which rules ran, e.g. <c>category code · released</c> (change add-review-batch-skill).</param>
public sealed record ReviewResult(
    string RepositoryUrl, int PullRequest, string Title, string SourceRef, string SourceCommit, string BaseCommit, string CloneUrl,
    string? RulesCommit, IReadOnlyList<string> Rules, IReadOnlyList<string> Skipped, IReadOnlyList<string> Errors,
    IReadOnlyList<ReviewFinding> Findings, decimal? CostUsd, IReadOnlyList<RuleRun>? Runs = null, string? Author = null,
    string? Selection = null)
{
    /// <summary>Time of the whole review, fetching included (change add-performance-reporting); null in reviews saved before.</summary>
    public double? Seconds { get; init; }

    /// <summary>Set when the review came from a review results file of another computer (change add-review-transfer): it
    /// counts like an own review, but its cost was paid there. Null for own reviews and in files saved before.</summary>
    public ReviewImport? Imported { get; init; }

    /// <summary>Findings with one cause (change add-finding-groups); <see cref="Findings"/> stays complete. Null for a review that was
    /// not grouped: saved before, or grouping switched off.</summary>
    public IReadOnlyList<FindingGroup>? Groups { get; init; }

    /// <summary>The model calls that grouped the findings; null when no model was asked.</summary>
    public GroupingRun? Grouping { get; init; }
}

/// <summary>When an imported review was exported on the other computer and imported here.</summary>
public sealed record ReviewImport(DateTimeOffset Exported, DateTimeOffset Imported);

/// <summary>Step of a review: <see cref="ReviewPhase.Fetching"/> before the repository is fetched, then
/// <see cref="ReviewPhase.Rules"/> after each rule with matching files (<paramref name="Done"/> of <paramref name="Total"/>).</summary>
public sealed record ReviewProgress(ReviewPhase Phase, int Done, int Total, string? RuleId);

public enum ReviewPhase
{
    Fetching,
    Rules,
}

/// <summary>Reviews a pull request against rules: one call per rule with the gym's prompt (change add-local-review).</summary>
public sealed class Reviewer(ModelGateway gateway, RepoCache cache, GitRunner git)
{
    /// <summary>Rules to run: <paramref name="ruleId"/> (any status), else the enabled rules with status observe or
    /// released, narrowed to <paramref name="category"/>, <paramref name="status"/> and <paramref name="set"/> when given
    /// (change add-review-batch-skill). <paramref name="status"/> is observe or released; category and status do not
    /// combine with <paramref name="ruleId"/>.</summary>
    public static IReadOnlyList<Rule> Select(
        IReadOnlyList<Rule> rules, string? ruleId, string? set, string? category = null, RuleStatus? status = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (ruleId is not null)
        {
            if (category is not null || status is not null)
            {
                throw new ArgumentException("--category and --status do not combine with --rule");
            }

            var rule = rules.FirstOrDefault(r => r.Id == ruleId) ?? throw new InvalidOperationException($"rule '{ruleId}' not found or invalid");
            return rule.Enabled ? [rule] : throw new InvalidOperationException($"rule '{ruleId}' is disabled");
        }

        if (status is not (null or RuleStatus.Observe or RuleStatus.Released))
        {
            throw new ArgumentException("--status expects observe or released");
        }

        if (category is not null && !rules.Any(r => string.Equals(r.Category, category, StringComparison.Ordinal)))
        {
            var known = rules.Select(r => r.Category).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
            throw new ArgumentException($"category '{category}' not found; categories: {string.Join(", ", known)}");
        }

        return rules
            .Where(r => r.Enabled && r.Status is RuleStatus.Observe or RuleStatus.Released)
            .Where(r => status is null || r.Status == status)
            .Where(r => category is null || string.Equals(r.Category, category, StringComparison.Ordinal))
            .Where(r => set is null || r.Sets.Contains(set, StringComparer.Ordinal))
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Text for <see cref="ReviewResult.Selection"/>: <c>category code · released</c>,
    /// <c>all categories · observe + released · set nightly</c> or <c>rule DEMO-001</c>.</summary>
    public static string Describe(string? ruleId, string? set, string? category, RuleStatus? status)
    {
        if (ruleId is not null)
        {
            return "rule " + ruleId;
        }

        var text = (category is null ? "all categories" : "category " + category) + " · "
            + status switch { RuleStatus.Observe => "observe", RuleStatus.Released => "released", _ => "observe + released" };
        return set is null ? text : text + " · set " + set;
    }

    public async Task<ReviewResult> ReviewAsync(
        string repositoryUrl,
        PullRequestInfo pr,
        IReadOnlyList<Rule> rules,
        Func<string, ModelInfo> model,
        string? rulesCommit,
        int parallel = 4,
        IProgress<ReviewProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pr);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(model);
        var models = rules.ToDictionary(r => r.Id, r => model(r.Model), StringComparer.Ordinal);

        if (pr.SourceCommit.Length == 0 || pr.TargetCommit.Length == 0)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"pull request {pr.Id} has no merge commits from Azure DevOps yet (merge not computed or in conflict); open it in the web UI and try again"));
        }

        var total = System.Diagnostics.Stopwatch.StartNew();
        progress?.Report(new ReviewProgress(ReviewPhase.Fetching, 0, 0, null));
        cache.EnsureCommit(pr.CloneUrl, pr.TargetRef, pr.TargetCommit);
        cache.EnsureCommit(pr.CloneUrl, pr.SourceRef, pr.SourceCommit);
        var repository = cache.ClonePath(pr.CloneUrl);
        var baseCommit = git.Check(repository, "merge-base", pr.TargetCommit, pr.SourceCommit);
        var changed = git.Check(repository, "diff", "--name-only", "--no-renames", baseCommit, pr.SourceCommit)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var commitFiles = new CommitFiles(git, repository, pr.SourceCommit);
        var tool = new ReadFileTool(commitFiles.Read);
        var list = new ListFolderTool(commitFiles.List);

        var change = new ChangeDiff(git, repository, baseCommit, pr.SourceCommit);
        var skipped = new List<string>();
        var errors = new List<string>();
        var raw = new List<(Rule Rule, Finding Finding)>();
        var runs = new List<RuleRun>();
        decimal? cost = 0m;
        var applicable = rules.Count(r => changed.Any(f => Glob.Matches(r.AppliesTo, f)));
        var finished = 0;
        using var gate = new SemaphoreSlim(parallel);
        var calls = new List<Task>();
        foreach (var rule in rules)
        {
            var files = changed.Where(f => Glob.Matches(rule.AppliesTo, f)).ToList();
            if (files.Count == 0)
            {
                skipped.Add(rule.Id + " (no matching files)");
                lock (raw)
                {
                    runs.Add(new RuleRun(rule.Id, RuleOutcome.NotApplicable, 0, null, 0, 0, 0m) { RuleVersion = rule.Version });
                }

                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            calls.Add(RunAsync(rule, change.Of(files)));
        }

        await Task.WhenAll(calls).ConfigureAwait(false);

        var findings = raw
            .OrderBy(f => f.Rule.Severity)
            .ThenBy(f => f.Rule.Id, StringComparer.Ordinal)
            .ThenBy(f => f.Finding.File, StringComparer.Ordinal)
            .ThenBy(f => f.Finding.Line)
            .Select((f, i) => new ReviewFinding(i + 1, f.Rule.Id, f.Rule.Title, f.Rule.Level, f.Rule.Severity, f.Rule.Status,
                f.Finding.File is null ? null : CaseInput.Normalize(f.Finding.File),
                // The lines of a diagram exist only in its description: the comment belongs to the picture, the quote says where.
                DrawioPng.IsPicture(f.Finding.File) ? null : f.Finding.Line, f.Finding.Message, f.Finding.Fix,
                Code: f.Finding.Code, CodeFound: f.Finding.Code is not null))
            .ToList();
        return new ReviewResult(repositoryUrl, pr.Id, pr.Title, pr.SourceRef, pr.SourceCommit, baseCommit, pr.CloneUrl, rulesCommit,
            rules.Select(r => r.Id).ToList(), skipped, errors, findings, cost,
            runs.OrderBy(r => r.RuleId, StringComparer.Ordinal).ToList(), pr.Author) { Seconds = Math.Round(total.Elapsed.TotalSeconds, 2) };

        async Task RunAsync(Rule rule, string diff)
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var answer = await RuleCall.AskAsync(gateway, models[rule.Id], GymMeasure.SystemPrompt(rule), GymMeasure.UserPrompt(diff),
                    tool, GymMeasure.UsesListFolder(rule) ? list : null, cancellationToken).ConfigureAwait(false);
                var parsed = answer.Findings;
                lock (raw)
                {
                    raw.AddRange(parsed.Select(f => (rule, f)));
                    cost = cost is null || answer.CostUsd is null ? null : cost + answer.CostUsd;
                    runs.Add(new RuleRun(rule.Id, parsed.Count > 0 ? RuleOutcome.Finding : RuleOutcome.Checked, parsed.Count,
                        models[rule.Id].Id, answer.InputTokens, answer.OutputTokens, answer.CostUsd, Math.Round(watch.Elapsed.TotalSeconds, 2)) 
                    {
                        LimitReached = answer.LimitReached,
                        RuleVersion = rule.Version,
                        At = DateTimeOffset.UtcNow,
                    });
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException
                && !cancellationToken.IsCancellationRequested)
            {
                // A call that failed after the model answered has cost money (change fix-lost-rule-answers).
                var spent = ModelSpend.Of(ex);
                lock (raw)
                {
                    errors.Add($"{rule.Id}: {ex.Message}");
                    cost = spent is null ? cost : cost + spent.CostUsd;
                    runs.Add(new RuleRun(rule.Id, RuleOutcome.Error, 0, models[rule.Id].Id, spent?.InputTokens ?? 0, spent?.OutputTokens ?? 0, spent?.CostUsd, Math.Round(watch.Elapsed.TotalSeconds, 2))
                    {
                        RuleVersion = rule.Version,
                        At = DateTimeOffset.UtcNow,
                    });
                }
            }
            finally
            {
                gate.Release();
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                progress?.Report(new ReviewProgress(ReviewPhase.Rules, Interlocked.Increment(ref finished), applicable, rule.Id));
            }
        }
    }

    /// <summary>Start of the line of a comment that names the other places of a group.</summary>
    public const string AlsoAt = "**Also at:** ";

    /// <summary>Start of the line of a comment that names the other rules of a group.</summary>
    public const string AlsoViolates = "**Also violates:** ";

    /// <summary>Other places a comment names; the rest is a number.</summary>
    public const int MaxPlaces = 10;

    /// <summary>Text of the pull request comment for a finding. <paramref name="others"/> are the findings of its group (change
    /// add-finding-groups, D10): their places and rules stand below the fix.</summary>
    public static string Comment(ReviewFinding finding, string? rulesCommit, IReadOnlyList<ReviewFinding>? others = null)
    {
        ArgumentNullException.ThrowIfNull(finding);
        var text = new StringBuilder()
            .Append(Mark(finding.Severity)).Append(" **[").Append(GymClassify.Name(finding.Severity)).Append(" | ").Append(finding.Level).Append("] ")
            .Append(finding.RuleId).Append(' ').Append(finding.RuleTitle).Append("**\n\n");
        if (finding.Code is { Length: > 0 } code)
        {
            // A longer fence than any in the line, so the line cannot end the block.
            var fence = code.Contains("```", StringComparison.Ordinal) ? "``````" : "```";
            text.Append(fence).Append('\n').Append(code).Append('\n').Append(fence).Append("\n\n");
        }

        text.Append(finding.Message).Append('\n');
        if (!string.IsNullOrWhiteSpace(finding.Fix))
        {
            text.Append("\n**Fix:** ").Append(finding.Fix).Append('\n');
        }

        Also(text, finding, others ?? []);

        var commit = rulesCommit is null ? "" : " at " + (rulesCommit.Length > 12 ? rulesCommit[..12] : rulesCommit);
        if (finding.RuleUrl is { } url)
        {
            // With a wiki page the comment links the rule (decision 46).
            return text.Append("\n[Rule ").Append(finding.RuleId).Append(" in the wiki](").Append(url).Append(") · _YAAR · rules").Append(commit).Append('_').ToString();
        }

        return text.Append("\n_YAAR · rule ").Append(finding.RuleId).Append(commit).Append('_').ToString();
    }

    private static void Also(StringBuilder text, ReviewFinding finding, IReadOnlyList<ReviewFinding> others)
    {
        var places = others.Where(o => o.File is not null).Select(Place).Where(p => p != Place(finding)).Distinct(StringComparer.Ordinal).ToList();
        if (places.Count > 0)
        {
            text.Append('\n').Append(AlsoAt).AppendJoin(", ", places.Take(MaxPlaces).Select(p => "`" + p + "`"));
            if (places.Count > MaxPlaces)
            {
                text.Append(CultureInfo.InvariantCulture, $" and {places.Count - MaxPlaces} more");
            }

            text.Append('\n');
        }

        var rules = others.Where(o => o.RuleId != finding.RuleId).DistinctBy(o => o.RuleId, StringComparer.Ordinal).ToList();
        if (rules.Count > 0)
        {
            text.Append('\n').Append(AlsoViolates)
                .AppendJoin(", ", rules.Select(r => r.RuleUrl is { } url ? $"[{r.RuleId} {r.RuleTitle}]({url})" : r.RuleId + " " + r.RuleTitle)).Append('\n');
        }
    }

    /// <summary>"src/A.cs:12", "src/A.cs" without a line, "(no file)".</summary>
    public static string Place(ReviewFinding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return finding.File is null ? "(no file)" : finding.Line is { } line ? string.Create(CultureInfo.InvariantCulture, $"{finding.File}:{line}") : finding.File;
    }

    /// <summary>Coloured mark of a severity at the start of a comment: 🔴 critical, 🟠 major, 🟡 minor (Azure DevOps
    /// comments have no text colour, but show colour emojis).</summary>
    public static string Mark(Severity severity) => severity switch
    {
        Severity.Critical => "\U0001F534",
        Severity.Major => "\U0001F7E0",
        _ => "\U0001F7E1",
    };

    /// <summary>One line per finding: <c>[1] [major | L2] DEMO-001 src/A.cs:11 message</c>.</summary>
    public static string Line(ReviewFinding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return string.Create(CultureInfo.InvariantCulture,
            $"[{finding.Number}] [{GymClassify.Name(finding.Severity)} | {finding.Level}] {finding.RuleId} {Place(finding)} {finding.Message}");
    }
}

/// <summary>Saves and loads review results, one file per repository and pull request.</summary>
public static class ReviewStore
{
    public const string EnvironmentVariable = "YAAR_REVIEWS";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Option, else <c>YAAR_REVIEWS</c>, else <c>&lt;LocalApplicationData&gt;/yaar/reviews</c>.</summary>
    public static string ResolveFolder(string? option, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return !string.IsNullOrWhiteSpace(option) ? option
            : environment(EnvironmentVariable) is { Length: > 0 } fromEnvironment ? fromEnvironment
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yaar", "reviews");
    }

    /// <summary>The review as it is saved (change add-review-transfer uses the same form in its files).</summary>
    public static string ToJson(ReviewResult result) => JsonSerializer.Serialize(result, Options);

    /// <summary>A review read from saved JSON; throws <see cref="JsonException"/> when it is none.</summary>
    public static ReviewResult FromJson(string json) => JsonSerializer.Deserialize<ReviewResult>(json, Options) ?? throw new JsonException("empty review");

    /// <summary>The history file of one source commit, <c>null</c> when the commit gives no name.</summary>
    public static string? HistoryFileOf(string folder, string repositoryUrl, int pullRequest, string sourceCommit)
    {
        var name = new string((sourceCommit ?? "").Where(char.IsAsciiLetterOrDigit).ToArray());
        return name.Length == 0 ? null : Path.Join(HistoryFolderOf(folder, repositoryUrl, pullRequest), name + ".json");
    }

    /// <summary>Keeps the newest <see cref="HistoryLimit"/> reviews of the history of a pull request.</summary>
    public static void TrimHistory(string folder, string repositoryUrl, int pullRequest)
    {
        var history = new DirectoryInfo(HistoryFolderOf(folder, repositoryUrl, pullRequest));
        if (!history.Exists)
        {
            return;
        }

        foreach (var old in history.EnumerateFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).Skip(HistoryLimit))
        {
            old.Delete();
        }
    }

    public static string PathOf(string folder, string repositoryUrl, int pullRequest) =>
        Path.Join(folder, CacheLayout.Key(new Uri(repositoryUrl)) + "-pr" + pullRequest.ToString(CultureInfo.InvariantCulture) + ".json");

    /// <summary>Reviews kept per pull request in the history, one per source commit (change add-report-fixed-before-merge).</summary>
    public const int HistoryLimit = 20;

    /// <summary>Folder of the history of one pull request: <c>&lt;folder&gt;/history/&lt;repository key&gt;-pr&lt;id&gt;</c>.</summary>
    public static string HistoryFolderOf(string folder, string repositoryUrl, int pullRequest) =>
        Path.Join(folder, "history", CacheLayout.Key(new Uri(repositoryUrl)) + "-pr" + pullRequest.ToString(CultureInfo.InvariantCulture));

    /// <summary>Saves the review as the latest of its pull request and keeps a copy per source commit in the history,
    /// so a later report can tell which findings were gone before the merge.</summary>
    public static string Save(string folder, ReviewResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var file = PathOf(folder, result.RepositoryUrl, result.PullRequest);
        Directory.CreateDirectory(folder);
        var json = JsonSerializer.Serialize(result, Options);
        SharedFile.WriteText(file, json);
        SaveHistory(folder, result, json);
        return file;
    }

    /// <summary>Every saved review of a pull request, one per source commit, oldest first; the latest review counts even
    /// when it was saved before the history existed.</summary>
    public static IReadOnlyList<ReviewResult> History(string folder, string repositoryUrl, int pullRequest)
    {
        var found = new List<(ReviewResult Review, DateTime Saved)>();
        var history = HistoryFolderOf(folder, repositoryUrl, pullRequest);
        if (Directory.Exists(history))
        {
            foreach (var file in Directory.EnumerateFiles(history, "*.json"))
            {
                if (Read(file) is { } review)
                {
                    found.Add((review, File.GetLastWriteTimeUtc(file)));
                }
            }
        }

        var latest = PathOf(folder, repositoryUrl, pullRequest);
        if (File.Exists(latest) && Read(latest) is { } last)
        {
            found.RemoveAll(f => string.Equals(f.Review.SourceCommit, last.SourceCommit, StringComparison.OrdinalIgnoreCase));
            found.Add((last, DateTime.MaxValue));
        }

        return [.. found.OrderBy(f => f.Saved).Select(f => f.Review)];
    }

    /// <summary>The latest review of every pull request of a repository with the time it was saved; a damaged file is left out, the next
    /// review writes it again.</summary>
    public static IReadOnlyList<(ReviewResult Review, DateTimeOffset Saved)> Latest(string folder, string repositoryUrl)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var prefix = CacheLayout.Key(new Uri(repositoryUrl)) + "-pr";
        return [.. Directory.EnumerateFiles(folder, prefix + "*.json")
            .Where(f => int.TryParse(Path.GetFileNameWithoutExtension(f)[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out _))
            .Select(f => (Review: Read(f), Saved: (DateTimeOffset)File.GetLastWriteTimeUtc(f)))
            .Where(r => r.Review is not null)
            .Select(r => (r.Review!, r.Saved))];
    }

    private static void SaveHistory(string folder, ReviewResult result, string json)
    {
        var name = new string(result.SourceCommit.Where(char.IsAsciiLetterOrDigit).ToArray());
        if (name.Length == 0)
        {
            return;
        }

        var history = HistoryFolderOf(folder, result.RepositoryUrl, result.PullRequest);
        Directory.CreateDirectory(history);
        SharedFile.WriteText(Path.Join(history, name + ".json"), json);
        TrimHistory(folder, result.RepositoryUrl, result.PullRequest);
    }

    private static ReviewResult? Read(string file)
    {
        try
        {
            return JsonSerializer.Deserialize<ReviewResult>(SharedFile.ReadText(file), Options);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            // A damaged file is left out; the next review writes it again.
            return null;
        }
    }

    public static ReviewResult Load(string folder, string repositoryUrl, int pullRequest)
    {
        var file = PathOf(folder, repositoryUrl, pullRequest);
        if (!File.Exists(file))
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"no review of pull request {pullRequest}; run yaar review run first"));
        }

        try
        {
            return JsonSerializer.Deserialize<ReviewResult>(SharedFile.ReadText(file), Options)
                ?? throw new JsonException("empty file");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"{file}: not a review file", ex);
        }
    }
}
