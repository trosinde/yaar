using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Review;

namespace Yaar.Application.Tests;

/// <summary>Rule candidates from review comments without OpenCode (change add-comment-analysis, decision 118): a fake model
/// reads invented comments in German and English, groups them, writes a draft rule and a case. Synthetic data only.</summary>
public sealed class CommentAnalysisServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 21);

    private readonly ReviewFixture _fixture = new();
    private readonly FakeModel _model = new();

    public CommentAnalysisServiceTests()
    {
        _fixture.Variables[DiscoveryService.FolderVariable] = Path.Join(_fixture.Root, "discovery");
        var folder = Path.Join(_fixture.Root, "discovery", "demo");
        Directory.CreateDirectory(folder);
        DiscoveredComment[] comments =
        [
            new(40, 11, "/src/Demo/Prices.cs", 12, "a1", "fixed", "Please use a named constant instead of 0.19 here.", null),
            new(40, 12, "/src/Demo/Prices.cs", 30, "a1", "active", "Magische Zahl – bitte als Konstante benennen.", null),
            new(41, 13, "/src/Demo/Stock.cs", 8, "b1", "fixed", "What does 42 mean? Give the number a name.", null),
            new(41, 14, "/src/Demo/OrderWorker.cs", 11, "b1", "fixed", "The catch block swallows the exception; log it at least.", null),
            new(41, 15, null, null, "b1", "closed", "Thanks, this reads much better now.", null),
        ];
        File.WriteAllLines(Path.Join(folder, DiscoveryService.CommentsFile), comments.Select(c => JsonSerializer.Serialize(c, JsonSerializerOptions.Web)));
    }

    public void Dispose()
    {
        _model.Dispose();
        _fixture.Dispose();
    }

    private CommentAnalysisService Service() => new(new YaarEnvironment(_fixture.Variables.GetValueOrDefault, null, _model));

    [Fact]
    public void Estimate_counts_one_call_per_package_and_category_before_any_call()
    {
        var estimate = Service().Estimate(_fixture.Project);

        Assert.Equal(5, estimate.Comments);
        Assert.Equal("gpt-4.1-mini", estimate.Model);
        Assert.True(estimate.Cost.Calls >= 2);
        Assert.True(estimate.Tokens > 0);
        Assert.Equal(0, _model.Calls);
    }

    [Fact]
    public void Analysis_groups_equal_problems_and_checks_them_against_the_rules()
    {
        var analysis = Service().Analyze(_fixture.Project, Now, cancel: TestContext.Current.CancellationToken);

        Assert.Equal(5, analysis.Comments);
        Assert.Equal(4, analysis.Problems);
        var magic = Assert.Single(analysis.Of(CandidateKind.New));
        Assert.Equal("c1", magic.Key);
        Assert.Equal("Name magic numbers", magic.Title);
        Assert.Equal(new[] { 0, 1, 2 }, magic.Comments);
        Assert.Equal(2, magic.PullRequests);
        Assert.Equal(2, magic.Fixed);
        var covered = Assert.Single(analysis.Of(CandidateKind.Covered));
        Assert.Equal("DEMO-001", covered.CoveredBy);
        Assert.Equal(2, _model.Calls);

        var file = File.ReadAllText(Path.Join(_fixture.Root, "discovery", "demo", CommentAnalysisService.CandidatesFile));
        Assert.DoesNotContain("Reviewer", file, StringComparison.Ordinal);
        Assert.DoesNotContain("example.local", file, StringComparison.Ordinal);
        Assert.Equal("Name magic numbers", Service().Load(_fixture.Project)!.Candidates[0].Title);
        Assert.True(magic.Suggested);
        Assert.Equal(magic.Problem, magic.Explanation);
    }

    [Fact]
    public void A_problem_another_tool_finds_exactly_says_so_and_is_not_ticked()
    {
        _model.Tool = "analyzer";
        Service().Analyze(_fixture.Project, Now, cancel: TestContext.Current.CancellationToken);

        var magic = Service().Load(_fixture.Project)!.Candidates[0];

        Assert.Equal(CandidateKind.New, magic.Kind);
        Assert.Equal("an analyzer", magic.BetterTool);
        Assert.False(magic.Suggested);
        Assert.EndsWith("Better checked by an analyzer than by a rule.", magic.Explanation, StringComparison.Ordinal);
    }

    [Fact]
    public void A_draft_is_an_english_rule_with_a_synthetic_bad_and_good_case()
    {
        var service = Service();
        service.Analyze(_fixture.Project, Now, cancel: TestContext.Current.CancellationToken);

        var result = service.CreateDrafts(_fixture.Project, ["c1"], Today, cancel: TestContext.Current.CancellationToken);

        var draft = Assert.Single(result.Drafts);
        Assert.Empty(result.Problems);
        Assert.Equal("DEMO-006", draft.RuleId);
        Assert.Equal("rules/code/name-magic-numbers.md", draft.RuleFile);
        var rule = Assert.Single(RuleLoader.Load(_fixture.Rules).Rules, r => r.Id == "DEMO-006");
        Assert.Equal(RuleStatus.Draft, rule.Status);
        Assert.Equal("L1", rule.Level);
        Assert.Contains("review comments (rule discovery, 2026-12-21)", rule.Sources);
        var cases = ExpectedFindings.Load(_fixture.Rules).For("DEMO-006");
        Assert.Equal(1, cases.Count(c => c.Expect == Expectation.Finding));
        Assert.Equal(1, cases.Count(c => c.Expect == Expectation.Clean));
        Assert.Null(ExpectedFindings.CheckMinimum("DEMO-006", cases, RuleConfigFile.Load(_fixture.Rules).Gym));
        var text = File.ReadAllText(Path.Join(_fixture.Rules, draft.RuleFile));
        Assert.DoesNotContain("Magische", text, StringComparison.Ordinal);
        Assert.Contains("docs/constants.md", rule.Sections["Context"], StringComparison.Ordinal);
        Assert.DoesNotContain(service.Load(_fixture.Project)!.Candidates, c => c.Key == "c1");
    }

    [Fact]
    public void A_covered_candidate_becomes_a_case_of_its_rule_not_a_draft()
    {
        var service = Service();
        service.Analyze(_fixture.Project, Now, cancel: TestContext.Current.CancellationToken);
        var before = ExpectedFindings.Load(_fixture.Rules).For("DEMO-001").Count;

        var refused = service.CreateDrafts(_fixture.Project, ["c2"], Today, cancel: TestContext.Current.CancellationToken);
        var added = service.AddAsCases(_fixture.Project, ["c2"], Today, cancel: TestContext.Current.CancellationToken);

        Assert.Empty(refused.Drafts);
        Assert.Contains("DEMO-001 already checks it", Assert.Single(refused.Problems), StringComparison.Ordinal);
        var added1 = Assert.Single(added.Cases);
        Assert.Equal("DEMO-001", added1.RuleId);
        Assert.Equal(before + 1, ExpectedFindings.Load(_fixture.Rules).For("DEMO-001").Count);
    }

    [Fact]
    public void A_skipped_candidate_is_noted_in_the_rule_repository_and_left_out_later()
    {
        var service = Service();
        service.Analyze(_fixture.Project, Now, cancel: TestContext.Current.CancellationToken);

        var skipped = service.Skip(_fixture.Project, ["c1"], Today);
        var again = service.Analyze(_fixture.Project, Now, cancel: TestContext.Current.CancellationToken);

        Assert.Equal("Name magic numbers", Assert.Single(skipped));
        Assert.Contains("- Name magic numbers (skipped 2026-12-21)", File.ReadAllText(Path.Join(_fixture.Rules, CommentAnalysisService.SkippedFile)), StringComparison.Ordinal);
        Assert.Equal(1, again.Skipped);
        Assert.DoesNotContain(again.Candidates, c => c.Title == "Name magic numbers");
    }

    [Fact]
    public void Without_collected_comments_the_analysis_stops_before_a_call()
    {
        File.Delete(Path.Join(_fixture.Root, "discovery", "demo", DiscoveryService.CommentsFile));

        Assert.Throws<InvalidOperationException>(() => Service().Analyze(_fixture.Project, Now, cancel: TestContext.Current.CancellationToken));
        Assert.Equal(0, _model.Calls);
    }

    /// <summary>A model that answers each prompt of the analysis with fixed JSON for the comments above.</summary>
    private sealed class FakeModel : HttpMessageHandler
    {
        private int _calls;

        public int Calls => _calls;

        /// <summary>What the grouping names as the right tool for the first candidate.</summary>
        public string Tool { get; set; } = "rule";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
            {
                var list = JsonSerializer.Serialize(new { data = new[] { new { id = "gpt-4.1-mini" }, new { id = "model-a" }, new { id = "model-b" } } });
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(list) };
            }

            Interlocked.Increment(ref _calls);
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            var system = body["messages"]![0]!["content"]!.GetValue<string>();
            var answer = system.StartsWith("You read review comments", StringComparison.Ordinal)
                ? (object)new
                {
                    comments = new object[]
                    {
                        new { index = 0, kind = "problem", problem = "A magic number is used instead of a named constant.", category = "code", level = "L1", rule = (string?)null },
                        new { index = 1, kind = "problem", problem = "A magic number should be a named constant.", category = "code", level = "L1", rule = (string?)null },
                        new { index = 2, kind = "problem", problem = "A number without a name is used.", category = "code", level = "L2", rule = (string?)null },
                        new { index = 3, kind = "problem", problem = "A catch block swallows the exception.", category = "code", level = "L2", rule = (string?)"DEMO-001" },
                        new { index = 4, kind = "praise", problem = "", category = "code", level = "L1", rule = (string?)null },
                    },
                }
                : system.StartsWith("You get problems", StringComparison.Ordinal)
                ? (object)new
                {
                    candidates = new object[]
                    {
                        new { title = "Name magic numbers", problem = "Numbers with a meaning need a named constant.", comments = new[] { 0, 1, 2 }, tool = Tool },
                        new { title = "No silent catch", problem = "A catch block swallows the exception.", comments = new[] { 3 }, tool = "rule" },
                    },
                }
                : system.StartsWith("You write a code review rule", StringComparison.Ordinal)
                ? (object)new
                {
                    title = "Name magic numbers",
                    objective = "Numbers with a meaning need a named constant. Readers otherwise guess what they mean.",
                    instructions = new[] { "Check added numeric literals other than 0 and 1." },
                    pass = new[] { "Every meaningful number is a named constant." },
                    fail = new[] { "A meaningful number is used as a literal." },
                    doNotFlag = new[] { "0, 1 and numbers in tests." },
                    context = new[] { "docs/constants.md: the constants that exist" },
                    appliesTo = new[] { "**/*.cs" },
                    level = "L1",
                    severity = "minor",
                    bad = new { file = "src/Example/Tax.cs", line = 5, code = "namespace Example;\n\npublic static class Tax\n{\n    public static decimal Of(decimal net) => net * 0.19m;\n}\n" },
                    good = new { file = "src/Example/Tax.cs", code = "namespace Example;\n\npublic static class Tax\n{\n    private const decimal Rate = 0.19m;\n\n    public static decimal Of(decimal net) => net * Rate;\n}\n" },
                }
                : (object)new
                {
                    bad = new { file = "src/Example/Worker.cs", line = 9, code = "namespace Example;\n\npublic sealed class Worker\n{\n    public void Run(System.Action work)\n    {\n        try { work(); }\n        catch (System.InvalidOperationException)\n        {\n        }\n    }\n}\n" },
                };
            var content = JsonSerializer.Serialize(answer);
            var reply = JsonSerializer.Serialize(new
            {
                choices = new[] { new { message = new { role = "assistant", content } } },
                usage = new { prompt_tokens = 1000, completion_tokens = 100 },
            });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply) };
        }
    }

    [Fact]
    public void Rule_index_has_one_line_per_rule_without_deprecated_ones()
    {
        var index = CommentAnalysisService.RuleIndex(RuleLoader.Load(_fixture.Rules).Rules);

        Assert.Contains("- DEMO-001 (code) No silent catch: ", index, StringComparison.Ordinal);
        Assert.DoesNotContain("DEMO-005", index, StringComparison.Ordinal);
        Assert.All(index.Split('\n', StringSplitOptions.RemoveEmptyEntries), line => Assert.StartsWith("- DEMO-", line, StringComparison.Ordinal));
    }
}
