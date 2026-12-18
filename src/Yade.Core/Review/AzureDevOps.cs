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

    internal Uri RepositoryApi(string query) => new(CollectionUrl,
        Uri.EscapeDataString(Project) + "/_apis/git/repositories/" + Uri.EscapeDataString(Repository) + "?" + query);
}

/// <summary>Pull requests of an Azure DevOps (Server) repository through its REST API. Signs in with a personal
/// access token when one is given, otherwise with the Windows sign-in of the handler.</summary>
public sealed class AzureDevOpsHost(HttpClient http, AzureDevOpsRepo repo, string? token, string apiVersion = AzureDevOpsHost.DefaultApiVersion)
{
    public const string DefaultApiVersion = "7.0";
    public const string TokenVariable = "YADE_AZDO_TOKEN";

    /// <summary>Active pull requests, only those into <paramref name="targetBranch"/> when it is given.</summary>
    public async Task<IReadOnlyList<PullRequestInfo>> ListActiveAsync(string? targetBranch = null, CancellationToken cancellationToken = default)
    {
        var filter = targetBranch is null ? "" : "&searchCriteria.targetRefName=" + Uri.EscapeDataString(BranchRef(targetBranch));
        var json = await SendAsync(HttpMethod.Get, "pullrequests?searchCriteria.status=active" + filter + "&api-version=" + apiVersion, null, cancellationToken)
            .ConfigureAwait(false);
        return json["value"]?.AsArray().OfType<JsonNode>().Select(Parse).OrderByDescending(p => p.Created).ToList()
            ?? throw new InvalidOperationException("Azure DevOps answered an unexpected pull request list");
    }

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

    private Task<JsonNode> SendAsync(HttpMethod method, string relative, JsonNode? body, CancellationToken cancellationToken) =>
        SendAsync(method, repo.Api(relative), body, cancellationToken);

    private async Task<JsonNode> SendAsync(HttpMethod method, Uri uri, JsonNode? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, uri);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(":" + token)));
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
