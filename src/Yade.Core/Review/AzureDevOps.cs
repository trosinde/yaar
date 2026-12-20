using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yade.Core.Review;

/// <summary>A pull request as the host reports it.</summary>
/// <param name="CloneUrl">Git URL of the repository, used by the repository cache.</param>
public sealed record PullRequestInfo(
    int Id, string Title, string Author, string SourceRef, string TargetRef, string SourceCommit, string TargetCommit,
    DateTimeOffset Created, string CloneUrl);

/// <summary>A vote on a pull request: a person or a group (<paramref name="IsGroup"/>), the vote (10 approved, 5 approved
/// with suggestions, 0 none, -5 waiting, -10 rejected) and the groups a person voted for.</summary>
public sealed record PullRequestVote(string Name, int Vote, bool IsGroup, IReadOnlyList<string> VotedFor);

/// <summary>A completed pull request with its close date and reviewers (change add-manager-reporting).</summary>
public sealed record CompletedPullRequest(PullRequestInfo PullRequest, DateTimeOffset Closed, IReadOnlyList<PullRequestVote> Reviewers);

/// <summary>A comment thread: its state (active, fixed, wontFix, closed, byDesign, pending) and its first comment, with
/// who wrote that comment (display name and unique name), when, and whether it is a text comment by a person; system
/// threads (votes, policies, merges) and deleted comments are not (change add-rule-discovery).</summary>
public sealed record PullRequestThread(
    int Id, string Status, string FirstComment, string? File = null, int? Line = null,
    string? Author = null, string? AuthorId = null, DateTimeOffset? Published = null, bool IsText = true);

/// <summary>The person signed in to Azure DevOps: display name and identity id (null when unknown).</summary>
public sealed record SignedInUser(string Name, string? Id);

/// <summary>A pull request YADE created: its id, the identity that created it (sets auto-complete) and the project id
/// (reads the policy evaluations) (change add-direct-push).</summary>
public sealed record CreatedPullRequest(int Id, string? CreatedById, string? ProjectId);

/// <summary>Collection, project and repository of an Azure DevOps (Server) repository URL.</summary>
public sealed record AzureDevOpsRepo(Uri CollectionUrl, string Project, string Repository)
{
    /// <summary>Parses <c>https://host[/tfs]/&lt;collection&gt;/&lt;project&gt;/_git/&lt;repository&gt;</c>, also
    /// <c>https://dev.azure.com/&lt;organization&gt;/&lt;project&gt;/_git/&lt;repository&gt;</c>. No credentials in the URL.</summary>
    public static AzureDevOpsRepo Parse(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
        {
            throw new ArgumentException("repository URL: expected https://<server>/<collection>/<project>/_git/<repository>", nameof(url));
        }

        if (uri.UserInfo.Length > 0)
        {
            throw new ArgumentException("repository URL must not contain credentials; use YADE_AZDO_TOKEN or Windows sign-in", nameof(url));
        }

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToList();
        var git = segments.IndexOf("_git");
        if (git < 2 || git != segments.Count - 2)
        {
            throw new ArgumentException("repository URL: expected https://<server>/<collection>/<project>/_git/<repository>", nameof(url));
        }

        var collection = string.Join('/', segments.Take(git - 1).Select(Uri.EscapeDataString));
        return new AzureDevOpsRepo(new Uri(uri.GetLeftPart(UriPartial.Authority) + "/" + collection + "/"), segments[git - 1], segments[git + 1]);
    }

    internal Uri Api(string relative) => new(CollectionUrl,
        Uri.EscapeDataString(Project) + "/_apis/git/repositories/" + Uri.EscapeDataString(Repository) + "/" + relative);

    /// <summary>Git URL of the repository, built from collection, project and repository.</summary>
    public string GitUrl => CollectionUrl + Uri.EscapeDataString(Project) + "/_git/" + Uri.EscapeDataString(Repository);

    internal Uri ProjectApi(string relative) => new(CollectionUrl, Uri.EscapeDataString(Project) + "/_apis/" + relative);

    internal Uri CollectionApi(string relative) => new(CollectionUrl, "_apis/" + relative);

    internal Uri RepositoryApi(string query) => new(CollectionUrl,
        Uri.EscapeDataString(Project) + "/_apis/git/repositories/" + Uri.EscapeDataString(Repository) + "?" + query);
}

