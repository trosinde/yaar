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
    public void Result_knows_the_prompt_version_and_holds_no_code()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        var file = Path.Join(root.Root, GymReport.WriteResult(root.Root, GymTestData.Result(root.Root, 5)));
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.AsObject();

        Assert.Equal(GymMeasure.PromptVersion, GymResults.Latest(root.Root, "DEMO-001").PromptVersion);
        Assert.DoesNotContain("\"code\"", json.ToJsonString(), StringComparison.Ordinal);

        json.Remove("promptVersion");
        File.WriteAllText(file, json.ToJsonString());
        Assert.Equal(1, GymResults.Latest(root.Root, "DEMO-001").PromptVersion);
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
        File.AppendAllText(Path.Join(root.Root, "rules", "code", "no-silent-catch.md"), "\nOne more sentence.\n");

        var error = Assert.Throws<InvalidOperationException>(() =>
            GymResults.EnsureCurrent(root.Root, result, "rules/code/no-silent-catch.md", new GitRunner()));

        Assert.Equal("measurement is older than rules/code/no-silent-catch.md; measure again", error.Message);
    }

    [Fact]
    public void Changing_only_release_fields_keeps_the_measurement_current()
    {
        using var root = new TempRoot();
        GymTestData.CopyDemo(root.Root);
        GymReport.WriteResult(root.Root, GymTestData.Result(root.Root, 5));
        var result = GymResults.Latest(root.Root, "DEMO-001");
        var file = Path.Join(root.Root, "rules", "code", "no-silent-catch.md");
        File.WriteAllText(file, RuleFileWriter.SetFields(File.ReadAllText(file),
            [("status", "released"), ("model", "model-b"), ("level", "L3"), ("severity", "critical")]));

        GymResults.EnsureCurrent(root.Root, result, "rules/code/no-silent-catch.md", new GitRunner());
    }

    [Fact]
    public void Fingerprint_ignores_release_fields_and_line_endings_only()
    {
        const string Text = "---\nid: A-1\nstatus: draft\nmodel: m\n---\n\n# A\n\nText.\n";

        var released = Text.Replace("status: draft", "status: released", StringComparison.Ordinal).Replace("model: m", "model: n", StringComparison.Ordinal);

        Assert.Equal(GymResults.RuleFingerprint(Text), GymResults.RuleFingerprint(released));
        Assert.Equal(GymResults.RuleFingerprint(Text), GymResults.RuleFingerprint(Text.Replace("\n", "\r\n", StringComparison.Ordinal)));
        Assert.NotEqual(GymResults.RuleFingerprint(Text), GymResults.RuleFingerprint(Text.Replace("Text.", "Other.", StringComparison.Ordinal)));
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
    public void Release_refused_when_runs_could_not_reach_the_model()
    {
        var stored = new StoredResult("evaluation/results/DEMO-001/x.json", "DEMO-001", DateTimeOffset.UtcNow, 5, 4, null,
            [new StoredModel("model-a", [new StoredCase("bad", Expectation.Finding, 4, 5)], UnavailableRuns: 1)]);

        var error = Assert.Throws<InvalidOperationException>(() => GymResults.CheckGates(stored, "model-a"));

        Assert.Equal("measurement incomplete: 1 runs of model-a could not reach the model; measure again", error.Message);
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
