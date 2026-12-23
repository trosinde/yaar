using System.Globalization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Yaar.Application;
using Yaar.Web.Data;
using Yaar.Web.Services;

namespace Yaar.Web.Tests;

/// <summary>Where a rule id leads, by rights (change add-reference-links, D5 and D6). Synthetic rules, no network.</summary>
public sealed class RuleLinksTests : IDisposable
{
    private readonly string _data = Path.Join(Path.GetTempPath(), "yaar-web-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly WebApplicationFactory<Program> _base = new();
    private readonly WebApplicationFactory<Program> _factory;

    public RuleLinksTests()
    {
        _factory = _base.WithWebHostBuilder(b => b.UseSetting(WebPaths.DataVariable, _data).UseSetting(UpdateCheck.SwitchVariable, "false"));
    }

    public void Dispose()
    {
        _factory.Dispose();
        _base.Dispose();
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // SQLite may still hold the file for a moment; the temp folder is cleaned by the system.
        }
    }

    private static Permissions Of(int project, ProjectRole role) => new("id", "name", false, new Dictionary<int, ProjectRole> { [project] = role });

    /// <summary>A project whose rule folder holds the rule DEMO-001; <paramref name="wiki"/> is <c>wiki.pageUrl</c>.</summary>
    private async Task<(IServiceScope Scope, WebProject Project)> Demo(string? wiki, bool fetched = true)
    {
        var scope = _factory.Services.CreateScope();
        var (project, error) = await scope.ServiceProvider.GetRequiredService<ProjectStore>().CreateAsync("demo", "test");
        Assert.Null(error);
        if (fetched)
        {
            var folder = scope.ServiceProvider.GetRequiredService<WorkspaceFactory>().Open(project!).RulesFolder;
            Directory.CreateDirectory(Path.Join(folder, ".git"));
            Directory.CreateDirectory(Path.Join(folder, "rules", "code"));
            File.Copy(Path.Join(Root(), "demo", "rules", "code", "no-silent-catch.md"), Path.Join(folder, "rules", "code", "no-silent-catch.md"));
            await File.WriteAllTextAsync(Path.Join(folder, "yaar.json"), wiki is null ? "{}" : $$"""{ "wiki": { "pageUrl": "{{wiki}}" } }""", TestContext.Current.CancellationToken);
        }

        return (scope, project!);
    }

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir!.FullName;
    }

    [Fact]
    public async Task Admin_gets_the_rule_in_train_and_a_rule_that_is_gone_is_text()
    {
        var (scope, project) = await Demo(wiki: null);
        using var services = scope;
        var links = scope.ServiceProvider.GetRequiredService<RuleLinks>();

        Assert.Equal(("/train/rule?id=DEMO-001", "Open rule DEMO-001"), links.Of(project, Of(project.Id, ProjectRole.ProjectAdmin), "DEMO-001"));
        Assert.Equal((null, "Not in the rule folder any more"), links.Of(project, Of(project.Id, ProjectRole.ProjectAdmin), "GONE-001"));
    }

    [Theory]
    [InlineData("https://wiki.example.local/{category}/{id}", "https://wiki.example.local/code/DEMO-001")]
    [InlineData("javascript:alert({id})", null)]
    [InlineData(null, null)]
    public async Task Reviewer_gets_the_wiki_page_never_a_link_into_train(string? wiki, string? expected)
    {
        var (scope, project) = await Demo(wiki);
        using var services = scope;

        var (href, _) = scope.ServiceProvider.GetRequiredService<RuleLinks>().Of(project, Of(project.Id, ProjectRole.Reviewer), "DEMO-001");

        Assert.Equal(expected, href);
    }

    [Fact]
    public async Task Without_fetched_rules_an_admin_still_has_links_and_a_reviewer_text()
    {
        var (scope, project) = await Demo(wiki: null, fetched: false);
        using var services = scope;
        var links = scope.ServiceProvider.GetRequiredService<RuleLinks>();

        Assert.NotNull(links.Of(project, Of(project.Id, ProjectRole.ProjectAdmin), "DEMO-001").Href);
        Assert.Null(links.Of(project, Of(project.Id, ProjectRole.Reviewer), "DEMO-001").Href);
    }
}
