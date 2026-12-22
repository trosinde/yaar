using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core.Cache;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Core.Tests;

/// <summary>Does the model get what a rule needs? (change add-reference-rules, decision 127) Every case in <c>demo/reference/cases</c> is a small
/// pull request that runs through the real review: git, diff, <c>applies_to</c>, prompt and the read tools. Only the model is a stand-in: it
/// asks for the folders and files the case names and finds nothing. How a real model judges is not tested here.</summary>
public sealed class ReferenceContextTests : IDisposable
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private readonly TempRoot _temp = new();
    private readonly GitRunner _git = new();

    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>();
        foreach (var name in CaseNames())
        {
            data.Add(name);
        }

        return data;
    }

    public void Dispose() => _temp.Dispose();

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Model_gets_the_right_context(string name)
    {
        var expected = Load(name);

        var seen = await ReviewAsync(name, expected);

        Assert.Empty(Problems(expected, seen));
    }

    [Fact]
    public async Task Wrong_context_is_reported()
    {
        const string file = "src/Demo/Devices/IDeviceService.cs";
        var expected = Load("extended-interface") with
        {
            InDiff = ["WeighAsync"],
            NotInDiff = ["SendReportAsync"],
            Readable = new Dictionary<string, string[]> { [file] = ["NoSuchMember"], ["src/Demo/Missing.cs"] = ["class Missing"] },
        };

        var problems = Problems(expected, await ReviewAsync("extended-interface", expected));

        Assert.Equal(
            new[]
            {
                "missing in the diff: WeighAsync",
                "must not stand in the diff: SendReportAsync",
                $"read_file {file} does not return: NoSuchMember",
                "read_file src/Demo/Missing.cs does not return: class Missing",
            },
            problems);
    }

    [Fact]
    public async Task Wrong_listing_is_reported()
    {
        const string folder = "src/Demo/Scales/docs";
        var expected = Load("design-document-by-listing") with { Listable = new Dictionary<string, string[]> { [folder] = ["design-Other.md"] } };

        Assert.Equal(new[] { $"list_folder {folder} does not return: design-Other.md" }, Problems(expected, await ReviewAsync("design-document-by-listing", expected)));
    }

    [Fact]
    public async Task Rule_that_does_not_ask_for_it_cannot_list()
    {
        var expected = Load("extended-interface") with { Listable = new Dictionary<string, string[]> { ["src/Demo/Devices"] = ["IDeviceService.cs"] } };

        var seen = await ReviewAsync("extended-interface", expected);

        Assert.Equal("error: unknown tool 'list_folder'", seen.Listed["src/Demo/Devices"]);
    }

    [Fact]
    public void Every_reference_rule_loads_and_has_a_case()
    {
        var set = RuleLoader.Load(Repo.Demo("reference"));

        Assert.Empty(set.Errors);
        Assert.NotEmpty(set.Rules);
        Assert.Equal(
            set.Rules.Select(r => r.Id).Order(StringComparer.Ordinal),
            CaseNames().Select(n => Load(n).Rule).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
    }

    private static IEnumerable<string> CaseNames() =>
        Directory.EnumerateDirectories(Repo.Demo("reference", "cases")).Select(d => Path.GetFileName(d)).Order(StringComparer.Ordinal);

    private static ContextCase Load(string name) =>
        JsonSerializer.Deserialize<ContextCase>(File.ReadAllText(Repo.Demo("reference", "cases", name, "case.json")), _json)
            ?? throw new InvalidOperationException($"case '{name}' is empty");

    /// <summary>What is wrong with the context; empty when the model got what the case expects.</summary>
    private static List<string> Problems(ContextCase expected, Seen seen)
    {
        var problems = new List<string>();
        problems.AddRange((expected.InDiff ?? []).Where(t => !Has(seen.Diff, t)).Select(t => "missing in the diff: " + t));
        problems.AddRange((expected.NotInDiff ?? []).Where(t => Has(seen.Diff, t)).Select(t => "must not stand in the diff: " + t));
        foreach (var (path, texts) in expected.Readable ?? [])
        {
            var content = seen.Read.GetValueOrDefault(path, "");
            problems.AddRange(texts.Where(t => !Has(content, t)).Select(t => $"read_file {path} does not return: {t}"));
        }

        foreach (var (path, names) in expected.Listable ?? [])
        {
            var lines = seen.Listed.GetValueOrDefault(path, "").Split('\n');
            problems.AddRange(names.Where(n => !lines.Contains(n, StringComparer.Ordinal)).Select(n => $"list_folder {path} does not return: {n}"));
        }

        problems.AddRange(seen.Rule.Sections
            .Where(s => s.Key is not "Examples" && !Has(seen.Prompt, s.Value))
            .Select(s => $"section '{s.Key}' of the rule is missing in the prompt"));
        if (expected.Readable is { Count: > 0 } && !Has(seen.Prompt, "with read_file"))
        {
            problems.Add("the rule does not tell the model to read with read_file");
        }

        return problems;

        static bool Has(string text, string part) => text.Contains(part, StringComparison.Ordinal);
    }

    /// <summary>Makes the pull request of the case (<c>before</c> on main, <c>after</c> on top) and reviews it with the rule.</summary>
    private async Task<Seen> ReviewAsync(string name, ContextCase expected)
    {
        var source = Path.Join(_temp.Root, "source");
        Directory.CreateDirectory(source);
        _git.Check(source, "init", "--quiet", "-b", "main");
        _git.Check(source, "config", "user.name", "YAAR Test");
        _git.Check(source, "config", "user.email", "test@example.local");
        _git.Check(source, "config", "commit.gpgsign", "false");
        _temp.With(Path.Join("source", "README.md"), "demo\n");
        var target = Commit(source, name, "before");
        _git.Check(source, "checkout", "--quiet", "-b", "feature");
        var head = Commit(source, name, "after");

        var rule = RuleLoader.Load(Repo.Demo("reference")).Rules.Single(r => r.Id == expected.Rule);
        using var endpoint = new ReadingEndpoint([.. (expected.Readable ?? []).Keys], [.. (expected.Listable ?? []).Keys]);
        using var http = new HttpClient(endpoint);
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY", new Dictionary<string, ModelPrice>());
        var reviewer = new Reviewer(new ModelGateway(settings, http, "test-key"),
            new RepoCache(new CacheLayout(Path.Join(_temp.Root, "cache")), _git), _git);
        var pr = new PullRequestInfo(1, name, "Demo Author", "refs/heads/feature", "refs/heads/main", head, target, DateTimeOffset.UtcNow,
            new Uri(source).AbsoluteUri);

        var result = await reviewer.ReviewAsync("https://devops.example.local/tfs/C/Demo/_git/app", pr, [rule],
            id => new ModelInfo(id, null, null, null), null, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
        Assert.Empty(result.Skipped);
        return new Seen(rule, endpoint.Prompt, endpoint.Diff, endpoint.Read, endpoint.Listed);
    }

    private string Commit(string source, string name, string state)
    {
        var folder = Repo.Demo("reference", "cases", name, state);
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                _temp.With(Path.Join("source", Path.GetRelativePath(folder, file)), File.ReadAllText(file));
            }
        }

        _git.Check(source, "add", "--all");
        _git.Check(source, "commit", "--quiet", "-m", state);
        return _git.Check(source, "rev-parse", "HEAD");
    }

    /// <summary>File <c>case.json</c>: texts the diff must hold, must not hold, that <c>read_file</c> must return per path, and names
    /// <c>list_folder</c> must return per folder.</summary>
    private sealed record ContextCase(string Rule, string Why, string[]? InDiff, string[]? NotInDiff, Dictionary<string, string[]>? Readable,
        Dictionary<string, string[]>? Listable = null);

    /// <summary>What reached the model.</summary>
    private sealed record Seen(Rule Rule, string Prompt, string Diff, Dictionary<string, string> Read, Dictionary<string, string> Listed);

    /// <summary>Stand-in for the model: keeps the prompt, reads the given files and lists the given folders in one round, then answers without findings.</summary>
    private sealed class ReadingEndpoint(string[] files, string[] folders) : HttpMessageHandler
    {
        private readonly string[] _paths = [.. files, .. folders];

        public string Prompt { get; private set; } = "";

        public string Diff { get; private set; } = "";

        public Dictionary<string, string> Read { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string> Listed { get; } = new(StringComparer.Ordinal);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var messages = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!["messages"]!.AsArray();
            Prompt = messages[0]!["content"]!.GetValue<string>();
            Diff = messages[1]!["content"]!.GetValue<string>();
            var answers = messages.Where(m => m!["role"]!.GetValue<string>() == "tool").ToList();
            foreach (var answer in answers)
            {
                var index = int.Parse(answer!["tool_call_id"]!.GetValue<string>(), CultureInfo.InvariantCulture);
                (index < files.Length ? Read : Listed)[_paths[index]] = answer["content"]!.GetValue<string>();
            }

            object message = _paths.Length > 0 && answers.Count == 0
                ? new
                {
                    role = "assistant",
                    tool_calls = _paths.Select((path, i) => new
                    {
                        id = i.ToString(CultureInfo.InvariantCulture),
                        type = "function",
                        function = new { name = i < files.Length ? "read_file" : "list_folder", arguments = JsonSerializer.Serialize(new { path }) },
                    }),
                }
                : new { role = "assistant", content = GymFakeEndpoint.NoFindings };
            var body = JsonSerializer.Serialize(new { choices = new[] { new { message } }, usage = new { prompt_tokens = 1, completion_tokens = 1 } });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        }
    }
}
