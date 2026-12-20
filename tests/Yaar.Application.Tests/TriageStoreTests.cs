namespace Yaar.Application.Tests;

/// <summary>The decision files are shared by the manager, the command line and scheduled runs (change lock-shared-files).</summary>
public sealed class TriageStoreTests : IDisposable
{
    private const string Repository = "https://dev.example.local/tfs/Coll/Demo/_git/app";
    private readonly string _folder = Path.Join(Path.GetTempPath(), "yaar-triage-" + Guid.NewGuid().ToString("N"));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static TriageEntry Entry(int line) =>
        new("0123456789abcdef0123456789abcdef01234567", "DEMO-001", "src/Demo/OrderWorker.cs", line, TriageDecision.Skip, null, DateTimeOffset.UnixEpoch);

    [Fact]
    public void Decisions_made_at_the_same_time_are_all_kept()
    {
        Parallel.For(1, 41, new ParallelOptions { MaxDegreeOfParallelism = 8 }, line => TriageStore.Record(_folder, Repository, 42, Entry(line)));

        Assert.Equal(Enumerable.Range(1, 40), TriageStore.Load(_folder, Repository, 42).Select(e => e.Line!.Value).Order());
    }

    [Fact]
    public void A_damaged_file_is_set_aside_and_not_written_over()
    {
        Directory.CreateDirectory(_folder);
        var file = TriageStore.PathOf(_folder, Repository, 42);
        File.WriteAllText(file, "[{\"RuleId\": \"DEMO");

        Assert.Empty(TriageStore.Load(_folder, Repository, 42));
        TriageStore.Record(_folder, Repository, 42, Entry(1));

        Assert.Equal("[{\"RuleId\": \"DEMO", File.ReadAllText(file + ".damaged"));
        Assert.Single(TriageStore.Load(_folder, Repository, 42));
    }
}
