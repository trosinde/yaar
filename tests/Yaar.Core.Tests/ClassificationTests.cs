using Yaar.Core.Gym;
using Yaar.Core.Models;

namespace Yaar.Core.Tests;

public sealed class ClassificationTests : IDisposable
{
    private readonly List<IDisposable> _owned = [];

    public void Dispose()
    {
        foreach (var item in _owned)
        {
            item.Dispose();
        }
    }

    private GymClassify Classifier(string answer)
    {
        var http = new HttpClient(new GymFakeEndpoint(["model-a"], (_, _, _) => (200, answer)));
        _owned.Add(http);
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY", new Dictionary<string, ModelPrice>());
        return new GymClassify(new ModelGateway(settings, http, "test-key"));
    }

    private static readonly ModelInfo Model = new("model-a", null, null, null);

    [Fact]
    public void Definitions_are_read_from_yaar_json_with_built_in_fallback()
    {
        using var root = new TempRoot().With("yaar.json", """
            {
              "levels": [ { "id": "L1", "label": "Mechanical", "definition": "Own text.", "examples": ["One."] }, { "id": "L2" } ],
              "severities": [ { "id": "major", "definition": "Own major.", "examples": [] } ]
            }
            """);
        var errors = new List<RuleError>();

        var definitions = YaarConfig.Load(root.Root, errors).Definitions;

        Assert.Empty(errors);
        Assert.Equal("Own text.", definitions.Level("L1").Text);
        Assert.Equal(new[] { "One." }, definitions.Level("L1").Examples);
        Assert.StartsWith("Convention", definitions.Level("L2").Text, StringComparison.Ordinal);
        Assert.Equal("Own major.", definitions.Severity("major").Text);
        Assert.StartsWith("Causes data loss", definitions.Severity("critical").Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_severity_id_is_reported()
    {
        using var root = new TempRoot().With("yaar.json", """{ "severities": [ { "id": "high", "definition": "x" } ] }""");
        var errors = new List<RuleError>();

        YaarConfig.Load(root.Root, errors);

        Assert.Equal("severities: unknown id 'high' (expected critical, major, minor)", Assert.Single(errors).Message);
    }

    [Fact]
    public void Similar_rules_share_tags_and_are_released_or_observed()
    {
        var rules = RuleLoader.Load(Repo.Demo()).Rules;
        var rule = rules.Single(r => r.Id == "DEMO-001") with { Tags = ["demo"] };

        var similar = GymClassify.Similar(rule, rules);

        Assert.All(similar, r => Assert.Contains(r.Status, new[] { RuleStatus.Released, RuleStatus.Observe }));
        Assert.DoesNotContain(similar, r => r.Id == "DEMO-001");
        Assert.True(similar.Count <= GymClassify.MaxSimilar);
    }

    [Fact]
    public async Task Proposal_is_returned()
    {
        var rules = RuleLoader.Load(Repo.Demo());
        var rule = rules.Rules.Single(r => r.Id == "DEMO-001");
        var classifier = Classifier("""{"level":"L2","severity":"major","reason":"Hides failures.","similar":["DEMO-004"]}""");

        var proposal = await classifier.ClassifyAsync(rule, rules.Config, rules.Rules, Model, TestContext.Current.CancellationToken);

        Assert.Equal("L2", proposal.Level);
        Assert.Equal(Severity.Major, proposal.Severity);
        Assert.Equal("Hides failures.", proposal.Reason);
    }

    [Theory]
    [InlineData("""{"level":"L9","severity":"major","reason":"x"}""", "proposed level 'L9'; configured: L1, L2, L3, L4")]
    [InlineData("""{"level":"L2","severity":"high","reason":"x"}""", "proposed severity 'high'; expected critical, major, minor")]
    public async Task Unknown_answer_is_refused(string answer, string message)
    {
        var rules = RuleLoader.Load(Repo.Demo());
        var rule = rules.Rules.Single(r => r.Id == "DEMO-001");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Classifier(answer).ClassifyAsync(rule, rules.Config, rules.Rules, Model, TestContext.Current.CancellationToken));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void System_prompt_holds_definitions_and_similar_rules()
    {
        var rules = RuleLoader.Load(Repo.Demo());

        var prompt = GymClassify.SystemPrompt(rules.Config, rules.Rules.Where(r => r.Id == "DEMO-004").ToList());

        Assert.Contains("- L2: Convention", prompt, StringComparison.Ordinal);
        Assert.Contains("- major: Likely causes a defect", prompt, StringComparison.Ordinal);
        Assert.Contains("- DEMO-004 ", prompt, StringComparison.Ordinal);
    }
}
