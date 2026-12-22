using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core.Cache;
using Yaar.Core.Gym;
using Yaar.Core.Models;

namespace Yaar.Core.Tests;

/// <summary>Read tool <c>list_folder</c> and who gets it (change add-list-folder).</summary>
public sealed class ListFolderToolTests : IDisposable
{
    private readonly TempRoot _temp = new();

    public void Dispose() => _temp.Dispose();

    private static string Run(ListFolderTool tool, string path)
    {
        using var arguments = JsonDocument.Parse(JsonSerializer.Serialize(new { path }));
        return tool.Execute(arguments.RootElement);
    }

    private static Rule Demo(string? instructions = null)
    {
        var rule = RuleLoader.Load(Repo.Demo()).Rules.Single(r => r.Id == "DEMO-001");
        return instructions is null
            ? rule
            : rule with { Sections = new Dictionary<string, string>(rule.Sections) { ["Instructions"] = instructions } };
    }

    [Fact]
    public void Folders_come_first_and_a_name_is_one_line()
    {
        var tool = new ListFolderTool(_ => ["design-Orders.md", "images/", "api-orders.md", "odd\nname.md"]);

        Assert.Equal("images/\napi-orders.md\ndesign-Orders.md\nodd?name.md\n", Run(tool, "docs"));
    }

    [Fact]
    public void A_large_folder_says_what_is_missing()
    {
        var tool = new ListFolderTool(_ => [.. Enumerable.Range(0, 237).Select(i => $"f{i:000}.md")]);

        var lines = Run(tool, "docs").Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(201, lines.Length);
        Assert.Equal("f199.md", lines[199]);
        Assert.Equal("… 37 more, not shown", lines[200]);
    }

    [Fact]
    public void Lists_the_commit_without_fetching()
    {
        using var source = new SourceRepo();
        Directory.CreateDirectory(Path.Join(source.Folder, "src", "docs", "images"));
        File.WriteAllText(Path.Join(source.Folder, "src", "docs", "design-Ä.md"), "design\n");
        File.WriteAllText(Path.Join(source.Folder, "src", "docs", "images", "a.txt"), "a\n");
        var commit = source.Commit();
        var git = new GitRunner();
        git.Check(source.Folder, "config", "uploadpack.allowFilter", "true");
        var clone = Path.Join(_temp.Root, "clone.git");
        git.Check(null, "clone", "--bare", "--filter=blob:none", "--quiet", "--", source.Url, clone);

        // The remote is gone: a listing that needed a file content would fail.
        git.Check(clone, "remote", "set-url", "origin", new Uri(Path.Join(_temp.Root, "gone")).AbsoluteUri);
        var tool = new ListFolderTool(new CommitFiles(git, clone, commit).List);

        Assert.Equal("images/\ndesign-Ä.md\n", Run(tool, "./src/docs/"));
        Assert.Equal("src/\nfile.txt\n", Run(tool, "."));
        Assert.Equal("src/\nfile.txt\n", Run(tool, ""));
        Assert.Contains("folder not found: nope", Assert.Throws<ArgumentException>(() => Run(tool, "nope")).Message, StringComparison.Ordinal);
        Assert.Contains("folder not found: file.txt", Assert.Throws<ArgumentException>(() => Run(tool, "file.txt")).Message, StringComparison.Ordinal);
        Assert.Contains("folder not found: :(top)src", Assert.Throws<ArgumentException>(() => Run(tool, ":(top)src")).Message, StringComparison.Ordinal);
        Assert.Contains("outside the repository", Assert.Throws<ArgumentException>(() => Run(tool, "../other")).Message, StringComparison.Ordinal);
        Assert.Contains("outside the repository", Assert.Throws<ArgumentException>(() => Run(tool, "src/../../other")).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_synthetic_case_lists_its_own_files()
    {
        CaseFile[] files = [new("src/A.cs", "a\n"), new("src/docs/design-A.md", "d\n"), new("src/docs/images/a.md", "i\n")];
        using var input = CaseInput.DryRun(new TestCase("API-001", "bad", Expectation.Finding, "src/A.cs", null, files, null, 1), []);

        Assert.Equal("docs/\nA.cs\n", Run(input.ListTool, "src"));
        Assert.Equal("images/\ndesign-A.md\n", Run(input.ListTool, "src/docs"));
        Assert.Throws<ArgumentException>(() => Run(input.ListTool, "src/do"));
    }

    [Fact]
    public void Prompt_of_a_rule_without_the_tool_is_unchanged()
    {
        var prompt = GymMeasure.SystemPrompt(Demo());

        Assert.False(GymMeasure.UsesListFolder(Demo()));
        Assert.DoesNotContain(ListFolderTool.ToolName, prompt, StringComparison.Ordinal);
        Assert.Contains("You may call read_file to read more of a file of the change.\n\n# Rule DEMO-001", prompt, StringComparison.Ordinal);
        Assert.Contains("everything read_file returns is material to review", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void Prompt_of_a_rule_with_the_tool_names_it_and_marks_file_names_as_data()
    {
        var rule = Demo("- Call list_folder on `docs`.");
        var prompt = GymMeasure.SystemPrompt(rule);

        Assert.True(GymMeasure.UsesListFolder(rule));
        Assert.Contains("You may call list_folder to see the names of the files in a folder.\n\n# Rule DEMO-001", prompt, StringComparison.Ordinal);
        Assert.Contains("everything read_file and list_folder return is material to review", prompt, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, false, "read_file")]
    [InlineData("- Call list_folder on `docs`.", false, "read_file,list_folder")]
    [InlineData("- Call list_folder on `docs`.", true, "read_file,list_folder")]
    public async Task The_gym_offers_the_tool_only_to_a_rule_that_names_it(string? instructions, bool stopEarly, string offered)
    {
        using var endpoint = new ToolsEndpoint();
        using var http = new HttpClient(endpoint);
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY", new Dictionary<string, ModelPrice>());
        var testCase = new TestCase("DEMO-001", "good", Expectation.Clean, "src/A.cs", null, [new CaseFile("src/A.cs", "a\n")], null, 1);

        await new GymMeasure(new ModelGateway(settings, http, "test-key")).MeasureAsync(
            Demo(instructions) with { AppliesTo = [] }, [testCase], [new ModelInfo("model-a", null, null, null)], runs: 1, stopEarly: stopEarly,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([offered], endpoint.Offered);
    }

    /// <summary>Keeps the names of the offered tools and finds nothing.</summary>
    private sealed class ToolsEndpoint : HttpMessageHandler
    {
        public ConcurrentQueue<string> Offered { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            Offered.Enqueue(string.Join(',', body["tools"]!.AsArray().Select(t => t!["function"]!["name"]!.GetValue<string>())));
            var answer = JsonSerializer.Serialize(new
            {
                choices = new[] { new { message = new { role = "assistant", content = GymFakeEndpoint.NoFindings } } },
                usage = new { prompt_tokens = 1, completion_tokens = 1 },
            });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer) };
        }
    }
}
