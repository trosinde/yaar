using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Review;
using Yaar.Web.Data;
using Yaar.Web.Services;

namespace Yaar.Web.Tests;

public sealed class SchemaUpgradeTests : IDisposable
{
    private readonly string _file = Path.Join(Path.GetTempPath(), "yaar-web-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ".db");

    public SchemaUpgradeTests() => Directory.CreateDirectory(Path.GetDirectoryName(_file)!);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            File.Delete(_file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The temp folder is cleaned by the system.
        }
    }

    private WebDb Open() => new(new DbContextOptionsBuilder<WebDb>().UseSqlite(WebDb.ConnectionString(_file)).Options);

    [Fact]
    public async Task A_phase_one_database_gets_the_new_table_and_column()
    {
        await using (var db = Open())
        {
            await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync("DROP TABLE \"FindingDecisions\"", TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync("DROP TABLE \"StoredJobs\"", TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Projects\" DROP COLUMN \"AutoReview\"", TestContext.Current.CancellationToken);
        }

        await using (var db = Open())
        {
            await SchemaUpgrade.ApplyAsync(db);
            await SchemaUpgrade.ApplyAsync(db);
            db.Projects.Add(new WebProject { Name = "demo", AutoReview = true, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            db.FindingDecisions.Add(new FindingDecision { ProjectId = db.Projects.Single().Id, Repository = "r", PullRequest = 42, SourceCommit = "c", Number = 1, RuleId = "DEMO-001", File = "src/A.cs", Line = 11, HasPlace = true, Decision = "posted", TestCase = "feedback/DEMO-001/pr42-0000aaaa.md", By = "test", At = DateTimeOffset.UtcNow });
            db.StoredJobs.Add(new StoredJob { ProjectId = db.Projects.Single().Id, Kind = "gym", RuleId = "DEMO-001", Title = "Measure DEMO-001", Trigger = "Hand", StartedBy = "test", Queued = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = Open())
        {
            Assert.True((await db.Projects.SingleAsync(TestContext.Current.CancellationToken)).AutoReview);
            Assert.Equal(1, await db.FindingDecisions.CountAsync(TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Change unify-finding-decisions: decisions were unique by the finding's number; they get the place of their finding
    /// from the saved review, and one whose review is gone stays as history without counting for anything.</summary>
    [Fact]
    public async Task Decisions_stored_by_number_get_the_place_of_their_finding()
    {
        const string repository = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app";
        var commit = new string('a', 40);
        await using (var db = Open())
        {
            await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync("DROP INDEX \"" + WebDb.DecisionIndex + "\"", TestContext.Current.CancellationToken);
            foreach (var column in new[] { "File", "Line", "Occurrence", "HasPlace", "SharedId", "Shared" })
            {
#pragma warning disable EF1002 // Fixed names of this test.
                await db.Database.ExecuteSqlRawAsync($"ALTER TABLE \"FindingDecisions\" DROP COLUMN \"{column}\"", TestContext.Current.CancellationToken);
#pragma warning restore EF1002
            }

            await db.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX \"IX_FindingDecisions_ProjectId_Repository_PullRequest_SourceCommit_Number\" ON \"FindingDecisions\" (\"ProjectId\", \"Repository\", \"PullRequest\", \"SourceCommit\", \"Number\")", TestContext.Current.CancellationToken);
            db.Projects.Add(new WebProject { Name = "demo", CodeRepositories = repository, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            foreach (var (number, rule) in new[] { (1, "DEMO-001"), (2, "DEMO-009") })
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO FindingDecisions (ProjectId, Repository, PullRequest, SourceCommit, Number, RuleId, Decision, \"By\", At) VALUES (1, {repository}, 42, {commit}, {number}, {rule}, 'skipped', 'vera', '2026-12-20 08:00:00+00:00')", TestContext.Current.CancellationToken);
            }
        }

        var root = Path.Join(Path.GetTempPath(), "yaar-web-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        var finding = new ReviewFinding(1, "DEMO-001", "t", "L1", Severity.Major, RuleStatus.Released, "src/A.cs", 11, "m", null);
        ReviewStore.Save(Path.Join(root, "projects", "demo", "reviews"),
            new ReviewResult(repository, 42, "Add order worker", "refs/heads/feature", commit, commit, repository, null, [], [], [], [finding], null));
        var workspaces = new WorkspaceFactory(new WebPaths(root), new SecretBox(new EphemeralDataProtectionProvider()));
        try
        {
            await using var db = Open();
            await SchemaUpgrade.ApplyAsync(db);

            Assert.Equal(1, await DecisionPlaces.FillAsync(db, workspaces, NullLogger.Instance));
            Assert.Equal(0, await DecisionPlaces.FillAsync(db, workspaces, NullLogger.Instance));

            var project = await db.Projects.SingleAsync(TestContext.Current.CancellationToken);
            var store = new DbTriageStore(db, project, repository, 1, _ => []);
            var entry = Assert.Single(store.Load(42));
            Assert.Equal(("DEMO-001", "src/A.cs", 11, "vera"), (entry.RuleId, entry.File, entry.Line!.Value, entry.By));

            // A new decision replaces the row; the log keeps the old one.
            store.Record(42, entry with { Decision = TriageDecision.Post, By = "admin", Reason = "Correct" }, entry);
            Assert.Equal(("posted", "admin"), Assert.Single(store.Load(42)) is { } now ? (TriageState.WordOf(now.Decision), now.By) : default);
            Assert.Equal("changed finding 1 of pull request 42 in demo from skipped by vera to posted: Correct",
                (await db.AuditEntries.SingleAsync(TestContext.Current.CancellationToken)).What);
            Assert.Equal(2, await db.FindingDecisions.CountAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
