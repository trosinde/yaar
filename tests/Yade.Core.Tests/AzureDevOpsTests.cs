using System.Text;
using System.Text.Json.Nodes;
using Yade.Core.Review;

namespace Yade.Core.Tests;

/// <summary>Fake Azure DevOps REST API: one active pull request, records requests; no network.</summary>
internal sealed class FakeAzureDevOps(string cloneUrl, string sourceCommit, string targetCommit) : HttpMessageHandler
{
    public List<(HttpMethod Method, string Path, string? Body, string? Authorization)> Requests { get; } = [];

    public string SourceCommit { get; set; } = sourceCommit;

    /// <summary>Fields left out of the pull request, as a real server may do.</summary>
    public IReadOnlyList<string> Without { get; set; } = [];

    public string PullRequest => Shaped(new JsonObject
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
    });

    private string Shaped(JsonObject pr)
    {
        foreach (var field in Without)
        {
            pr.Remove(field);
        }

        return pr.ToJsonString();
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method, request.RequestUri!.PathAndQuery, body, request.Headers.Authorization?.ToString()));
        var path = request.RequestUri.AbsolutePath;
        var json = path.EndsWith("/threads", StringComparison.Ordinal) ? """{"id":1}"""
            : path.EndsWith("/refs", StringComparison.Ordinal) ? """{"value":[{"name":"refs/heads/develop"},{"name":"refs/heads/main"}]}"""
            : path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase) ? "{\"value\":[" + PullRequest + "]}"
            : path.Contains("/pullrequests/", StringComparison.OrdinalIgnoreCase) ? PullRequest
            : """{"defaultBranch":"refs/heads/main"}""";
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}

public sealed class AzureDevOpsTests : IDisposable
{
    private const string Url = "https://devops.example.local/tfs/DefaultCollection/Demo%20Project/_git/app";
    private readonly FakeAzureDevOps _fake = new("file:///repo", new string('a', 40), new string('b', 40));
    private readonly HttpClient _http;

    public AzureDevOpsTests() => _http = new HttpClient(_fake, disposeHandler: false);

    public void Dispose()
    {
        _http.Dispose();
        _fake.Dispose();
    }

    [Theory]
    [InlineData("https://devops.example.local/tfs/DefaultCollection/Demo/_git/app", "https://devops.example.local/tfs/DefaultCollection/", "Demo", "app")]
    [InlineData("https://dev.azure.com/org/Demo/_git/app", "https://dev.azure.com/org/", "Demo", "app")]
    [InlineData("https://devops.example.local/tfs/DefaultCollection/Demo%20Project/_git/my.app", "https://devops.example.local/tfs/DefaultCollection/", "Demo Project", "my.app")]
    public void Repository_url_is_parsed(string url, string collection, string project, string repository)
    {
        var repo = AzureDevOpsRepo.Parse(url);

        Assert.Equal(new Uri(collection), repo.CollectionUrl);
        Assert.Equal(project, repo.Project);
        Assert.Equal(repository, repo.Repository);
    }

    [Theory]
    [InlineData("https://devops.example.local/tfs/DefaultCollection/Demo")]
    [InlineData("https://user:secret@devops.example.local/tfs/C/Demo/_git/app")]
    [InlineData("ftp://devops.example.local/C/Demo/_git/app")]
    public void Bad_repository_url_is_rejected(string url) => Assert.Throws<ArgumentException>(() => AzureDevOpsRepo.Parse(url));

    [Fact]
    public async Task Active_pull_requests_are_listed_with_token()
    {
        var host = new AzureDevOpsHost(_http, AzureDevOpsRepo.Parse(Url), "pat-123");

        var prs = await host.ListActiveAsync(cancellationToken: TestContext.Current.CancellationToken);

        var pr = Assert.Single(prs);
        Assert.Equal(42, pr.Id);
        Assert.Equal("Demo Author", pr.Author);
        Assert.Equal("refs/heads/feature", pr.SourceRef);
        Assert.Equal("file:///repo", pr.CloneUrl);
        var request = Assert.Single(_fake.Requests);
        Assert.Equal("/tfs/DefaultCollection/Demo%20Project/_apis/git/repositories/app/pullrequests?searchCriteria.status=active&api-version=7.0", request.Path);
        Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(":pat-123")), request.Authorization);
    }

    [Fact]
    public async Task Pull_request_without_merge_commits_is_listed()
    {
        _fake.Without = ["lastMergeSourceCommit", "lastMergeTargetCommit", "repository", "creationDate"];
        var host = new AzureDevOpsHost(_http, AzureDevOpsRepo.Parse(Url), "pat-123");

        var pr = Assert.Single(await host.ListActiveAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(42, pr.Id);
        Assert.Equal("", pr.SourceCommit);
        Assert.Equal("", pr.TargetCommit);
        Assert.Equal("https://devops.example.local/tfs/DefaultCollection/Demo%20Project/_git/app", pr.CloneUrl);
    }

    [Fact]
    public async Task Missing_target_branch_is_named()
    {
        _fake.Without = ["targetRefName"];
        var host = new AzureDevOpsHost(_http, AzureDevOpsRepo.Parse(Url), "pat-123");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => host.ListActiveAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("Azure DevOps answered pull request 42 without targetRefName", error.Message);
    }

    [Fact]
    public async Task Comment_is_posted_on_the_file_line()
    {
        var host = new AzureDevOpsHost(_http, AzureDevOpsRepo.Parse(Url), null);

        await host.PostCommentAsync(42, "src/A.cs", 11, "text", TestContext.Current.CancellationToken);

        var request = Assert.Single(_fake.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Null(request.Authorization);
        var body = JsonNode.Parse(request.Body!)!;
        Assert.Equal("/src/A.cs", body["threadContext"]!["filePath"]!.GetValue<string>());
        Assert.Equal(11, body["threadContext"]!["rightFileStart"]!["line"]!.GetValue<int>());
        Assert.Equal("text", body["comments"]![0]!["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Branches_and_default_branch_are_read()
    {
        var host = new AzureDevOpsHost(_http, AzureDevOpsRepo.Parse(Url), null);

        var (defaultBranch, branches) = await host.BranchesAsync(TestContext.Current.CancellationToken);

        Assert.Equal("main", defaultBranch);
        Assert.Equal(new[] { "develop", "main" }, branches);
        Assert.Equal("/tfs/DefaultCollection/Demo%20Project/_apis/git/repositories/app?api-version=7.0", _fake.Requests[0].Path);
    }

    [Fact]
    public async Task Pull_requests_are_filtered_by_target_branch()
    {
        var host = new AzureDevOpsHost(_http, AzureDevOpsRepo.Parse(Url), null);

        await host.ListActiveAsync("main", TestContext.Current.CancellationToken);

        Assert.Contains("searchCriteria.targetRefName=refs%2Fheads%2Fmain", Assert.Single(_fake.Requests).Path, StringComparison.Ordinal);
    }
}
