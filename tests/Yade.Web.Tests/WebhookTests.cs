using System.Text;
using Microsoft.AspNetCore.Http;
using Yade.Web.Services;

namespace Yade.Web.Tests;

public sealed class WebhookTests
{
    private static readonly string[] _repositories = ["https://dev.example.local/tfs/Coll/Demo/_git/app", "https://dev.example.local/tfs/Coll/Demo/_git/lib"];

    private static string Event(string type, string status = "active", string remote = "https://dev.example.local/tfs/Coll/Demo/_git/app", string name = "app") =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            eventType = type,
            resource = new { pullRequestId = 42, title = "Add order worker", status, repository = new { name, remoteUrl = remote } },
        });

    [Fact]
    public void Pull_request_created_or_updated_names_repository_and_id()
    {
        var created = WebhookReceiver.Read(Event("git.pullrequest.created"), _repositories);
        var updated = WebhookReceiver.Read(Event("git.pullrequest.updated", remote: "https://DEV.example.local/tfs/Coll/Demo/_git/app/"), _repositories);
        var byName = WebhookReceiver.Read(Event("git.pullrequest.updated", remote: "https://alias.example.local/x", name: "lib"), _repositories);

        Assert.Null(created.Ignored);
        Assert.Equal((_repositories[0], 42), (created.Repository, created.PullRequest));
        Assert.Equal(_repositories[0], updated.Repository);
        Assert.Equal(_repositories[1], byName.Repository);
    }

    [Theory]
    [InlineData("git.push", "active", "event git.push is not a pull request created or updated")]
    [InlineData("git.pullrequest.updated", "completed", "pull request is completed")]
    public void Other_events_are_ignored(string type, string status, string reason) =>
        Assert.Equal(reason, WebhookReceiver.Read(Event(type, status), _repositories).Ignored);

    [Fact]
    public void Foreign_repository_and_bad_json_are_ignored()
    {
        Assert.Equal("repository is not one of the project's code repositories",
            WebhookReceiver.Read(Event("git.pullrequest.created", remote: "https://dev.example.local/tfs/Coll/Other/_git/x", name: "x"), _repositories).Ignored);
        Assert.Equal("not JSON", WebhookReceiver.Read("{", _repositories).Ignored);
    }

    [Fact]
    public void Secret_as_header_or_basic_auth_password()
    {
        var header = new HeaderDictionary { [WebhookReceiver.SecretHeader] = "s3cret" };
        var basic = new HeaderDictionary { ["Authorization"] = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("azdo:s3cret")) };
        var wrong = new HeaderDictionary { [WebhookReceiver.SecretHeader] = "other" };

        Assert.True(WebhookReceiver.Authorized(header, "s3cret"));
        Assert.True(WebhookReceiver.Authorized(basic, "s3cret"));
        Assert.False(WebhookReceiver.Authorized(wrong, "s3cret"));
        Assert.False(WebhookReceiver.Authorized(new HeaderDictionary(), "s3cret"));
        Assert.False(WebhookReceiver.Authorized(header, ""));
        Assert.Equal(32, WebhookReceiver.NewSecret().Length);
    }
}
