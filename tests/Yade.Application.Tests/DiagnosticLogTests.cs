using System.Globalization;

namespace Yade.Application.Tests;

/// <summary>The diagnostic log of manager and command line (change add-manager-shell, requirement "Diagnostic log").</summary>
public sealed class DiagnosticLogTests : IDisposable
{
    private readonly string _folder = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Writes_one_file_per_day_with_level_component_source_details_and_exception()
    {
        var time = new FixedTime(new DateTimeOffset(2026, 12, 18, 9, 30, 0, TimeSpan.Zero));
        var log = new DiagnosticLog(_folder, "manager", time);

        log.Info("job", "Model check started");
        log.Write(LogLevel.Error, "job", "Model check failed", new InvalidOperationException("outer", new IOException("inner")), ["line one"]);

        var text = File.ReadAllText(log.FileFor(new DateOnly(2026, 12, 18)));
        Assert.Contains("INFO    manager[", text, StringComparison.Ordinal);
        Assert.Contains("] job: Model check started", text, StringComparison.Ordinal);
        Assert.Contains("ERROR   manager[", text, StringComparison.Ordinal);
        Assert.Contains("    | line one", text, StringComparison.Ordinal);
        Assert.Contains("System.InvalidOperationException: outer", text, StringComparison.Ordinal);
        Assert.Contains("System.IO.IOException: inner", text, StringComparison.Ordinal);
        Assert.EndsWith("yade-2026-12-18.log", log.FileFor(new DateOnly(2026, 12, 18)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Authorization: Bearer abc.def-ghi", "Bearer ***")]
    [InlineData("api_key=sk-synthetic-not-real-0000", "api_key=***")]
    [InlineData("token: 12345", "token: ***")]
    [InlineData("https://user:secret@llm.example.local/v1", "https://***@llm.example.local/v1")]
    [InlineData("pat ghp_syntheticSyntheticSynthetic0000", "pat ***")]
    [InlineData("key 0123456789abcdefghijklmnopqrstuvwxyzabcdefghij", "key ***")]
    public void Masks_secrets(string message, string expected)
    {
        Assert.Contains(expected, DiagnosticLog.Mask(message), StringComparison.Ordinal);
    }

    [Fact]
    public void Keeps_commit_ids_and_paths_readable()
    {
        const string Text = "rules on main (4a61ec5b9c0d1e2f3a4b5c6d7e8f90123456789a) in C:\\path\\to\\rules, 3 tokens";

        Assert.Equal(Text, DiagnosticLog.Mask(Text));
    }

    [Fact]
    public void Prune_deletes_files_older_than_30_days_only()
    {
        var log = new DiagnosticLog(_folder, "cli", new FixedTime(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero)));
        Directory.CreateDirectory(_folder);
        File.WriteAllText(log.FileFor(new DateOnly(2026, 11, 1)), "old");
        File.WriteAllText(log.FileFor(new DateOnly(2026, 12, 1)), "new");
        File.WriteAllText(Path.Join(_folder, "other.txt"), "keep");

        Assert.Equal(1, log.Prune());
        Assert.Equal(new[] { "other.txt", "yade-2026-12-01.log" }, Directory.GetFiles(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Measure_logs_duration_and_rethrows()
    {
        var log = new DiagnosticLog(_folder, "manager");

        Assert.Equal(3, log.Measure("sync", "Sync rules", () => 3));
        Assert.Throws<InvalidOperationException>(() => log.Measure<int>("sync", "Sync rules", () => throw new InvalidOperationException("no network")));

        var text = File.ReadAllText(Directory.GetFiles(_folder).Single());
        Assert.Contains("sync: Sync rules done in", text, StringComparison.Ordinal);
        Assert.Contains("sync: Sync rules failed after", text, StringComparison.Ordinal);
        Assert.Contains("no network", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_log_that_cannot_be_written_does_not_throw()
    {
        var file = Path.Join(_folder, "blocker");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(file, "a file where the folder should be");

        new DiagnosticLog(Path.Join(file, "logs"), "cli").Error("x", "y");
    }

    [Fact]
    public void Folder_is_yade_logs_or_the_variable()
    {
        Assert.Equal("D:\\logs", DiagnosticLog.ResolveFolder(name => name == DiagnosticLog.EnvironmentVariable ? "D:\\logs" : null));
        Assert.EndsWith(Path.Join("yade", "logs"), DiagnosticLog.ResolveFolder(_ => null), StringComparison.Ordinal);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
