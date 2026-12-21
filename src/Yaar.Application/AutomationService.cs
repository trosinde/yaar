using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Yaar.Core;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>What may go out under the user's name for an author's pull requests (decision 18).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PostingRule>))]
public enum PostingRule
{
    Allow,
    Ask,
    Block,
}

/// <summary>When a comment last went out for an author.</summary>
public sealed record LastPost(DateTimeOffset At, int PullRequest);

/// <summary>Posting per author (change add-manager-automation, design D1): the default for everyone else, one rule per
/// author display name as Azure DevOps reports it, and the last post per author. Local to the user.</summary>
public sealed record PostingPolicy(PostingRule Default = PostingRule.Ask, IReadOnlyDictionary<string, PostingRule>? Authors = null,
    IReadOnlyDictionary<string, LastPost>? LastPosts = null)
{
    public PostingRule For(string author) =>
        Authors is not null && Authors.TryGetValue(author, out var rule) ? rule : Default;

    public PostingPolicy With(string author, PostingRule rule)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(author);
        var authors = new Dictionary<string, PostingRule>(Authors ?? new Dictionary<string, PostingRule>(), StringComparer.Ordinal)
        {
            [author.Trim()] = rule,
        };
        return this with { Authors = authors };
    }

    public PostingPolicy Without(string author)
    {
        var authors = new Dictionary<string, PostingRule>(Authors ?? new Dictionary<string, PostingRule>(), StringComparer.Ordinal);
        authors.Remove(author);
        return this with { Authors = authors };
    }

    public PostingPolicy Posted(string author, int pullRequest, DateTimeOffset at)
    {
        var posts = new Dictionary<string, LastPost>(LastPosts ?? new Dictionary<string, LastPost>(), StringComparer.Ordinal)
        {
            [author] = new LastPost(at, pullRequest),
        };
        return this with { LastPosts = posts };
    }
}

/// <summary>Reads and writes <c>posting.json</c>.</summary>
public static class PostingStore
{
    public const string FileName = "posting.json";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>The policy in <paramref name="file"/>; the default (everyone Ask) when there is none or it is broken.</summary>
    public static PostingPolicy Load(string file)
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<PostingPolicy>(File.ReadAllText(file), Json) ?? new() : new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public static void Save(string file, PostingPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        SharedFile.WriteText(file, JsonSerializer.Serialize(policy, Json));
    }
}

/// <summary>Options of an automatic run.</summary>
/// <param name="Budget">USD per run; no further pull request starts once it is used. Null or 0: no limit.</param>
public sealed record AutomationOptions(RuleStatus? Status = null, decimal? Budget = null, bool SkipUnchanged = true, string Version = "0.0.0", int Parallel = 4);

/// <summary>Result of an automatic run of one project.</summary>
/// <param name="Usage">What pushing the usage records did; null when nothing was reviewed.</param>
public sealed record AutomationResult(
    string Project, IReadOnlyList<ReviewRunLine> Lines, IReadOnlyList<int> Left, int Posted, int Blocked, int Refused,
    int Waiting, int NewSevere, decimal CostUsd, UsagePush? Usage = null)
{
    public int Reviewed => Lines.Count(l => !l.Skipped);

    public int Skipped => Lines.Count(l => l.Skipped);

    public int Failed => Lines.Count(l => l.Failed);

    /// <summary>"demo: 2 reviewed, 4 unchanged, 1 left (budget) · 3 posted, 1 blocked, 2 waiting · 0.120 USD".</summary>
    public string Summary => string.Create(CultureInfo.InvariantCulture,
        $"{Project}: {Reviewed} reviewed, {Skipped} unchanged{(Left.Count > 0 ? $", {Left.Count} left (budget)" : "")}{(Failed > 0 ? $", {Failed} with errors" : "")} · {Posted} posted, {Blocked} blocked{(Refused > 0 ? $", {Refused} refused (changed)" : "")}, {Waiting} waiting · {CostUsd:0.000} USD");
}

