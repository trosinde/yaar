using System.Globalization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Review;
using Yaar.Web.Services;

namespace Yaar.Web.Tests;

/// <summary>Groups of findings in YAAR Web (change add-finding-groups): one entry, one decision, a place alone. Synthetic findings, no
/// network: Azure DevOps does not answer, so nothing is posted here.</summary>
public sealed class FindingGroupWebTests : IDisposable
{
    private const string Repository = "https://devops.example.invalid/tfs/DefaultCollection/Demo/_git/app";

    private readonly string _data = Path.Join(Path.GetTempPath(), "yaar-web-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly WebApplicationFactory<Program> _base = new();
    private readonly WebApplicationFactory<Program> _factory;

    public FindingGroupWebTests()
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

    private static ReviewFinding Finding(int number, int line, string rule = "DEMO-001") =>
        new(number, rule, "Title of " + rule, "L2", Severity.Major, RuleStatus.Released, "src/A.cs", line, "Message " + number, null);

    private static ReviewResult Review(bool grouped) => new(Repository, 42, "Add order worker", "refs/heads/feature", new string('a', 40), new string('c', 40),
        "https://devops.example.invalid/app", null, [], [], [], [Finding(1, 10), Finding(2, 30), Finding(3, 50, "DEMO-003"), Finding(4, 90)], 0.1m)
    {
        Groups = grouped ? [new([1, 2, 3], "One cause", true)] : null,
    };

    private async Task<(IServiceScope Scope, Yaar.Web.Data.WebProject Project, ReviewBoard Board)> Demo(bool grouped)
    {
        var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ProjectStore>();
        var (project, error) = await store.CreateAsync("demo", "test");
        Assert.Null(error);
        await store.SaveAsync(project!, new ProjectSettingsInput { NewToken = "synthetic-token", CodeRepositories = Repository }, "test");
        ReviewStore.Save(scope.ServiceProvider.GetRequiredService<WorkspaceFactory>().Open(project!).ReviewsFolder, Review(grouped));
        return (scope, project!, scope.ServiceProvider.GetRequiredService<ReviewBoard>());
    }

    [Fact]
    public async Task Group_is_one_entry_and_one_decision_and_a_place_can_be_decided_alone()
    {
        var (services, project, board) = await Demo(grouped: true);
        using var scope = services;
        Assert.Equal(2, await board.UndecidedAsync(project));
        var seen = (await board.FindingsAsync(project, Repository, 42, "vera"))!.Value.Findings;
        Assert.Equal(new[] { 1, 4 }, seen.Select(f => f.Finding.Number));
        Assert.Equal(("One cause", 2), (seen[0].Cause, seen[0].Others.Count));

        var (error, _) = await board.DecideAsync(project, Repository, 42, seen[0].Others[0].Key, TriageDecision.Skip, null, change: false, "vera");
        Assert.Null(error);
        // The group is another one now: the key the person saw before decides nothing any more.
        (error, _) = await board.DecideAsync(project, Repository, 42, seen[0].Key, TriageDecision.Skip, null, change: false, "vera");
        Assert.NotNull(error);

        var now = (await board.FindingsAsync(project, Repository, 42, "vera"))!.Value.Findings;
        Assert.Equal(new[] { "1:3:open", "2::skipped", "4::open" }, now.Select(f => f.Finding.Number + ":" + string.Join(",", f.Others.Select(o => o.Finding.Number)) + ":" + (f.State?.Word ?? "open")));
        (error, var done) = await board.DecideAsync(project, Repository, 42, now[0].Key, TriageDecision.Skip, null, change: false, "vera");
        Assert.Equal((null, "Skipped."), (error, done));
        Assert.Equal(1, await board.UndecidedAsync(project));
    }

    [Fact]
    public async Task Review_from_before_can_be_grouped_and_its_findings_stay_single_until_then()
    {
        var (services, project, board) = await Demo(grouped: false);
        using var scope = services;

        var saved = Assert.Single(await board.SavedAsync(project));

        Assert.True(saved.Review.CanGroup);
        Assert.Equal(4, saved.Review.Findings);
        Assert.Equal(4, await board.UndecidedAsync(project));
    }
}
