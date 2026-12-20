using System.Diagnostics;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Yaar.Application;
using Yaar.Web.Data;
using Yaar.Web.Services;

namespace Yaar.Web.Tests;

/// <summary>The database of YAAR Web under parallel use (change fix-web-sqlite-concurrency).</summary>
public sealed class DatabaseConcurrencyTests : IDisposable
{
    private const int Writers = 20;
    private const int Readers = 20;
    private const int PullRequest = 42;
    private const string Repository = "demo-service";

    private readonly string _folder = Path.Join(Path.GetTempPath(), "yaar-web-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public DatabaseConcurrencyTests() => Directory.CreateDirectory(_folder);

    private string DbFile => Path.Join(_folder, "yaar.db");

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The temp folder is cleaned by the system.
        }
    }

    private WebDb Open() => new(new DbContextOptionsBuilder<WebDb>().UseSqlite(WebDb.ConnectionString(DbFile)).Options);

    [Fact]
    public async Task Prepare_switches_to_the_write_ahead_log()
    {
        await using (var db = Open())
        {
            await WebDb.PrepareAsync(db);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        await using (var db = Open())
        {
            // The mode is kept in the file: a new connection reads it without setting it again.
            Assert.Equal("wal", await WebDb.JournalModeAsync(db));
        }
    }

    [Fact]
    public void The_connection_string_waits_for_a_busy_database()
    {
        var builder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(WebDb.ConnectionString(DbFile));
        Assert.Equal(DbFile, builder.DataSource);
        Assert.Equal(WebDb.BusySeconds, builder.DefaultTimeout);
        Assert.True(builder.Pooling);
    }

    [Fact]
    public async Task Twenty_decisions_at_once_are_all_stored()
    {
        WebProject project;
        await using (var db = Open())
        {
            await WebDb.PrepareAsync(db);
            project = new WebProject { Name = "demo", CreatedAt = DateTimeOffset.UtcNow };
            db.Projects.Add(project);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var start = new ManualResetEventSlim(false);
        var cancel = TestContext.Current.CancellationToken;
        var reads = 0;

        void Write(int i)
        {
            start.Wait(cancel);
            using var db = Open();
            var store = new DbTriageStore(db, project, Repository, i + 1, _ => []);
            var entry = new TriageEntry("c0ffee", "DEMO-001", string.Create(CultureInfo.InvariantCulture, $"src/File{i}.cs"), 10 + i,
                TriageDecision.Wrong, "synthetic", DateTimeOffset.UtcNow, By: string.Create(CultureInfo.InvariantCulture, $"reviewer-{i % 4}"));
            store.Record(PullRequest, entry, null);
        }

        void Read()
        {
            start.Wait(cancel);
            for (var round = 0; round < 5; round++)
            {
                using var db = Open();
                _ = new DbTriageStore(db, project, Repository, 0, _ => []).Load(PullRequest).Count;
                Interlocked.Increment(ref reads);
            }
        }

        // Every writer and reader has its own connection, as requests of the server do; a failure fails Task.WhenAll.
        var tasks = Enumerable.Range(0, Writers).Select(i => Task.Run(() => Write(i), cancel))
            .Concat(Enumerable.Range(0, Readers).Select(_ => Task.Run(Read, cancel)))
            .ToList();
        var watch = Stopwatch.StartNew();
        start.Set();
        await Task.WhenAll(tasks);
        watch.Stop();

        TestContext.Current.TestOutputHelper?.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{Writers} parallel decisions and {reads} reads in {watch.ElapsedMilliseconds} ms"));
        Assert.Equal(Readers * 5, reads);
        await using (var db = Open())
        {
            Assert.Equal(Writers, await db.FindingDecisions.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(Writers, await db.AuditEntries.CountAsync(TestContext.Current.CancellationToken));
        }
    }
}
