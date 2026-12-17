using Yade.Core.Gym;
using Yade.Core.Models;

namespace Yade.Core.Tests;

public sealed class GymMeasureTests : IDisposable
{
    private readonly List<IDisposable> _owned = [];

    private static readonly ModelSettings Settings = new(
        new Uri("https://llm.example.local/v1/"),
        "YADE_API_KEY",
        new Dictionary<string, ModelPrice>
        {
            ["model-a"] = new(2.0m, 8.0m),
            ["model-b"] = new(0.2m, 0.8m),
        });

    private static readonly ModelInfo ModelA = new("model-a", null, null, new ModelPrice(2.0m, 8.0m));
    private static readonly ModelInfo ModelB = new("model-b", null, null, new ModelPrice(0.2m, 0.8m));
    private static readonly ModelInfo ModelC = new("model-c", null, null, null);

    public void Dispose()
    {
        foreach (var item in _owned)
        {
            item.Dispose();
        }
    }

    private static Rule DemoRule() => RuleLoader.Load(Repo.Demo()).Rules.Single(r => r.Id == "DEMO-001");

    private static IReadOnlyList<TestCase> DemoCases() => ExpectedFindings.Load(Repo.Demo()).For("DEMO-001");

    private GymMeasure Measure(Func<string, string, int, (int Status, string Content)> script)
    {
        var endpoint = new GymFakeEndpoint(["model-a", "model-b", "model-c"], script);
        var http = new HttpClient(endpoint);
        _owned.Add(http);
        return new GymMeasure(new ModelGateway(Settings, http, "test-key"));
    }

    private static (int, string) BadOnlySometimes(string user, int call, int hits) =>
        user.Contains("// ignored", StringComparison.Ordinal)
            ? (200, call <= hits ? GymFakeEndpoint.Finding("src/Demo/OrderWorker.cs", 11) : GymFakeEndpoint.NoFindings)
            : (200, GymFakeEndpoint.NoFindings);

    [Fact]
    public async Task Two_models_one_passes_gate_1()
    {
        var measure = Measure((model, user, call) => BadOnlySometimes(user, call, model == "model-a" ? 5 : 2));

        var result = await measure.MeasureAsync(DemoRule(), DemoCases(), [ModelA, ModelB], cancellationToken: TestContext.Current.CancellationToken);

        var a = result.Models.Single(m => m.Model.Id == "model-a");
        var b = result.Models.Single(m => m.Model.Id == "model-b");
        Assert.True(a.PassesGate1);
        Assert.False(b.PassesGate1);
        Assert.Equal(5, a.Cases.Single(c => c.Case.Expect == Expectation.Finding).Hits);
        Assert.Equal(2, b.Cases.Single(c => c.Case.Expect == Expectation.Finding).Hits);
        Assert.Equal(100, a.Percent);
        Assert.Equal("model-a", result.Proposal?.Model.Id);
    }

    [Fact]
    public async Task Cheapest_passing_model_is_proposed()
    {
        var measure = Measure((_, user, call) => BadOnlySometimes(user, call, 4));

        var result = await measure.MeasureAsync(DemoRule(), DemoCases(), [ModelA, ModelB, ModelC], cancellationToken: TestContext.Current.CancellationToken);

        Assert.All(result.Models, m => Assert.True(m.PassesGate1));
        Assert.Equal("model-b", result.Proposal?.Model.Id);
        Assert.Null(result.Models.Single(m => m.Model.Id == "model-c").CostUsd);
        // 15 runs x (1000 input x 0.2 + 100 output x 0.8) / 1,000,000
        Assert.Equal(15 * 0.00028m, result.Models.Single(m => m.Model.Id == "model-b").CostUsd);
    }

    [Fact]
    public async Task Finding_on_a_good_case_is_a_miss_but_keeps_gate_1()
    {
        var measure = Measure((_, _, _) => (200, GymFakeEndpoint.Finding("src/Demo/OrderWorker.cs", 11)));

        var result = await measure.MeasureAsync(DemoRule(), DemoCases(), [ModelA], cancellationToken: TestContext.Current.CancellationToken);

        var model = Assert.Single(result.Models);
        Assert.True(model.PassesGate1);
        Assert.All(model.Cases.Where(c => c.Case.Expect == Expectation.Clean), c => Assert.Equal(0, c.Hits));
        Assert.Equal(33, model.Percent);
    }

    [Fact]
    public async Task Failed_call_is_a_miss_with_its_message()
    {
        var measure = Measure((_, user, call) => call == 1 && user.Contains("// ignored", StringComparison.Ordinal)
            ? (500, "")
            : BadOnlySometimes(user, call, 5));

        var result = await measure.MeasureAsync(DemoRule(), DemoCases(), [ModelA], cancellationToken: TestContext.Current.CancellationToken);

        var bad = Assert.Single(result.Models).Cases.Single(c => c.Case.Expect == Expectation.Finding);
        Assert.Equal(4, bad.Hits);
        Assert.True(result.Models[0].PassesGate1);
        Assert.StartsWith("model endpoint answered 500", Assert.Single(bad.Runs, r => r.Error is not null).Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_model_passing_means_no_proposal()
    {
        var measure = Measure((_, _, _) => (200, GymFakeEndpoint.NoFindings));

        var result = await measure.MeasureAsync(DemoRule(), DemoCases(), [ModelA, ModelB], runs: 3, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Null(result.Proposal);
        Assert.Equal(3, result.Models[0].Cases[0].Runs.Count);
    }

    [Fact]
    public void Defined_model_set_plus_the_rule_model()
    {
        var rule = DemoRule() with { Model = "model-c" };

        Assert.Equal(new[] { "model-a", "model-b", "model-c" }, GymMeasure.SelectModels(rule, new GymSettings(1, 1, ["model-a", "model-b"]), null));
    }

    [Fact]
    public void Command_line_models_win()
    {
        var rule = DemoRule();

        Assert.Equal(new[] { "model-b" }, GymMeasure.SelectModels(rule, new GymSettings(1, 1, ["model-a"]), ["model-b"]));
    }

    [Fact]
    public void Without_set_only_the_rule_model() =>
        Assert.Equal(new[] { DemoRule().Model }, GymMeasure.SelectModels(DemoRule(), GymSettings.Default, null));

    [Theory]
    [InlineData(5, 4)]
    [InlineData(10, 8)]
    [InlineData(3, 3)]
    [InlineData(1, 1)]
    public void Required_hits_are_80_percent_rounded_up(int runs, int required) =>
        Assert.Equal(required, GymMeasure.RequiredHits(runs));

    [Fact]
    public void System_prompt_holds_the_rule_and_the_format()
    {
        var prompt = GymMeasure.SystemPrompt(DemoRule());

        Assert.Contains("# Rule DEMO-001: No silent catch", prompt, StringComparison.Ordinal);
        Assert.Contains("## Fail when", prompt, StringComparison.Ordinal);
        Assert.Contains(Findings.Format, prompt, StringComparison.Ordinal);
    }
}
