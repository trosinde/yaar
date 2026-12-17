using System.Text.Json;
using Yade.Core.Gym;
using Yade.Core.Models;

namespace Yade.Core.Tests;

public class GymReportTests
{
    private static MeasureResult Result()
    {
        var rule = RuleLoader.Load(Repo.Demo()).Rules.Single(r => r.Id == "DEMO-001");
        var cases = ExpectedFindings.Load(Repo.Demo()).For("DEMO-001");
        RunResult Run(bool hit) => new(hit, [], 1000, 100, 0.001m, TimeSpan.FromSeconds(1.5), null);
        var modelA = new ModelResult(
            new ModelInfo("model-a", null, null, new ModelPrice(1m, 1m)),
            cases.Select(c => new CaseResult(c, [Run(true), Run(true), Run(true), Run(true), Run(false)])).ToList(),
            4);
        var modelB = new ModelResult(
            new ModelInfo("model-bb", null, null, null),
            cases.Select(c => new CaseResult(c, [Run(false), Run(false), Run(false), Run(false), Run(false)])).ToList(),
            4);
        return new MeasureResult(rule, 5, cases, [modelA, modelB], new DateTimeOffset(2026, 12, 17, 8, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void View_has_header_model_lines_and_proposal()
    {
        var lines = GymReport.Render(Result());

        Assert.Equal("DEMO-001 No silent catch · 3 cases (dry run only) · 5 runs", lines[0]);
        Assert.Equal(
            "model-a   bad: exception swallowed  ■■■■□  good: exception logged  ■■■■□  good: cancellation during shutdown  ■■■■□  80 %  gate 1 passed  0.015 USD  1.5 s",
            lines[1]);
        Assert.EndsWith("0 %  gate 1 failed  cost unknown  1.5 s", lines[2], StringComparison.Ordinal);
        Assert.Equal("Proposal: model-a", lines[^1]);
    }

    [Fact]
    public void Result_file_is_written_below_evaluation_results()
    {
        using var root = new TempRoot();

        var relative = GymReport.WriteResult(root.Root, Result());

        Assert.Equal("evaluation/results/DEMO-001/20261217-083000.json", relative);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Join(root.Root, relative)));
        Assert.Equal("model-a", json.RootElement.GetProperty("proposal").GetString());
        Assert.Equal(4, json.RootElement.GetProperty("requiredHits").GetInt32());
        var model = json.RootElement.GetProperty("models")[0];
        Assert.True(model.GetProperty("gate1").GetBoolean());
        Assert.Equal(5, model.GetProperty("cases")[0].GetProperty("runs").GetArrayLength());
    }
}
