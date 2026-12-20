using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Yaar.Application.Tests;

/// <summary>Fake Azure DevOps for pull requests YAAR opens (change add-direct-push): creates pull request 418, takes
/// the auto-complete, answers its status and the policy evaluations; records requests with their bodies.</summary>
internal sealed class FakePullRequestHost : HttpMessageHandler
{
    public List<(HttpMethod Method, string Path, string? Body)> Requests { get; } = [];

    /// <summary>Status answered for the pull request.</summary>
    public string Status { get; set; } = "completed";

    /// <summary>Blocking policies that are not approved.</summary>
    public IReadOnlyList<string> Blocking { get; set; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method, request.RequestUri!.PathAndQuery, body));
        var path = request.RequestUri.AbsolutePath;
        string json;
        if (path.Contains("/policy/evaluations", StringComparison.Ordinal))
        {
            var list = new JsonArray(Blocking.Select(name => (JsonNode)new JsonObject
            {
                ["status"] = "rejected",
                ["configuration"] = new JsonObject { ["isBlocking"] = true, ["type"] = new JsonObject { ["displayName"] = name } },
            }).Append(new JsonObject
            {
                ["status"] = "approved",
                ["configuration"] = new JsonObject { ["isBlocking"] = true, ["type"] = new JsonObject { ["displayName"] = "Work item linking" } },
            }).Append(new JsonObject
            {
                ["status"] = "rejected",
                ["configuration"] = new JsonObject { ["isBlocking"] = false, ["type"] = new JsonObject { ["displayName"] = "Comment requirements" } },
            }).ToArray());
            json = new JsonObject { ["value"] = list }.ToJsonString();
        }
        else if (request.Method == HttpMethod.Post && path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase))
        {
            json = """{"pullRequestId":418,"status":"active","createdBy":{"id":"user-1","displayName":"Demo User"},"repository":{"project":{"id":"project-1"}}}""";
        }
        else
        {
            json = new JsonObject { ["pullRequestId"] = 418, ["status"] = Status }.ToJsonString();
        }

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
