using System.Globalization;
using System.Text.Json;

namespace Yaar.Cli.Tests;

/// <summary><c>yaar rules discover analyze | candidates | create | cases | skip</c> (change add-comment-analysis) against a
/// fake model; invented comments only.</summary>
public sealed class RuleDiscoveryCommandTests : IDisposable
{
    private const string Repo = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app";

    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _root;

    public RuleDiscoveryCommandTests()
    {
        _root = Path.Join(_temp, "rules-repo");
        var demo = Path.Join(FindRoot(), "demo");
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories))
        {
            var target = Path.Join(_root, Path.GetRelativePath(demo, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        var folder = Path.Join(_temp, "discovery", "app");
        Directory.CreateDirectory(folder);
        object[] comments =
        [
            new { pullRequest = 40, thread = 11, file = "/src/Demo/Prices.cs", line = 12, sourceCommit = "a1", status = "fixed", text = "Please use a named constant instead of 0.19 here." },
            new { pullRequest = 40, thread = 12, file = "/src/Demo/Prices.cs", line = 30, sourceCommit = "a1", status = "active", text = "Magische Zahl – bitte als Konstante benennen." },
            new { pullRequest = 41, thread = 13, file = "/src/Demo/Stock.cs", line = 8, sourceCommit = "b1", status = "fixed", text = "What does 42 mean? Give the number a name." },
        ];
        File.WriteAllLines(Path.Join(folder, "comments.jsonl"), comments.Select(c => JsonSerializer.Serialize(c)));
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private string? Environment(string name) => name switch
    {
        "YAAR_API_KEY" => "test-key",
        "YAAR_MODELS" => Path.Join(_root, "models", "models.json"),
        "YAAR_DISCOVERY" => Path.Join(_temp, "discovery"),
        _ => null,
    };

    private (int Code, string Text, int Calls) Run(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var endpoint = new GymFakeEndpoint(["gpt-4.1-mini", "model-a", "model-b"], (_, user, _) => (200, Answer(user)));
        var code = RulesCommand.Discover(args[0], _root, [.. args.Skip(1), "--repo", Repo], output, Environment, null, endpoint,
            new DateTimeOffset(2026, 12, 21, 8, 0, 0, TimeSpan.Zero));
        return (code, output.ToString(), endpoint.ChatModels.Count);
    }

    /// <summary>Answers by what the user prompt holds: comments to read, problems to group, a candidate to write.</summary>
    private static string Answer(string user) =>
        user.StartsWith("Rules that exist:", StringComparison.Ordinal)
            ? """{"comments":[{"index":0,"kind":"problem","problem":"A magic number is used.","category":"code","level":"L1","rule":null},{"index":1,"kind":"problem","problem":"A magic number should be named.","category":"code","level":"L1","rule":null},{"index":2,"kind":"problem","problem":"A number has no name.","category":"code","level":"L1","rule":null}]}"""
        : user.StartsWith("Category:", StringComparison.Ordinal) && user.Contains("\nProblems:", StringComparison.Ordinal)
            ? """{"candidates":[{"title":"Name magic numbers","problem":"Numbers with a meaning need a named constant.","comments":[0,1,2]}]}"""
        : """{"title":"Name magic numbers","objective":"Numbers with a meaning need a named constant.","instructions":["Check added numeric literals."],"pass":["Meaningful numbers are constants."],"fail":["A meaningful number is a literal."],"doNotFlag":["0 and 1."],"appliesTo":["**/*.cs"],"level":"L1","severity":"minor","bad":{"file":"src/Example/Tax.cs","line":5,"code":"public static class Tax\n{\n    public static decimal Of(decimal net) => net * 0.19m;\n}\n"},"good":{"file":"src/Example/Tax.cs","code":"public static class Tax\n{\n    private const decimal Rate = 0.19m;\n    public static decimal Of(decimal net) => net * Rate;\n}\n"}}""";

    [Fact]
    public void Analyze_shows_the_estimate_and_reads_only_with_yes()
    {
        var (code, text, calls) = Run("analyze");

        Assert.Equal(0, code);
        Assert.Contains("3 collected review comments, read with gpt-4.1-mini: At most", text, StringComparison.Ordinal);
        Assert.Contains("Add --yes to read them.", text, StringComparison.Ordinal);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void Analyze_create_and_candidates_work_without_opencode()
    {
        Assert.Equal(1, Run("candidates").Code);

        var (analyzed, text, calls) = Run("analyze", "--yes");
        Assert.Equal(0, analyzed);
        Assert.Equal(2, calls);
        Assert.Contains("New rules:", text, StringComparison.Ordinal);
        Assert.Contains("c1   Name magic numbers (code, L1) · 3 comments in 2 pull requests, 2 fixed", text, StringComparison.Ordinal);

        var (created, createdText, _) = Run("create", "--candidates", "c1");
        Assert.Equal(0, created);
        Assert.Contains("c1  DEMO-006  rules/code/name-magic-numbers.md", createdText, StringComparison.Ordinal);
        Assert.Contains("yaar gym measure", createdText, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(_root, "rules", "code", "name-magic-numbers.md")));

        Assert.Contains("No candidates.", Run("candidates").Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_without_candidates_prints_the_usage()
    {
        var (code, text, _) = Run("create");

        Assert.Equal(1, code);
        Assert.Contains("yaar rules discover create|cases|skip", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_skill_lets_yaar_read_the_comments()
    {
        var skill = File.ReadAllText(Path.Join(FindRoot(), "skills", "yaar-rule-discovery", "SKILL.md"));

        Assert.Contains("yaar rules discover analyze --project <name>", skill, StringComparison.Ordinal);
        Assert.Contains("Do not read `comments.jsonl` yourself.", skill, StringComparison.Ordinal);
        Assert.DoesNotContain("Read the file in packages", skill, StringComparison.Ordinal);
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }
}