/// <summary>The automatic run of the manager (change add-manager-automation, design D2): reviews the open pull requests
/// of a project like the queue's run, then posts released findings of Allow authors, records released findings of Block
/// authors as skipped and leaves everything else, observe findings always, in the queue.</summary>
public sealed class AutomationService(YaarEnvironment environment)
{
    /// <summary>Runs <paramref name="project"/>; <paramref name="postingFile"/> is <c>posting.json</c>.</summary>
    public AutomationResult Run(Project project, string postingFile, AutomationOptions options, IProgress<ReviewStep>? steps = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(options);
        using var workflow = new ReviewWorkflow(environment, project) { Parallel = options.Parallel };

        // With a YAAR server, reviews of colleagues come first, so nothing is reviewed twice (change add-review-results-sync).
        var sync = ReviewResultsSync.ForUser(environment);
        var shared = sync.Server(project.Name) is not null;
        if (shared)
        {
            sync.SyncAsync(project.Name, [project.Repository], cancel: cancel).GetAwaiter().GetResult();
        }

        var selection = new ReviewSelection(Status: options.Status);
        var open = workflow.PullRequests().Select(r => r.PullRequest).OrderBy(p => p.Id).ToList();
        var lines = new List<ReviewRunLine>();
        var left = new List<int>();
        var spent = 0m;
        foreach (var (pr, index) in open.Select((p, i) => (p, i)))
        {
            cancel.ThrowIfCancellationRequested();
            if (options.Budget is > 0m && spent >= options.Budget)
            {
                left.Add(pr.Id);
                continue;
            }

            var placed = steps is null ? null : new Placed(s => steps.Report(s with { Index = index, Count = open.Count }));
            var line = workflow.Run([pr], selection, options.SkipUnchanged, options.Version, null, placed, cancel)[0];
            lines.Add(line);
            if (!line.Skipped)
            {
                spent += workflow.SavedReview(pr.Id) is { } saved ? ReviewCost.Priced(saved) : 0m;
            }
        }

        if (shared && lines.Any(l => !l.Skipped && !l.Failed))
        {
            sync.SyncAsync(project.Name, [project.Repository], cancel: cancel).GetAwaiter().GetResult();
        }

        var policy = PostingStore.Load(postingFile);
        var reviewed = lines.Where(l => !l.Skipped && !l.Failed).Select(l => l.PullRequest).ToHashSet();
        var authors = open.ToDictionary(p => p.Id, p => p.Author);
        int posted = 0, blocked = 0, refused = 0, waiting = 0, severe = 0;
        foreach (var item in workflow.Queue(open.Select(p => p.Id)))
        {
            var isNew = reviewed.Contains(item.Review.PullRequest);
            if (isNew && item.Finding.Severity is Severity.Critical or Severity.Major)
            {
                severe++;
            }

            var author = authors.GetValueOrDefault(item.Review.PullRequest, "");
            var rule = item.Finding.Status == RuleStatus.Released ? policy.For(author) : PostingRule.Ask;
            switch (rule)
            {
                case PostingRule.Allow:
                    try
                    {
                        workflow.Decide(item, TriageDecision.Post, "automatic: Allow for " + author);
                        policy = policy.Posted(author, item.Review.PullRequest, DateTimeOffset.UtcNow);
                        posted++;
                    }
                    catch (InvalidOperationException)
                    {
                        // The pull request changed since the review: the next run reviews it again.
                        refused++;
                    }

                    break;
                case PostingRule.Block:
                    try
                    {
                        workflow.Decide(item, TriageDecision.Skip, "automatic: Block for " + author);
                        blocked++;
                    }
                    catch (InvalidOperationException)
                    {
                        // Someone decided the finding meanwhile: their decision stays.
                    }

                    break;
                default:
                    waiting++;
                    break;
            }
        }

        if (posted > 0)
        {
            PostingStore.Save(postingFile, policy);
        }

        // The decisions go to the team before a scheduled run ends (change add-shared-triage); what is not shared then goes
        // with the next run.
        try
        {
            workflow.Sharing.Wait(120_000, cancel);
        }
        catch (AggregateException)
        {
            // Kept on this computer as "not shared".
        }

        // One push per run, not per pull request (change add-direct-push, design D1).
        var usage = lines.Any(l => !l.Skipped) ? workflow.CollectUsage() : null;
        return new AutomationResult(project.Name, lines, left, posted, blocked, refused, waiting, severe, spent, usage);
    }

    private sealed class Placed(Action<ReviewStep> report) : IProgress<ReviewStep>
    {
        public void Report(ReviewStep value) => report(value);
    }
}
