using System.Globalization;
using System.Text.Json;
using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Review;
using Yaar.Core.Stats;

namespace Yaar.Application;

/// <summary>What publishing gym results or a release did (change add-direct-push, design D2).</summary>
/// <param name="PullRequest">The pull request YAAR opened, null when none was needed or it could not be opened.</param>
/// <param name="Completed">The pull request completed while YAAR waited.</param>
/// <param name="Blocking">Blocking policies that keep the pull request open.</param>
/// <param name="Problem">Why the files stay local; null when nothing went wrong.</param>
/// <param name="NoRemote">The rule folder has no remote <c>origin</c>: there is nowhere to publish to.</param>
public sealed record PublishOutcome(int? PullRequest, bool Completed, IReadOnlyList<string> Blocking, string? Problem, string RuleBranch, bool NoRemote = false)
{
    /// <summary>"Result published to main (pull request 418)", "… waits for Minimum number of reviewers", or why not.</summary>
    public string Text => Describe("Result", "Results");

    /// <summary><see cref="Text"/> for something else than results, for example "Test case", "Test cases".</summary>
    public string Describe(string one, string many) => Problem is not null ? many + " stay local: " + Problem
        : PullRequest is not { } id ? $"{many} already on {RuleBranch}."
        : Completed ? string.Create(CultureInfo.InvariantCulture, $"{one} published to {RuleBranch} (pull request {id}).")
        : Blocking.Count > 0 ? string.Create(CultureInfo.InvariantCulture, $"Pull request {id} into {RuleBranch} waits for: {string.Join(", ", Blocking)}. It completes by itself once they pass.")
        : string.Create(CultureInfo.InvariantCulture, $"Pull request {id} into {RuleBranch} is open and completes by itself.");
}

/// <summary>A pull request YAAR opened into a rule branch, kept in <c>pull-requests.json</c> of the statistics folder
/// until it is completed or abandoned (design D4).</summary>
public sealed record YaarPullRequest(string Repository, int Id, string Title, DateTimeOffset Created, string? Status = null, IReadOnlyList<string>? Blocking = null);

