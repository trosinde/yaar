using Yade.Core.Cache;
using Yade.Core.Gym;

namespace Yade.Core.Tests;

public class GymResultsTests
{
    [Fact]
    public void Newest_result_wins()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        GymReport.WriteResult(root.Root, GymTestData.Result(root.Root, 2, started: new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero)));
        GymReport.WriteResult(root.Root, GymTestData.Result(root.Root, 5, started: new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.Zero)));

        var result = GymResults.Latest(root.Root, "DEMO-001");

        Assert.Equal("evaluation/results/DEMO-001/20261202-080000.json", result.RelativePath);
        Assert.Equal(5, result.Models[0].Cases.Single(c => c.Expect == Expectation.Finding).Hits);
        Assert.Equal("model-a", result.Proposal);
        Assert.Equal(4, result.RequiredHits);
    }

    [Fact]
    public void No_result_is_reported()
    {
        using var root = new TempRoot();

        var error = Assert.Throws<InvalidOperationException>(() => GymResults.Latest(root.Root, "DEMO-001"));

        Assert.Equal("no measurement for DEMO-001; run yade gym measure first", error.Message);
    }

    [Fact]
    public void Result_older_than_the_rule_is_stale()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        GymReport.WriteResult(root.Root, GymTestData.Result(root.Root, 5, started: DateTimeOffset.UtcNow.AddHours(-1)));
        var result = GymResults.Latest(root.Root, "DEMO-001");
        // File.Copy keeps the source's time on Windows: set the rule's change time explicitly.
        File.SetLastWriteTimeUtc(Path.Join(root.Root, "rules", "code", "no-silent-catch.md"), DateTime.UtcNow);

        var error = Assert.Throws<InvalidOperationException>(() =>
            GymResults.EnsureCurrent(root.Root, result, "rules/code/no-silent-catch.md", new GitRunner()));

        Assert.Equal("measurement is older than rules/code/no-silent-catch.md; measure again", error.Message);
    }

    [Fact]
    public void Release_refused_at_3_of_5()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        GymReport.WriteResult(root.Root, GymTestData.Result(root.Root, 3));

        var error = Assert.Throws<InvalidOperationException>(() => GymResults.CheckGates(GymResults.Latest(root.Root, "DEMO-001"), "model-a"));

        Assert.Equal("gate 1 failed: 'bad: exception swallowed' hit 3 of 5 (needs 4)", error.Message);
    }

    [Fact]
    public void False_positive_fails_gate_2()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        GymReport.WriteResult(root.Root, GymTestData.Result(root.Root, 5, goodHits: 3));

        var error = Assert.Throws<InvalidOperationException>(() => GymResults.CheckGates(GymResults.Latest(root.Root, "DEMO-001"), null));

        Assert.Equal("gate 2 failed: 'good: exception logged' had a finding in 2 of 5 runs", error.Message);
    }

    [Fact]
    public void Unmeasured_model_is_refused()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        GymReport.WriteResult(root.Root, GymTestData.Result(root.Root, 5));

        var error = Assert.Throws<InvalidOperationException>(() => GymResults.CheckGates(GymResults.Latest(root.Root, "DEMO-001"), "model-x"));

        Assert.Equal("model model-x was not measured", error.Message);
    }

    [Fact]
    public void Proposal_is_used_without_a_model()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        GymReport.WriteResult(root.Root, GymTestData.Result(root.Root, 4));

        Assert.Equal("model-a", GymResults.CheckGates(GymResults.Latest(root.Root, "DEMO-001"), null).Id);
    }
}
