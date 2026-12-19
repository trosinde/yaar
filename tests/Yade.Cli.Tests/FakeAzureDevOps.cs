using System.Text;
using System.Text.Json.Nodes;

namespace Yade.Cli.Tests;

/// <summary>Fake Azure DevOps REST API: one active pull request, records requests; no network.</summary>
internal sealed class FakeAzureDevOps(string cloneUrl, string sourceCommit, string targetCommit) : HttpMessageHandler
{
    public List<(HttpMethod Method, string Path, string? Body, string? Authorization)> Requests { get; } = [];

    public string SourceCommit { get; set; } = sourceCommit;

    /// <summary>Bodies of the threads posted so far; a GET of the threads answers them.</summary>
    public List<string> Posted { get; } = [];

    /// <summary>The pull request list answers 500, as when one pull request cannot be served.</summary>
    public bool PullRequestListFails { get; set; }

    public string PullRequest => new JsonObject
    {
        ["pullRequestId"] = 42,
        ["title"] = "Add order worker",
        ["createdBy"] = new JsonObject { ["displayName"] = "Demo Author" },
        ["sourceRefName"] = "refs/heads/feature",
        ["targetRefName"] = "refs/heads/main",
        ["lastMergeSourceCommit"] = new JsonObject { ["commitId"] = SourceCommit },
        ["lastMergeTargetCommit"] = new JsonObject { ["commitId"] = targetCommit },
        ["creationDate"] = "2026-12-17T08:00:00Z",
        ["repository"] = new JsonObject { ["remoteUrl"] = cloneUrl },
    }.ToJsonString();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method, request.RequestUri!.PathAndQuery, body, request.Headers.Authorization?.ToString()));
        var path = request.RequestUri.AbsolutePath;
        if (PullRequestListFails && path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase))
        {
            return new HttpResponseMessage(System.Net.HttpStatusCode.InternalServerError) { Content = new StringContent("broken list") };
        }

        if (path.EndsWith("/threads", StringComparison.Ordinal) && request.Method == HttpMethod.Get)
        {
            var threads = new JsonArray([.. Posted.Select(t => (JsonNode?)JsonNode.Parse(t))]);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(new JsonObject { ["value"] = threads }.ToJsonString(), Encoding.UTF8, "application/json") };
        }

        if (path.EndsWith("/threads", StringComparison.Ordinal) && body is not null)
        {
            Posted.Add(body);
        }

        var json = path.EndsWith("/threads", StringComparison.Ordinal) ? """{"id":1}"""
            : path.EndsWith("/refs", StringComparison.Ordinal) ? """{"value":[{"name":"refs/heads/develop"},{"name":"refs/heads/main"}]}"""
            : path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase) ? "{\"value\":[" + PullRequest + "]}"
            : path.Contains("/pullrequests/", StringComparison.OrdinalIgnoreCase) ? PullRequest
            : """{"defaultBranch":"refs/heads/main"}""";
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}

/// <summary>Sends model calls to one fake and Azure DevOps calls to the other.</summary>
internal sealed class RoutingHandler(HttpMessageHandler models, HttpMessageHandler azure) : HttpMessageHandler
{
    private readonly HttpMessageInvoker _models = new(models, disposeHandler: false);
    private readonly HttpMessageInvoker _azure = new(azure, disposeHandler: false);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        request.RequestUri!.Host == "llm.example.local"
            ? _models.SendAsync(request, cancellationToken)
            : _azure.SendAsync(request, cancellationToken);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _models.Dispose();
            _azure.Dispose();
        }

        base.Dispose(disposing);
    }
}
