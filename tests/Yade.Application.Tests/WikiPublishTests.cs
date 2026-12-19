using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Yade.Core;
using Yade.Core.Cache;

namespace Yade.Application.Tests;

/// <summary><c>yade rules wiki --publish</c> (change add-wiki-publish): pages, link template from the code wiki, commit
/// and push – with a local bare repository as push target and a fake Azure DevOps that answers the wiki list.</summary>
public sealed class WikiPublishTests : IDisposable
{
    private const string Origin = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/rules";
    private const string WikiUrl = "https://devops.example.local/tfs/DefaultCollection/Demo/_wiki/wikis/Rules";
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _rules;
    private readonly string _bare;
    private readonly GitRunner _git = new();
    private readonly FakeWikis _azure = new();

    public WikiPublishTests()
    {
        _rules = Path.Join(_temp, "rules");
        _bare = Path.Join(_temp, "origin.git");
        var demo = Path.Join(RepositoryRoot(), "demo");
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Join(_rules, Path.GetRelativePath(demo, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        _git.Check(_temp, "init", "--quiet", "--bare", _bare);
        _git.Check(_rules, "init", "--quiet", "-b", "main");
        _git.Check(_rules, "config", "user.name", "YADE Test");
        _git.Check(_rules, "config", "user.email", "test@example.local");
        _git.Check(_rules, "config", "commit.gpgsign", "false");
        _git.Check(_rules, "add", "--all");
        _git.Check(_rules, "commit", "--quiet", "-m", "rules");
        _git.Check(_rules, "remote", "add", "origin", Origin);
        _git.Check(_rules, "remote", "set-url", "--push", "origin", _bare);
        _git.Check(_rules, "push", "--quiet", "origin", "main");
    }

    public void Dispose()
    {
        _azure.Dispose();
        foreach (var file in new DirectoryInfo(_temp).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(_temp, recursive: true);
    }

    private YadeEnvironment Environment() =>
        new(n => n == "YADE_AZDO_TOKEN" ? "synthetic-pat" : null, null, _azure);

    private string Pushed(string format) => _git.Check(_bare, "log", "-1", "--format=" + format, "main");

    [Fact]
    public void Publish_finds_the_code_wiki_sets_the_link_commits_and_pushes()
    {
        _azure.Published = true;

        var result = RuleDocsService.PublishWiki(Environment(), _rules, null);

        Assert.Equal(WikiLink.Found, result.Link);
        Assert.Equal(WikiUrl + "?pagePath=/{category}/{id}", result.PageUrl);
        Assert.Equal(result.PageUrl, RuleLoader.Load(_rules).Config.Wiki.PageUrl);
        Assert.NotNull(result.Committed);
        Assert.Equal(RuleDocsService.PublishMessage, Pushed("%s"));
        Assert.Contains("wiki/README.md", _git.Check(_bare, "show", "--name-only", "--format=", "main"), StringComparison.Ordinal);
        Assert.Contains("yade.json", _git.Check(_bare, "show", "--name-only", "--format=", "main"), StringComparison.Ordinal);

        var again = RuleDocsService.PublishWiki(Environment(), _rules, null);
        Assert.Equal(WikiLink.Kept, again.Link);
        Assert.Null(again.Committed);
    }

    [Fact]
    public void A_code_wiki_of_the_whole_repository_links_the_pages_below_the_folder()
    {
        _azure.Published = true;
        _azure.MappedPath = "/";

        var result = RuleDocsService.PublishWiki(Environment(), _rules, null);

        Assert.Equal(WikiLink.Found, result.Link);
        Assert.Equal(WikiUrl + "?pagePath=/wiki/{category}/{id}", result.PageUrl);
    }

    [Fact]
    public void Findings_reviewed_before_the_link_existed_get_it_when_they_are_posted()
    {
        _azure.Published = true;
        RuleDocsService.PublishWiki(Environment(), _rules, null);
        var rule = RuleLoader.Load(_rules).Rules[0];
        var finding = new Yade.Core.Review.ReviewFinding(1, rule.Id, rule.Title, rule.Level, rule.Severity, rule.Status, "a.cs", 3, "message", null);

        var linked = Assert.Single(ReviewService.WikiLinks([finding], _rules));

        Assert.Equal(RuleLoader.Load(_rules).Config.Wiki.UrlOf(rule), linked.RuleUrl);
        Assert.Same(finding, Assert.Single(ReviewService.WikiLinks([finding], null)));
    }

    [Fact]
    public void The_review_finds_the_code_wiki_without_an_address_in_yade_json_and_writes_nothing()
    {
        _azure.Published = true;

        var wiki = RuleDocsService.FindWiki(Environment(), _rules);

        Assert.Null(wiki.Problem);
        Assert.Equal(WikiUrl + "?pagePath=/{category}/{id}", wiki.Settings.PageUrl);
        Assert.False(wiki.Settings.HyphensAsSpaces);
        Assert.Equal("", _git.Check(_rules, "status", "--porcelain"));
    }

    [Fact]
    public void Page_names_are_asked_from_the_wiki_and_an_older_address_is_corrected()
    {
        _azure.Published = true;
        RuleDocsService.PublishWiki(Environment(), _rules, null);
        var rule = RuleLoader.Load(_rules).Rules.First(r => r.Id == "DEMO-001");
        Assert.EndsWith("/code/DEMO-001", RuleLoader.Load(_rules).Config.Wiki.UrlOf(rule), StringComparison.Ordinal);

        _azure.HyphensAsSpaces = true;
        Assert.EndsWith("/code/DEMO%20001", RuleDocsService.FindWiki(Environment(), _rules).Settings.UrlOf(rule), StringComparison.Ordinal);

        var result = RuleDocsService.PublishWiki(Environment(), _rules, null);
        Assert.Equal(WikiLink.Kept, result.Link);
        Assert.NotNull(result.Committed);
        Assert.EndsWith("/code/DEMO%20001", RuleLoader.Load(_rules).Config.Wiki.UrlOf(rule), StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_code_wiki_the_pages_in_the_rule_repository_are_linked_and_without_pages_the_reason_is_given()
    {
        var none = RuleDocsService.FindWiki(Environment(), _rules);
        Assert.Null(none.Settings.PageUrl);
        Assert.Contains("No code wiki of this repository covers the folder /wiki", none.Problem, StringComparison.Ordinal);

        RuleDocsService.WriteWiki(_rules);
        var rule = RuleLoader.Load(_rules).Rules.First(r => r.Id == "DEMO-001");
        Assert.Equal(Origin + "?path=/wiki/code/DEMO-001.md&version=GBmain&_a=preview", RuleDocsService.FindWiki(Environment(), _rules).Settings.UrlOf(rule));
    }

    [Fact]
    public void Publish_before_the_code_wiki_exists_pushes_the_pages_and_says_what_to_do()
    {
        var result = RuleDocsService.PublishWiki(Environment(), _rules, null);

        Assert.Equal(WikiLink.NotPublished, result.Link);
        Assert.Null(result.PageUrl);
        Assert.Contains("Publish code as wiki", result.Hint, StringComparison.Ordinal);
        Assert.Contains("folder /wiki", result.Hint, StringComparison.Ordinal);
        Assert.Null(RuleLoader.Load(_rules).Config.Wiki.PageUrl);
        Assert.Equal(RuleDocsService.PublishMessage, Pushed("%s"));
        Assert.DoesNotContain("yade.json", _git.Check(_bare, "show", "--name-only", "--format=", "main"), StringComparison.Ordinal);
    }

    [Fact]
    public void Given_page_address_is_checked_and_written()
    {
        var before = File.ReadAllText(Path.Join(_rules, "yade.json"));
        Assert.Throws<ArgumentException>(() => RuleDocsService.PublishWiki(Environment(), _rules, "https://wiki.example.local/rules"));
        Assert.Equal(before, File.ReadAllText(Path.Join(_rules, "yade.json")));

        var result = RuleDocsService.PublishWiki(Environment(), _rules, "https://wiki.example.local/rules/{category}/{id}");

        Assert.Equal(WikiLink.Given, result.Link);
        Assert.Equal("https://wiki.example.local/rules/{category}/{id}", RuleLoader.Load(_rules).Config.Wiki.PageUrl);
        Assert.Empty(_azure.Requests);
        var json = JsonNode.Parse(File.ReadAllText(Path.Join(_rules, "yade.json")))!.AsObject();
        Assert.Equal(new[] { "levels", "defaultModel", "gym", "wiki" }, json.Select(p => p.Key));
    }

    [Fact]
    public void Publish_needs_a_git_work_tree()
    {
        var plain = Path.Join(_temp, "plain");
        Directory.CreateDirectory(plain);

        Assert.Throws<InvalidOperationException>(() => RuleDocsService.PublishWiki(Environment(), plain, null));
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yade.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }

    /// <summary>Answers the repository (id r1) and the wiki list: empty, or a code wiki of r1 mapped to /wiki.</summary>
    private sealed class FakeWikis : HttpMessageHandler
    {
        public bool Published { get; set; }

        /// <summary>The folder the code wiki publishes; "/" for the whole repository.</summary>
        public string MappedPath { get; set; } = "/wiki";

        /// <summary>The wiki names the page of DEMO-001.md "DEMO 001".</summary>
        public bool HyphensAsSpaces { get; set; }

        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add(path);
            var json = path.EndsWith("/wiki/wikis", StringComparison.Ordinal)
                ? Published
                    ? "{\"value\":[{\"type\":\"projectWiki\",\"remoteUrl\":\"https://x.example.local/other\"},{\"type\":\"codeWiki\",\"id\":\"w1\",\"repositoryId\":\"r1\",\"mappedPath\":\"" + MappedPath + "\",\"remoteUrl\":\"" + WikiUrl + "\"}]}"
                    : "{\"value\":[]}"
                : path.Contains("/wiki/wikis/w1/pages", StringComparison.Ordinal)
                    ? HyphensAsSpaces && request.RequestUri.Query.Contains("%20", StringComparison.Ordinal) ? "{\"path\":\"/a page\"}" : "{}"
                : "{\"id\":\"r1\",\"name\":\"rules\"}";
            return Task.FromResult(Json(json));
        }

        /// <summary>The response goes to the caller, which disposes it.</summary>
        private static HttpResponseMessage Json(string json) =>
            new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
