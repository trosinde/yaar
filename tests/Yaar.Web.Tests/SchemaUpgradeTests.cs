using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Yaar.Web.Data;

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

    private WebDb Open() => new(new DbContextOptionsBuilder<WebDb>().UseSqlite($"Data Source={_file}").Options);

    [Fact]
    public async Task A_phase_one_database_gets_the_new_table_and_column()
    {
        await using (var db = Open())
        {
            await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync("DROP TABLE \"FindingDecisions\"", TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Projects\" DROP COLUMN \"AutoReview\"", TestContext.Current.CancellationToken);
        }

        await using (var db = Open())
        {
            await SchemaUpgrade.ApplyAsync(db);
            await SchemaUpgrade.ApplyAsync(db);
            db.Projects.Add(new WebProject { Name = "demo", AutoReview = true, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            db.FindingDecisions.Add(new FindingDecision { ProjectId = db.Projects.Single().Id, Repository = "r", PullRequest = 42, SourceCommit = "c", Number = 1, RuleId = "DEMO-001", Decision = "posted", TestCase = "feedback/DEMO-001/pr42-0000aaaa.md", By = "test", At = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = Open())
        {
            Assert.True((await db.Projects.SingleAsync(TestContext.Current.CancellationToken)).AutoReview);
            Assert.Equal(1, await db.FindingDecisions.CountAsync(TestContext.Current.CancellationToken));
        }
    }
}