/// <summary>Pull requests of an Azure DevOps (Server) repository through its REST API. Signs in with a personal
/// access token when one is given, otherwise with the Windows sign-in of the handler.</summary>
/// <param name="bearer">Send <paramref name="token"/> as a bearer token (the pipeline's <c>System.AccessToken</c>) instead
/// of a personal access token in basic authentication.</param>
public sealed class AzureDevOpsHost(HttpClient http, AzureDevOpsRepo repo, string? token, string apiVersion = AzureDevOpsHost.DefaultApiVersion, bool bearer = false)
{
    public const string DefaultApiVersion = "7.0";
    public const string TokenVariable = "YADE_AZDO_TOKEN";

    /// <summary>The token of the build identity in Azure Pipelines, when the pipeline passes it to the script.</summary>
    public const string PipelineTokenVariable = "SYSTEM_ACCESSTOKEN";

    /// <summary>Active pull requests, only those into <paramref name="targetBranch"/> when it is given.</summary>
    public async Task<IReadOnlyList<PullRequestInfo>> ListActiveAsync(string? targetBranch = null, CancellationToken cancellationToken = default)
    {
        var filter = targetBranch is null ? "" : "&searchCriteria.targetRefName=" + Uri.EscapeDataString(BranchRef(targetBranch));
        var json = await SendAsync(HttpMethod.Get, "pullrequests?searchCriteria.status=active" + filter + "&api-version=" + apiVersion, null, cancellationToken)
            .ConfigureAwait(false);
        return json["value"]?.AsArray().OfType<JsonNode>().Select(Parse).OrderByDescending(p => p.Created).ToList()
            ?? throw new InvalidOperationException("Azure DevOps answered an unexpected pull request list");
    }

    /// <summary>Completed pull requests closed since <paramref name="since"/>, into <paramref name="targetBranch"/> when it
    /// is given; read in pages of 100, at most <paramref name="max"/>.</summary>
    public async Task<IReadOnlyList<CompletedPullRequest>> ListCompletedAsync(
        string? targetBranch, DateTimeOffset since, int max = 1000, CancellationToken cancellationToken = default)
    {
        var filter = targetBranch is null ? "" : "&searchCriteria.targetRefName=" + Uri.EscapeDataString(BranchRef(targetBranch));
        var list = new List<CompletedPullRequest>();
        for (var skip = 0; skip < max; skip += 100)
        {
            var json = await SendAsync(HttpMethod.Get, string.Create(CultureInfo.InvariantCulture,
                $"pullrequests?searchCriteria.status=completed{filter}&$top=100&$skip={skip}&api-version={apiVersion}"), null, cancellationToken).ConfigureAwait(false);
            var page = json["value"]?.AsArray().OfType<JsonNode>().ToList()
                ?? throw new InvalidOperationException("Azure DevOps answered an unexpected pull request list");
            foreach (var pr in page)
            {
                var closed = DateTimeOffset.TryParse(Value(pr["closedDate"]), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var c) ? c : DateTimeOffset.UnixEpoch;
                if (closed >= since)
                {
                    list.Add(new CompletedPullRequest(Parse(pr), closed, Votes(pr["reviewers"])));
                }
            }

            if (page.Count < 100)
            {
                break;
            }
        }

        return [.. list.OrderByDescending(p => p.Closed)];
    }

    /// <summary>The code wiki that publishes <paramref name="mappedPath"/> of this repository: its address and the page
    /// path of the folder inside it. A wiki of exactly that folder wins; otherwise a wiki of a parent folder (for example
    /// the whole repository) is used and the folder becomes part of the page path (owner test 19.12.2026: the wiki was
    /// published, but the link stayed empty). Null when no code wiki covers the folder.</summary>
    public async Task<(string Url, string PagePrefix, string Id)?> CodeWikiAsync(string mappedPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mappedPath);
        var info = await SendAsync(HttpMethod.Get, repo.RepositoryApi("api-version=" + apiVersion), null, cancellationToken).ConfigureAwait(false);
        var id = Value(info["id"]);
        var wikis = await SendAsync(HttpMethod.Get, repo.ProjectApi("wiki/wikis?api-version=" + apiVersion), null, cancellationToken).ConfigureAwait(false);
        var path = "/" + mappedPath.Replace('\\', '/').Trim('/');
        var candidates = (wikis["value"]?.AsArray().OfType<JsonNode>() ?? [])
            .Where(w => string.Equals(Value(w["type"]), "codeWiki", StringComparison.OrdinalIgnoreCase)
                && string.Equals(Value(w["repositoryId"]), id, StringComparison.OrdinalIgnoreCase)
                && Value(w["id"]) is not null)
            .Select(w => (
                Id: Value(w["id"])!,
                Url: Value(w["remoteUrl"]) ?? repo.CollectionUrl + Uri.EscapeDataString(repo.Project) + "/_wiki/wikis/" + Uri.EscapeDataString(Value(w["name"]) ?? Value(w["id"])!),
                Mapped: "/" + (Value(w["mappedPath"]) ?? "").Replace('\\', '/').Trim('/')))
            .ToList();
        if (candidates.FirstOrDefault(c => string.Equals(c.Mapped, path, StringComparison.OrdinalIgnoreCase)) is { Url: not null } exact)
        {
            return (exact.Url, "", exact.Id);
        }

