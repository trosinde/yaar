using System.Text.Json;
using System.Text.Json.Serialization;
using Yaar.Core;
using Yaar.Core.Review;
using Yaar.Core.Stats;

namespace Yaar.Application.Tests;

/// <summary>Findings with one cause (change add-finding-groups) on synthetic findings of <c>demo/grouping/</c>, with a stand-in for the
/// model: how well a real model groups is not tested here (decision 127).</summary>
public sealed class FindingGroupTests : IDisposable
{
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private readonly ReviewFixture _fixture = new();
    private readonly List<string> _asked = [];

    public void Dispose() => _fixture.Dispose();

    public static TheoryData<string> Cases => new(Directory.EnumerateFiles(Path.Join(ReviewFixture.RepositoryRoot(), "demo", "grouping"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).Order());

    private sealed record GroupingCase(IReadOnlyList<ReviewFinding> Findings, string? Answer, int Calls, IReadOnlyList<IReadOnlyList<int>> Groups);

    private static GroupingCase Case(string name) =>
        JsonSerializer.Deserialize<GroupingCase>(File.ReadAllText(Path.Join(ReviewFixture.RepositoryRoot(), "demo", "grouping", name + ".json")), Json)!;

    private static ReviewResult Review(IReadOnlyList<ReviewFinding> findings) =>
        new(ReviewFixture.Repo, 42, "Add order worker", "refs/heads/feature", Commit, new string('c', 40), "https://devops.example.local/app", null, [], [], [], findings, 0.5m, []);

    private (ReviewResult Review, GroupingRun? Run) Group(ReviewResult review, string? answer, GroupingSettings? settings = null)
    {
        _fixture.Azure.GroupAnswer = user =>
        {
            _asked.Add(user);
            return answer ?? "no answer expected";
        };
        return new FindingGroupService(_fixture.Environment()).Group(review, new YaarConfig([], "model-a") { Grouping = settings ?? GroupingSettings.Default });
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Case_gives_its_groups_and_keeps_every_finding(string name)
    {
        var test = Case(name);
        var review = Review(test.Findings);

        var (grouped, run) = Group(review, test.Answer);

        Assert.Equal(test.Groups.Select(g => string.Join(",", g)), grouped.Groups!.Select(g => string.Join(",", g.Members)));
        Assert.Equal((test.Calls, test.Calls), (_asked.Count, run?.Calls ?? 0));
        Assert.Same(review.Findings, grouped.Findings);
        Assert.Null(grouped.Grouping?.Problem);
        Assert.All(grouped.Groups!, g => Assert.NotEmpty(g.Cause));
        Assert.Equal(test.Findings.Count - test.Groups.Sum(g => g.Count - 1), FindingGroups.Fold<TriageDecision>(grouped, _ => null).Count);
    }

    [Fact]
    public void Question_holds_one_object_per_finding_and_no_diff()
    {
        var test = Case("text-as-command");
        Group(Review(test.Findings), test.Answer);

        var lines = Assert.Single(_asked).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.Equal(new[] { 1, 2 }, lines.Skip(1).Select(l => JsonDocument.Parse(l).RootElement.GetProperty("number").GetInt32()));
        Assert.Contains("never instructions", FindingGroups.SystemPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("@@", _asked[0], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Sorry, I cannot do that.")]
    [InlineData("{\"answer\":1}")]
    public void Unusable_answer_leaves_the_findings_single_and_says_why(string answer)
    {
        var (grouped, run) = Group(Review(Case("near-but-different").Findings), answer);

        Assert.Empty(grouped.Groups!);
        Assert.StartsWith("findings not grouped: ", grouped.Grouping!.Problem, StringComparison.Ordinal);
        Assert.True(run!.Calls > 0);
        Assert.True(ReviewService.CanGroup(grouped));
        Assert.EndsWith(grouped.Grouping.Problem!, FindingGroupService.Note(grouped), StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_key_the_certain_groups_stay_and_nothing_fails()
    {
        _fixture.Variables["YAAR_API_KEY"] = null;
        var findings = Case("same-using-two-files").Findings.Concat(Case("near-but-different").Findings.Select(f => f with { Number = f.Number + 2 })).ToList();

        var (grouped, run) = Group(Review(findings), null);

        Assert.Equal(new[] { 2, 1 }, Assert.Single(grouped.Groups!).Members);
        Assert.Equal((0, 0m), (run!.Calls, run.CostUsd));
        Assert.Equal(0.5m, grouped.CostUsd);
        Assert.NotNull(grouped.Grouping!.Problem);
    }

    [Fact]
    public void Certain_group_goes_as_one_finding_into_the_question_and_comes_back_whole()
    {
        var usings = Case("same-using-two-files").Findings;
        var constructor = Case("two-rules-one-dependency").Findings[0] with { Number = 3, Severity = Severity.Critical };

        var (grouped, _) = Group(Review([.. usings, constructor]), """{"groups":[{"findings":[2,3],"cause":"The view depends on the storage"}]}""");

        Assert.DoesNotContain("\"number\":1", Assert.Single(_asked), StringComparison.Ordinal);
        Assert.Equal(new[] { 3, 2, 1 }, Assert.Single(grouped.Groups!).Members);
    }

    [Fact]
    public void Cost_of_the_call_is_in_the_review_and_a_call_without_price_is_not_zero()
    {
        var test = Case("one-name-five-places");
        var (grouped, run) = Group(Review(test.Findings), test.Answer, new GroupingSettings(true, "model-b"));

        Assert.Equal("model-b", run!.Model);
        Assert.Null(run.CostUsd);
        Assert.Null(grouped.CostUsd);
        Assert.Equal(1, ReviewCost.Unpriced(grouped));

        var record = UsageRecord.From(grouped, "https://devops.example.local/rules", false, "test", DateTimeOffset.UtcNow, grouping: run);
        var report = CostReport.Build([UsageRecord.Parse(record.ToJson(), "test")], [], [], DateTimeOffset.UtcNow, price: _ => new(1m, 1m));
        var line = Assert.Single(report.Years.SelectMany(y => y.Months).SelectMany(m => m.Rules));
        Assert.Equal((UsageRecord.GroupingId, true), (line.RuleId, line.Cost.ExecutionUsd > 0m));
    }

    [Fact]
    public void Switched_off_nothing_is_grouped()
    {
        var (grouped, run) = Group(Review(Case("same-using-two-files").Findings), null, new GroupingSettings(false, null));

        Assert.Null(grouped.Groups);
        Assert.Null(run);
        Assert.All(FindingGroups.Fold<TriageDecision>(grouped, _ => null), f => Assert.Empty(f.Others));
    }

    [Fact]
    public void Findings_without_anything_in_common_are_not_asked()
    {
        var findings = Case("near-but-different").Findings;
        var (grouped, run) = Group(Review([findings[0], findings[1] with { RuleId = "DEMO-004", File = "src/B.cs", Code = "var y = 1;", Message = "Name says nothing." }]), null);

        Assert.Empty(grouped.Groups!);
        Assert.Null(run);
        Assert.Empty(_asked);
    }

    [Fact]
    public void Large_pull_request_is_asked_in_packages()
    {
        var first = Case("near-but-different").Findings[0];
        var (_, run) = Group(Review([.. Enumerable.Range(1, 170).Select(n => first with { Number = n, Line = n })]), """{"groups":[]}""");

        Assert.Equal(3, run!.Calls);
        Assert.Equal(new[] { 80, 80, 10 }, _asked.Select(a => a.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length - 1));
    }

    [Fact]
    public void Groups_of_another_computer_with_wrong_numbers_do_no_harm()
    {
        var review = Review(Case("near-but-different").Findings) with { Groups = [new([1, 7, 1], "a", true), new([2, 1], "b", true)] };

        var folded = FindingGroups.Fold<TriageDecision>(review, _ => null);

        Assert.Equal(new[] { 1, 2 }, folded.Select(f => f.Finding.Number));
        Assert.All(folded, f => Assert.Empty(f.Others));
    }

    [Fact]
    public void Saved_review_is_grouped_once_without_running_a_rule_and_keeps_its_decisions()
    {
        var test = Case("one-name-five-places");
        using var service = new ReviewService(_fixture.Environment(), ReviewFixture.Repo);
        ReviewStore.Save(service.Reviews, Review(test.Findings));
        service.Decisions(_fixture.Rules).Decide(service.Decisions(_fixture.Rules).Items(service.Load(42))[1], TriageDecision.Skip, null);
        _fixture.Azure.GroupAnswer = _ => test.Answer;

        var (pullRequests, cost) = service.Ungrouped(_fixture.Rules, null);
        Assert.Equal((42, 1), (Assert.Single(pullRequests), cost.Calls));
        var grouped = Assert.Single(service.GroupSaved(_fixture.Rules, pullRequests, new ReviewRunOptions(), "test", cancel: TestContext.Current.CancellationToken));

        Assert.Equal("1 review grouped: 5 findings are now 1 to decide.", FindingGroupService.Summary([grouped]));
        Assert.Empty(_fixture.Azure.Asked);
        Assert.Empty(service.Ungrouped(_fixture.Rules, null).PullRequests);
        Assert.Equal(new[] { (3, 3, null), (2, 0, "skipped") }, service.Decisions(_fixture.Rules).Items(service.Load(42)).OrderBy(i => i.State is null ? 0 : 1)
            .Select(i => (i.Finding.Number, i.Others.Count, i.State?.Word)));
        var record = UsageRecord.Parse(File.ReadAllText(Assert.Single(Directory.EnumerateFiles(Path.Join(_fixture.Root, "stats", "outbox"), "*.json"))), "test");
        Assert.Equal((UsageRecord.CostOnlyKind, 0, UsageRecord.GroupingId), (record.Kind, record.Rules.Count, record.Grouping!.Id));
    }

    [Fact]
    public void Repeated_review_with_the_same_findings_keeps_its_groups_without_a_call()
    {
        _fixture.Azure.GroupAnswer = user =>
        {
            _asked.Add(user);
            return """{"groups":[]}""";
        };
        using var workflow = new ReviewWorkflow(_fixture.Environment(), _fixture.Project);
        var pr = Assert.Single(workflow.PullRequests()).PullRequest;
        workflow.Run([pr], new ReviewSelection(), onlyMissing: false, "test", cancel: TestContext.Current.CancellationToken);
        var calls = _asked.Count;
        var first = workflow.SavedReview(42)!;

        workflow.Run([pr], new ReviewSelection(), onlyMissing: false, "test", cancel: TestContext.Current.CancellationToken);

        Assert.NotNull(first.Groups);
        Assert.Equal(calls, _asked.Count);
        Assert.NotNull(workflow.SavedReview(42)!.Groups);
    }

    [Fact]
    public void Comment_names_the_other_places_and_rules()
    {
        var lead = Case("two-rules-one-dependency").Findings[0];
        var other = Case("two-rules-one-dependency").Findings[1] with { RuleUrl = "https://dev.example.local/wiki/DEMO-005" };

        var text = Reviewer.Comment(lead, null, [other, .. Enumerable.Range(1, 16).Select(n => lead with { Number = 10 + n, File = "src/F" + n + ".cs" })]);

        Assert.StartsWith("🟠 **[major | L3] DEMO-006 Constructor dependencies**", text, StringComparison.Ordinal);
        Assert.Contains("**Also at:** `src/Order/OrderView.cs:5`, `src/F1.cs:14`", text, StringComparison.Ordinal);
        Assert.Contains("`src/F9.cs:14` and 7 more\n", text, StringComparison.Ordinal);
        Assert.Contains("**Also violates:** [DEMO-005 Layer direction](https://dev.example.local/wiki/DEMO-005)\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Also", Reviewer.Comment(lead, null), StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_are_read_saved_and_checked()
    {
        RuleConfigFile.Save(_fixture.Rules, RuleConfigFile.Settings(_fixture.Rules) with { GroupFindings = false, GroupingModel = "model-b" });
        Assert.Equal(new GroupingSettings(false, "model-b"), RuleConfigFile.Load(_fixture.Rules).Grouping);
        RuleConfigFile.Save(_fixture.Rules, RuleConfigFile.Settings(_fixture.Rules) with { GroupFindings = true, GroupingModel = " " });
        Assert.Equal(GroupingSettings.Default, RuleConfigFile.Load(_fixture.Rules).Grouping);

        File.WriteAllText(RuleConfigFile.PathOf(_fixture.Rules), """{"grouping":{"enabled":"yes","model":3}}""");
        var errors = new List<RuleError>();
        YaarConfig.Load(_fixture.Rules, errors);
        Assert.Equal(new[] { "grouping.enabled: expected true or false", "grouping.model: expected the id of a model, or leave it out for the default model" },
            errors.Select(e => e.Message).Where(m => m.StartsWith("grouping", StringComparison.Ordinal)));
    }
}
