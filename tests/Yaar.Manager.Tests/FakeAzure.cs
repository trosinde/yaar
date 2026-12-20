using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Yaar.Manager.Tests;

/// <summary>Fake Azure DevOps: one active pull request 42 into main, records requests; no network.</summary>
internal sealed class FakeAzure(string cloneUrl, string sourceCommit, string targetCommit) : HttpMessageHandler
{
    private readonly List<(HttpMethod Method, string Path)> _requests = [];

    public IReadOnlyList<(HttpMethod Method, string Path)> Requests
    {
        get
        {
            lock (_requests)
            {
                return [.. _requests];
            }
        }
    }

    public string SourceCommit { get; set; } = sourceCommit;

    /// <summary>Lists pull request 42 also as completed, with review threads of invented people (change add-rule-discovery).</summary>
    public bool ReviewThreads { get; set; }

    /// <summary>The rule repository is published as a code wiki.</summary>
    public bool CodeWiki { get; set; }

    private const string Wikis = """{"value":[{"id":"w1","type":"codeWiki","repositoryId":"r1","mappedPath":"/wiki","remoteUrl":"https://devops.example.local/tfs/DefaultCollection/Demo/_wiki/wikis/Rules"}]}""";

    private const string Threads = """
        {"value":[
          {"id":11,"status":"fixed","comments":[{"content":"The catch block swallows the exception; log it at least.","commentType":"text","author":{"displayName":"Zoe Reviewer","uniqueName":"zoe@example.local"}}]},
          {"id":12,"status":"fixed","comments":[{"content":"Bitte keine leeren catch-Blöcke, mindestens loggen.","commentType":"text","author":{"displayName":"Ben Reviewer","uniqueName":"ben@example.local"}}]},
          {"id":13,"status":"active","comments":[{"content":"Answered in the description of this change.","commentType":"text","author":{"displayName":"Demo Author","uniqueName":"author@example.local"}}]}
        ]}
        """;

    private string PullRequest => new JsonObject
    {
        ["pullRequestId"] = 42,
        ["title"] = "Add order worker",
        ["createdBy"] = new JsonObject { ["displayName"] = "Demo Author" },
        ["sourceRefName"] = "refs/heads/feature",
        ["targetRefName"] = "refs/heads/main",
        ["lastMergeSourceCommit"] = new JsonObject { ["commitId"] = SourceCommit },
        ["lastMergeTargetCommit"] = new JsonObject { ["commitId"] = targetCommit },
        ["creationDate"] = DateTimeOffset.UtcNow.AddDays(-2).ToString("o", System.Globalization.CultureInfo.InvariantCulture),
        ["repository"] = new JsonObject { ["remoteUrl"] = cloneUrl },
    }.ToJsonString();

    private string CompletedPullRequest()
    {
        var pr = JsonNode.Parse(PullRequest)!.AsObject();
        pr["closedDate"] = DateTimeOffset.UtcNow.AddDays(-1).ToString("o", System.Globalization.CultureInfo.InvariantCulture);
        return pr.ToJsonString();
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        lock (_requests)
        {
            _requests.Add((request.Method, path));
        }

        var completed = ReviewThreads && path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase)
            && request.RequestUri!.Query.Contains("status=completed", StringComparison.Ordinal);
        var json = ReviewThreads && request.Method == HttpMethod.Get && path.EndsWith("/threads", StringComparison.Ordinal) ? Threads
            : completed ? "{\"value\":[" + CompletedPullRequest() + "]}"
            : CodeWiki && path.EndsWith("/wiki/wikis", StringComparison.Ordinal) ? Wikis
            : CodeWiki && path.EndsWith("/repositories/rules", StringComparison.Ordinal) ? """{"id":"r1"}"""
            : path.EndsWith("/threads", StringComparison.Ordinal) ? """{"id":1}"""
            : path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase) ? "{\"value\":[" + PullRequest + "]}"
            : path.Contains("/pullrequests/", StringComparison.OrdinalIgnoreCase) ? PullRequest
            : """{"defaultBranch":"refs/heads/main"}""";
        return Task.FromResult(Json(json));
    }

    /// <summary>The response goes to the caller, which disposes it.</summary>
    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}

/// <summary>Model calls (host llm.example.local) to the fake models, everything else to the fake Azure DevOps.</summary>
internal sealed class Routing(HttpMessageHandler models, HttpMessageHandler azure) : HttpMessageHandler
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