        var parent = candidates
            .Where(c => c.Mapped == "/" || path.StartsWith(c.Mapped + "/", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.Mapped.Length)
            .FirstOrDefault();
        return parent.Url is null ? null : (parent.Url, path[(parent.Mapped == "/" ? 0 : parent.Mapped.Length)..], parent.Id);
    }

    /// <summary>True when the wiki has a page at <paramref name="path"/>, for example <c>/code/DEMO 001</c>; false also when
    /// the server does not answer the question.</summary>
    public async Task<bool> WikiPageExistsAsync(string wikiId, string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wikiId);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            var page = await SendAsync(HttpMethod.Get,
                repo.ProjectApi($"wiki/wikis/{Uri.EscapeDataString(wikiId)}/pages?path={Uri.EscapeDataString(path)}&api-version={apiVersion}"), null, cancellationToken).ConfigureAwait(false);
            return Value(page["path"]) is not null;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>The signed-in identity, token or Windows sign-in: display name and id (change add-shared-triage, design
    /// D6); null when the server names none.</summary>
    public async Task<SignedInUser?> CurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get, repo.CollectionApi("connectionData"), null, cancellationToken).ConfigureAwait(false);
        var user = json["authenticatedUser"];
        var name = Value(user?["providerDisplayName"]) ?? Value(user?["customDisplayName"]);
        return string.IsNullOrWhiteSpace(name) ? null : new SignedInUser(name.Trim(), Value(user?["id"]));
    }

    /// <summary>The comment threads of a pull request.</summary>
    public async Task<IReadOnlyList<PullRequestThread>> ThreadsAsync(int id, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get,
            string.Create(CultureInfo.InvariantCulture, $"pullRequests/{id}/threads?api-version={apiVersion}"), null, cancellationToken).ConfigureAwait(false);
        return json["value"]?.AsArray().OfType<JsonNode>()
            .Select(t =>
            {
                var first = t["comments"]?.AsArray().FirstOrDefault();
                return new PullRequestThread(
                    int.TryParse(Value(t["id"]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0,
                    Value(t["status"]) ?? "unknown",
                    Value(first?["content"]) ?? "",
                    Value(t["threadContext"]?["filePath"])?.TrimStart('/'),
                    int.TryParse(Value(t["threadContext"]?["rightFileStart"]?["line"]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var line) ? line : null,
                    Value(first?["author"]?["displayName"]),
                    Value(first?["author"]?["uniqueName"]) ?? Value(first?["author"]?["id"]),
                    DateTimeOffset.TryParse(Value(first?["publishedDate"]), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var published) ? published : null,
                    IsTextThread(t, first));
            })
            .ToList() ?? [];
    }

    /// <summary>A comment a person wrote: comment type text (1 or "text"), not deleted, and no system thread (Azure DevOps
    /// marks votes, policies and merges with <c>CodeReviewThreadType</c> in the thread properties).</summary>
    private static bool IsTextThread(JsonNode thread, JsonNode? first)
    {
        if (first is null
            || (thread["isDeleted"] is JsonValue d && d.TryGetValue<bool>(out var deleted) && deleted)
            || (first["isDeleted"] is JsonValue c && c.TryGetValue<bool>(out var commentDeleted) && commentDeleted))
        {
            return false;
        }

        if (thread["properties"] is JsonObject properties && properties.ContainsKey("CodeReviewThreadType"))
        {
            return false;
        }

        var type = Value(first["commentType"]);
        return type is null or "1" or "text" or "Text";
    }

    private static List<PullRequestVote> Votes(JsonNode? reviewers) =>
        reviewers?.AsArray().OfType<JsonNode>().Select(r => new PullRequestVote(
            Value(r["displayName"]) ?? "",
            int.TryParse(Value(r["vote"]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0,
            r["isContainer"] is JsonValue container && container.TryGetValue<bool>(out var isGroup) && isGroup,
            r["votedFor"]?.AsArray().OfType<JsonNode>().Select(g => Value(g["displayName"])).OfType<string>().ToList() ?? []))
            .ToList() ?? [];

    /// <summary>Default branch (without <c>refs/heads/</c>) and all branches of the repository.</summary>
    public async Task<(string? DefaultBranch, IReadOnlyList<string> Branches)> BranchesAsync(CancellationToken cancellationToken = default)
    {
        var info = await SendAsync(HttpMethod.Get, repo.RepositoryApi("api-version=" + apiVersion), null, cancellationToken).ConfigureAwait(false);
        var refs = await SendAsync(HttpMethod.Get, "refs?filter=heads/&api-version=" + apiVersion, null, cancellationToken).ConfigureAwait(false);
        var branches = refs["value"]?.AsArray()
            .Select(r => r?["name"]?.GetValue<string>())
            .OfType<string>()
            .Select(ShortName)
            .Order(StringComparer.Ordinal)
            .ToList() ?? [];
        var defaultBranch = info["defaultBranch"]?.GetValue<string>() is { } d ? ShortName(d) : null;
        return (defaultBranch, branches);
    }

    /// <summary><c>main</c> to <c>refs/heads/main</c>.</summary>
    public static string BranchRef(string branch) =>
        branch.StartsWith("refs/", StringComparison.Ordinal) ? branch : "refs/heads/" + branch;

    private static string ShortName(string gitRef) =>
        gitRef.StartsWith("refs/heads/", StringComparison.Ordinal) ? gitRef["refs/heads/".Length..] : gitRef;

    public async Task<PullRequestInfo> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get,
            string.Create(CultureInfo.InvariantCulture, $"pullrequests/{id}?api-version={apiVersion}"), null, cancellationToken).ConfigureAwait(false);
        return Parse(json);
    }

    /// <summary>Posts a comment thread, on a file line when <paramref name="file"/> is given.</summary>
    public async Task PostCommentAsync(int id, string? file, int? line, string text, CancellationToken cancellationToken = default)
    {
        var thread = new JsonObject
        {
            ["comments"] = new JsonArray(new JsonObject { ["parentCommentId"] = 0, ["content"] = text, ["commentType"] = 1 }),
            ["status"] = 1,
        };
        if (file is not null)
        {
            var context = new JsonObject { ["filePath"] = "/" + file.Replace('\\', '/').TrimStart('/') };
            if (line is { } number)
            {
                context["rightFileStart"] = new JsonObject { ["line"] = number, ["offset"] = 1 };
                context["rightFileEnd"] = new JsonObject { ["line"] = number, ["offset"] = 1 };
            }

            thread["threadContext"] = context;
        }

        await SendAsync(HttpMethod.Post,
            string.Create(CultureInfo.InvariantCulture, $"pullRequests/{id}/threads?api-version={apiVersion}"), thread, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Answers a comment thread with <paramref name="reply"/> and closes it – how YADE withdraws a comment whose
    /// decision changed (change add-shared-triage, "Changing a decision").</summary>
    public async Task CloseThreadAsync(int id, int threadId, string reply, CancellationToken cancellationToken = default)
    {
        var comment = new JsonObject { ["parentCommentId"] = 1, ["content"] = reply, ["commentType"] = 1 };
        await SendAsync(HttpMethod.Post,
            string.Create(CultureInfo.InvariantCulture, $"pullRequests/{id}/threads/{threadId}/comments?api-version={apiVersion}"), comment, cancellationToken)
            .ConfigureAwait(false);
        await SendAsync(HttpMethod.Patch,
            string.Create(CultureInfo.InvariantCulture, $"pullRequests/{id}/threads/{threadId}?api-version={apiVersion}"), new JsonObject { ["status"] = "closed" },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Opens a pull request from <paramref name="sourceBranch"/> into <paramref name="targetBranch"/> with the
    /// label <c>yade</c> (change add-direct-push, design D2).</summary>
    public async Task<CreatedPullRequest> CreatePullRequestAsync(
        string sourceBranch, string targetBranch, string title, string description, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceBranch);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetBranch);
        var body = new JsonObject
        {
            ["sourceRefName"] = BranchRef(sourceBranch),
            ["targetRefName"] = BranchRef(targetBranch),
            ["title"] = title,
            ["description"] = description,
            ["labels"] = new JsonArray(new JsonObject { ["name"] = "yade" }),
        };
        var json = await SendAsync(HttpMethod.Post, "pullrequests?api-version=" + apiVersion, body, cancellationToken).ConfigureAwait(false);
        var id = Value(json["pullRequestId"]) is { } raw && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            ? n
            : throw new InvalidOperationException("Azure DevOps answered a new pull request without pullRequestId");
        return new CreatedPullRequest(id, Value(json["createdBy"]?["id"]), Value(json["repository"]?["project"]?["id"]));
    }

    /// <summary>Sets the pull request to complete by itself once its policies pass: squash merge, source branch deleted,
    /// work items left alone. Never bypasses a policy.</summary>
    public async Task SetAutoCompleteAsync(int id, string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var body = new JsonObject
        {
            ["autoCompleteSetBy"] = new JsonObject { ["id"] = userId },
            ["completionOptions"] = new JsonObject
            {
                ["mergeStrategy"] = "squash",
                ["deleteSourceBranch"] = true,
                ["transitionWorkItems"] = false,
            },
        };
        await SendAsync(HttpMethod.Patch, string.Create(CultureInfo.InvariantCulture, $"pullrequests/{id}?api-version={apiVersion}"), body, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>State of a pull request: <c>active</c>, <c>completed</c> or <c>abandoned</c>.</summary>
    public async Task<string> StatusAsync(int id, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get,
            string.Create(CultureInfo.InvariantCulture, $"pullrequests/{id}?api-version={apiVersion}"), null, cancellationToken).ConfigureAwait(false);
        return Value(json["status"]) ?? "unknown";
    }

    /// <summary>Names of the blocking policies of a pull request that are not approved yet, such as "Minimum number of
    /// reviewers" or "Build".</summary>
    public async Task<IReadOnlyList<string>> BlockingPoliciesAsync(string projectId, int id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        var artifact = Uri.EscapeDataString(string.Create(CultureInfo.InvariantCulture, $"vstfs:///CodeReview/CodeReviewId/{projectId}/{id}"));
        var json = await SendAsync(HttpMethod.Get, repo.ProjectApi($"policy/evaluations?artifactId={artifact}&api-version={apiVersion}-preview.1"), null, cancellationToken)
            .ConfigureAwait(false);
        return [.. (json["value"]?.AsArray().OfType<JsonNode>() ?? [])
            .Where(e => e["configuration"]?["isBlocking"] is JsonValue b && b.TryGetValue<bool>(out var blocking) && blocking)
            .Where(e => !string.Equals(Value(e["status"]), "approved", StringComparison.OrdinalIgnoreCase))
            .Select(e => Value(e["configuration"]?["type"]?["displayName"]) ?? "policy")
            .Distinct(StringComparer.Ordinal)];
    }

    private Task<JsonNode> SendAsync(HttpMethod method, string relative, JsonNode? body, CancellationToken cancellationToken) =>
        SendAsync(method, repo.Api(relative), body, cancellationToken);

    private async Task<JsonNode> SendAsync(HttpMethod method, Uri uri, JsonNode? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, uri);
        if (token is not null)
        {
            request.Headers.Authorization = bearer
                ? new AuthenticationHeaderValue("Bearer", token)
                : new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(":" + token)));
        }

        if (body is not null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        }

        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var shown = text.Length > 200 ? text[..200] : text;
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"Azure DevOps answered {(int)response.StatusCode}: {shown}"));
        }

        try
        {
            return JsonNode.Parse(text) ?? throw new JsonException("empty answer");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Azure DevOps answered invalid JSON (sign-in page?)", ex);
        }
    }

    /// <summary>Only id, source and target branch are required; merge commits may be missing while Azure DevOps has
    /// not computed the merge, and the clone URL falls back to the configured repository.</summary>
    private PullRequestInfo Parse(JsonNode pr)
    {
        var id = Value(pr["pullRequestId"]) is { } raw && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            ? n
            : throw new InvalidOperationException("Azure DevOps answered a pull request without pullRequestId");
        string Required(string field) => Value(pr[field])
            ?? throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"Azure DevOps answered pull request {id} without {field}"));

        var created = DateTimeOffset.TryParse(Value(pr["creationDate"]), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var c)
            ? c
            : DateTimeOffset.UnixEpoch;
        return new PullRequestInfo(
            id,
            Value(pr["title"]) ?? "",
            Value(pr["createdBy"]?["displayName"]) ?? "",
            Required("sourceRefName"),
            Required("targetRefName"),
            Value(pr["lastMergeSourceCommit"]?["commitId"]) ?? "",
            Value(pr["lastMergeTargetCommit"]?["commitId"]) ?? "",
            created,
            Value(pr["repository"]?["remoteUrl"]) ?? repo.GitUrl);
    }

    private static string? Value(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text
        : node is JsonValue number && number.TryGetValue<long>(out var l) ? l.ToString(CultureInfo.InvariantCulture)
        : null;
}