/// <summary>Gym results and releases reach the rule branch through a pull request that completes by itself (change
/// add-direct-push, designs D2 to D4). Never bypasses a policy; the user's rule folder is never committed or pushed.</summary>
public sealed class PublishService(YaarEnvironment environment)
{
    public const string ListFile = "pull-requests.json";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>How long YAAR waits for a pull request to complete; tests set it to zero.</summary>
    public TimeSpan Wait { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Every result file of <paramref name="ruleIds"/> under <c>evaluation/results/</c>: a result that could not
    /// be published before goes with the next one; those already on the rule branch are left out by the publisher.</summary>
    public static IReadOnlyList<string> ResultFiles(string root, IEnumerable<string> ruleIds)
    {
        ArgumentNullException.ThrowIfNull(ruleIds);
        return [.. ruleIds.Distinct(StringComparer.Ordinal).SelectMany(id => GymReport.ResultFiles(root, id))];
    }

    /// <summary>The feedback files (<see cref="ExpectedFindings.FeedbackFolder"/>) that are new or changed in the rule folder.
    /// Committed ones are left out, so a file somebody removed on the rule branch does not come back.</summary>
    public IReadOnlyList<string> FeedbackFiles(string root)
    {
        var status = _environment.Git.RunUntrimmed(root, "status", "--porcelain", "--untracked-files=all", "--", ExpectedFindings.FeedbackFolder);
        return !status.Succeeded ? []
            : [.. status.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r'))
                .Where(l => l.Length > 3 && l[3] != '"' && l[0] != 'D' && l[1] != 'D').Select(l => l[3..].Trim())];
    }

    /// <summary>Feedback files deleted in the rule folder (a test case taken back, change add-shared-triage): tracked files
    /// below <c>feedback/</c> that are gone.</summary>
    public IReadOnlyList<string> DeletedFeedbackFiles(string root)
    {
        var status = _environment.Git.RunUntrimmed(root, "status", "--porcelain", "--", ExpectedFindings.FeedbackFolder);
        return !status.Succeeded ? []
            : [.. status.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r'))
                .Where(l => l.Length > 3 && l[3] != '"' && (l[0] == 'D' || l[1] == 'D')).Select(l => l[3..].Trim())];
    }

    /// <summary>True when the rule folder is a git work tree with a remote <c>origin</c>.</summary>
    public bool HasRemote(string root) =>
        Directory.Exists(root) && _environment.Git.Run(root, "remote", "get-url", "origin") is { Succeeded: true, Output.Length: > 0 };

    /// <summary>Puts <paramref name="files"/> (paths below the rule folder) on a branch, opens a pull request into the
    /// project's rule branch and sets it to complete by itself; waits up to <see cref="Wait"/> for it.</summary>
    public PublishOutcome Publish(Project project, IReadOnlyList<string> files, string title, string description, string? statsFolder = null,
        CancellationToken cancel = default) => Publish(project, files, [], title, description, statsFolder, cancel);

    /// <summary><see cref="Publish(Project, IReadOnlyList{string}, string, string, string?, CancellationToken)"/>, and
    /// <paramref name="removed"/> are deleted on the branch (change add-shared-triage).</summary>
    public PublishOutcome Publish(Project project, IReadOnlyList<string> files, IReadOnlyList<string> removed, string title, string description,
        string? statsFolder = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(files);
        var git = _environment.Git;
        var ruleBranch = project.RulesBranch ?? new RuleRepository(git).CurrentBranch(project.Rules) ?? "main";
        var remote = git.Run(project.Rules, "remote", "get-url", "origin");
        if (!remote.Succeeded || remote.Output.Length == 0)
        {
            return new PublishOutcome(null, false, [], "the rule folder has no remote 'origin'", ruleBranch, NoRemote: true);
        }

        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        PublishedBranch? pushed;
        try
        {
            pushed = new RulePublisher(git, folder).Push(project.Rules, remote.Output, ruleBranch, files, title, DateTimeOffset.UtcNow, removed);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            return new PublishOutcome(null, false, [], ex.Message, ruleBranch);
        }

        if (pushed is null)
        {
            return new PublishOutcome(null, false, [], null, ruleBranch);
        }

        var repository = project.RulesRepository ?? remote.Output;
        try
        {
            using var azure = _environment.ConnectAzure();
            var host = azure.Host(repository);
            var created = host.CreatePullRequestAsync(pushed.Branch, ruleBranch, title, description, cancel).GetAwaiter().GetResult();
            if (created.CreatedById is { } user)
            {
                host.SetAutoCompleteAsync(created.Id, user, cancel).GetAwaiter().GetResult();
            }

            var status = WaitForCompletion(host, created.Id, cancel);
            IReadOnlyList<string> blocking = [];
            if (status != "completed" && created.ProjectId is { } projectId)
            {
                try
                {
                    blocking = host.BlockingPoliciesAsync(projectId, created.Id, cancel).GetAwaiter().GetResult();
                }
                catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
                {
                    // The policy names are a hint; the pull request stays open with auto-complete.
                }
            }

            if (status != "completed")
            {
                Remember(folder, new YaarPullRequest(repository, created.Id, title, DateTimeOffset.UtcNow, status, blocking));
            }

            return new PublishOutcome(created.Id, status == "completed", blocking, null, ruleBranch);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or ArgumentException)
        {
            return new PublishOutcome(null, false, [], $"branch {pushed.Branch} was pushed, but no pull request could be opened: {ex.Message}", ruleBranch);
        }
    }

    private string WaitForCompletion(AzureDevOpsHost host, int id, CancellationToken cancel)
    {
        var until = DateTimeOffset.UtcNow + Wait;
        while (true)
        {
            var status = host.StatusAsync(id, cancel).GetAwaiter().GetResult();
            if (status != "active" || DateTimeOffset.UtcNow >= until)
            {
                return status;
            }

            Task.Delay(TimeSpan.FromSeconds(2), cancel).GetAwaiter().GetResult();
        }
    }

    /// <summary>The pull requests YAAR opened that are still active; completed and abandoned ones are dropped from the
    /// list. Without network the last known state is returned.</summary>
    public IReadOnlyList<YaarPullRequest> Open(string? statsFolder = null, CancellationToken cancel = default)
    {
        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        var list = Load(folder);
        if (list.Count == 0)
        {
            return list;
        }

        var still = new List<YaarPullRequest>();
        try
        {
            using var azure = _environment.ConnectAzure();
            foreach (var pr in list)
            {
                try
                {
                    var status = azure.Host(pr.Repository).StatusAsync(pr.Id, cancel).GetAwaiter().GetResult();
                    if (status == "active")
                    {
                        still.Add(pr with { Status = status });
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or ArgumentException)
                {
                    still.Add(pr);
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            return list;
        }

        Save(folder, still);
        return still;
    }

    private static void Remember(string folder, YaarPullRequest pr)
    {
        var list = Load(folder).Where(p => !(p.Repository == pr.Repository && p.Id == pr.Id)).Append(pr).ToList();
        Save(folder, list);
    }

    private static List<YaarPullRequest> Load(string folder)
    {
        var file = Path.Join(folder, ListFile);
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<List<YaarPullRequest>>(File.ReadAllText(file), Json) ?? [] : [];
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return [];
        }
    }

    private static void Save(string folder, List<YaarPullRequest> list)
    {
        try
        {
            Directory.CreateDirectory(folder);
            SharedFile.WriteText(Path.Join(folder, ListFile), JsonSerializer.Serialize(list, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The list is a convenience of the manager.
        }
    }
}
