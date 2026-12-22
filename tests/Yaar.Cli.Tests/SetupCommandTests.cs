using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Models;

namespace Yaar.Cli.Tests;

public sealed class SetupCommandTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public SetupCommandTests() => Directory.CreateDirectory(Path.Join(_temp, "rules"));

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private (int? Code, string Output) Run(string answers)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        // Enter for the model source question (keeps the endpoint), then the answers of the test.
        using var input = new StringReader("\n" + answers);
        using var models = new GymFakeEndpoint(["model-a"], (_, _, _) => (200, GymFakeEndpoint.NoFindings));
        using var azure = new FakeAzureDevOps("file:///code", new string('a', 40), new string('b', 40));
        using var handler = new RoutingHandler(models, azure);
        var code = SetupCommand.Run(
            ["--skills-dir", Path.Join(_temp, "skills"), "--models-file", Path.Join(_temp, "models.json"),
             "--projects-file", Path.Join(_temp, "projects.json"), "--no-path"],
            output, input, _ => null, handler);
        return (code, output.ToString());
    }

    // Endpoint, project name, then the project dialogue: repository, target branch (Enter = main),
    // Enter for a local rule folder, the folder, save (Enter).
    private string SetupAnswers => string.Join('\n', "https://llm.example.local/v1", "demo",
        "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app", "", "", Path.Join(_temp, "rules"), "") + "\n";

    [Fact]
    public void Skills_ship_next_to_yaar() =>
        Assert.True(File.Exists(Path.Join(AppContext.BaseDirectory, "skills", "yaar-gym", "SKILL.md")));

    [Fact]
    public void Setup_installs_skills_and_writes_settings_and_project()
    {
        var (code, output) = Run(SetupAnswers);

        Assert.Equal(0, code);
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-gym", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-review", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-rules", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-improve", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-gym-results", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-review-batch", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-gym-batch", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-gym-improve", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-rule-check", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-rule-discovery", "SKILL.md")));
        Assert.Contains("\"baseUrl\": \"https://llm.example.local/v1\"", File.ReadAllText(Path.Join(_temp, "models.json")), StringComparison.Ordinal);
        Assert.Contains("\"name\": \"demo\"", File.ReadAllText(Path.Join(_temp, "projects.json")), StringComparison.Ordinal);
        Assert.Contains("\"branch\": \"main\"", File.ReadAllText(Path.Join(_temp, "projects.json")), StringComparison.Ordinal);
        Assert.Contains("Done.", output, StringComparison.Ordinal);
    }

    private static bool Source(string file, TextWriter output, string answer)
    {
        using var input = new StringReader(answer);
        return SetupCommand.ModelSource(file, output, input);
    }

    [Fact]
    public void Model_source_copilot_only_switches_the_endpoint_off_and_keeps_its_url()
    {
        var file = Path.Join(_temp, "models.json");
        File.WriteAllText(file, """{"baseUrl":"https://llm.example.local/v1","prices":{"model-a":{"inputPerMillion":1,"outputPerMillion":4}}}""");
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.False(Source(file, output, "2\n"));
        var copilotOnly = ModelSettings.Load(file);
        Assert.True(copilotOnly.Copilot);
        Assert.False(copilotOnly.Endpoint);
        Assert.Equal(new ModelPrice(1m, 4m), copilotOnly.Prices["model-a"]);
        Assert.Contains("https://llm.example.local/v1", File.ReadAllText(file), StringComparison.Ordinal);
        Assert.Contains("stays in the settings", output.ToString(), StringComparison.Ordinal);
        Assert.False(Source(file, output, "\n"));

        // Back to both: the endpoint is used again without entering its URL.
        Assert.True(Source(file, output, "3\n"));
        var both = ModelSettings.Load(file);
        Assert.True(both.Copilot);
        Assert.Equal(new Uri("https://llm.example.local/v1/"), both.BaseUrl);

        Assert.True(Source(file, output, "\n"));
        Assert.Contains("Enter keeps 3", output.ToString(), StringComparison.Ordinal);

        // Back to the endpoint alone.
        Assert.False(Source(file, output, "2\n"));
        Assert.True(Source(file, output, "1\n"));
        var endpointOnly = ModelSettings.Load(file);
        Assert.False(endpointOnly.Copilot);
        Assert.Equal(new Uri("https://llm.example.local/v1/"), endpointOnly.BaseUrl);
    }

    [Fact]
    public void Both_sources_switched_off_is_valid_and_keeps_url_and_prices()
    {
        var file = Path.Join(_temp, "models.json");
        File.WriteAllText(file, """{"baseUrl":"https://llm.example.local/v1","prices":{"model-a":{"inputPerMillion":1,"outputPerMillion":2}},"copilot":{"enabled":false},"endpoint":{"enabled":false}}""");

        var none = ModelSettings.Load(file);
        Assert.False(none.Endpoint);
        Assert.False(none.Copilot);
        Assert.Single(none.Prices);
        Assert.Equal(SetupService.NoSource, SetupService.CurrentModelSource(file).Choice);
        Assert.Equal("https://llm.example.local/v1", SetupService.CurrentEndpoint(file));
        SetupService.SetModelSource(file, 1);
        Assert.Equal("https://llm.example.local/v1/", ModelSettings.Load(file).BaseUrl!.AbsoluteUri);

        File.WriteAllText(file, """{"baseUrl":"https://llm.example.local/v1","copilot":{"enabled":true},"endpoint":{"enabled":"no"}}""");
        Assert.Throws<InvalidOperationException>(() => ModelSettings.Load(file));
    }

    [Fact]
    public void None_for_now_asks_for_no_key_and_goes_on_with_the_project()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader("4\n\n");
        using var handler = new GymFakeEndpoint(["model-a"], (_, _, _) => throw new InvalidOperationException("no call expected"));

        var code = SetupCommand.Run(
            ["--skills-dir", Path.Join(_temp, "skills"), "--models-file", Path.Join(_temp, "models.json"),
             "--projects-file", Path.Join(_temp, "projects.json"), "--no-path"],
            output, input, _ => null, handler);

        var text = output.ToString();
        Assert.Equal(0, code);
        Assert.Contains("Model source: none for now.", text, StringComparison.Ordinal);
        Assert.Contains("Skipped: no model source for now.", text, StringComparison.Ordinal);
        Assert.Contains("Model check skipped: no model source for now.", text, StringComparison.Ordinal);
        Assert.Contains("First project name", text, StringComparison.Ordinal);
        Assert.Equal(SetupService.NoSource, SetupService.CurrentModelSource(Path.Join(_temp, "models.json")).Choice);
    }

    [Fact]
    public void Renamed_skill_is_removed()
    {
        Directory.CreateDirectory(Path.Join(_temp, "skills", "yade-develop"));
        File.WriteAllText(Path.Join(_temp, "skills", "yade-develop", "SKILL.md"), "old");

        var (code, output) = Run("\n\n");

        Assert.Equal(0, code);
        Assert.False(Directory.Exists(Path.Join(_temp, "skills", "yade-develop")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yaar-improve", "SKILL.md")));
        Assert.Contains("yade-develop", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_answers_skip_settings_and_project()
    {
        var (code, output) = Run("\n\n");

        Assert.Equal(0, code);
        Assert.False(File.Exists(Path.Join(_temp, "models.json")));
        Assert.False(File.Exists(Path.Join(_temp, "projects.json")));
        Assert.Contains("Project skipped", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Second_run_keeps_existing_settings()
    {
        Run(SetupAnswers);

        var (code, output) = Run("\n\n");

        Assert.Equal(0, code);
        Assert.Contains("(kept)", output, StringComparison.Ordinal);
        Assert.Contains("(kept; yaar projects lists them)", output, StringComparison.Ordinal);
    }

    private sealed class MemoryKeys : Yaar.Core.Models.IKeyStore
    {
        public string? Value { get; private set; }

        public string? Read(string target) => Value;

        public void Write(string target, string secret) => Value = secret;

        public bool Delete(string target) => throw new NotSupportedException();
    }

    private sealed class Endpoint : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Urls.Add(request.RequestUri!.AbsoluteUri);
            var path = request.RequestUri.AbsolutePath;
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            var failing = !path.EndsWith("/models", StringComparison.Ordinal) && body.Contains("model-b", StringComparison.Ordinal);
            return new HttpResponseMessage(failing ? System.Net.HttpStatusCode.NotFound : System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(failing ? "no access"
                    : path.EndsWith("/models", StringComparison.Ordinal) ? """{"data":[{"id":"model-a"},{"id":"model-b"}]}""" : """{"choices":[]}"""),
            };
        }
    }

    [Fact]
    public void Setup_with_a_bare_host_finds_v1_and_reports_each_model()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader("\nsecret-key\nhttps://llm.example.local\n\n");
        using var endpoint = new Endpoint();
        var keys = new MemoryKeys();

        var code = SetupCommand.Run(
            ["--skills-dir", Path.Join(_temp, "skills"), "--models-file", Path.Join(_temp, "models.json"),
             "--projects-file", Path.Join(_temp, "projects.json"), "--no-path"],
            output, input, _ => null, endpoint, keys);

        Assert.Equal(0, code);
        Assert.Equal("secret-key", keys.Value);
        Assert.True(output.ToString().IndexOf("API key", StringComparison.Ordinal) < output.ToString().IndexOf("Model endpoint URL", StringComparison.Ordinal));
        Assert.Contains("\"baseUrl\": \"https://llm.example.local/v1\"", File.ReadAllText(Path.Join(_temp, "models.json")), StringComparison.Ordinal);
        Assert.Contains("model-a  OK", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("model-b  FAIL", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("1 of 2 models available.", output.ToString(), StringComparison.Ordinal);
        Assert.All(endpoint.Urls, u => Assert.StartsWith("https://llm.example.local/v1/", u, StringComparison.Ordinal));
    }

    [Fact]
    public void Reconfiguring_changes_the_url_and_keeps_the_prices()
    {
        File.WriteAllText(Path.Join(_temp, "models.json"),
            """{"baseUrl":"https://old.example.local/v1","apiKeyEnv":"MY_KEY","prices":{"m":{"inputPerMillion":1,"outputPerMillion":2}}}""");

        var (code, output) = Run("https://new.example.local/anthropic\n\n");

        var written = File.ReadAllText(Path.Join(_temp, "models.json"));
        Assert.Equal(0, code);
        Assert.Contains("\"baseUrl\": \"https://new.example.local/v1\"", written, StringComparison.Ordinal);
        Assert.Contains("\"MY_KEY\"", written, StringComparison.Ordinal);
        Assert.Contains("\"inputPerMillion\": 1", written, StringComparison.Ordinal);
        Assert.Contains("empty keeps https://old.example.local/v1", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Reconfiguring_tests_the_models_of_the_new_url()
    {
        File.WriteAllText(Path.Join(_temp, "models.json"), """{"baseUrl":"https://old.example.local/v1"}""");
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader("\nnew-key\nhttps://new.example.local/anthropic\n\n");
        using var endpoint = new Endpoint();
        var keys = new MemoryKeys();

        var code = SetupCommand.Run(
            ["--skills-dir", Path.Join(_temp, "skills"), "--models-file", Path.Join(_temp, "models.json"),
             "--projects-file", Path.Join(_temp, "projects.json"), "--no-path"],
            output, input, _ => null, endpoint, keys);

        Assert.Equal(0, code);
        Assert.Equal("new-key", keys.Value);
        Assert.Contains("model-a  OK", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("1 of 2 models available.", output.ToString(), StringComparison.Ordinal);
        Assert.NotEmpty(endpoint.Urls);
        Assert.All(endpoint.Urls, u => Assert.StartsWith("https://new.example.local/v1/", u, StringComparison.Ordinal));
    }

    [Fact]
    public void Setup_asks_for_the_default_model_when_rules_have_no_model()
    {
        var rules = Path.Join(_temp, "rules");
        Directory.CreateDirectory(Path.Join(rules, "rules", "api"));
        File.WriteAllText(Path.Join(rules, "rules", "api", "a.md"),
            "---\nid: API-001\ntitle: A\nenabled: true\nlevel: L3\nseverity: minor\napplies_to:\n  - \"**/*.cs\"\n---\n\n# A\n\nText.\n");
        ProjectSettings.Save(Path.Join(_temp, "projects.json"), new Project("demo", "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app", rules));
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader("\nsecret-key\nhttps://llm.example.local\n2\n");
        using var endpoint = new Endpoint();

        var code = SetupCommand.Run(
            ["--skills-dir", Path.Join(_temp, "skills"), "--models-file", Path.Join(_temp, "models.json"),
             "--projects-file", Path.Join(_temp, "projects.json"), "--no-path"],
            output, input, _ => null, endpoint, new MemoryKeys());

        Assert.Equal(0, code);
        Assert.Contains("\"defaultModel\": \"model-b\"", File.ReadAllText(Path.Join(rules, "yaar.json")), StringComparison.Ordinal);
        Assert.DoesNotContain(RuleLoader.Load(rules).Errors, e => e.ToString().Contains("defaultModel", StringComparison.Ordinal));
    }

    [Fact]
    public void Setup_shows_a_set_default_model_and_can_change_it()
    {
        var rules = Path.Join(_temp, "rules-set");
        Directory.CreateDirectory(rules);
        File.WriteAllText(Path.Join(rules, "yaar.json"), """{ "defaultModel": "model-a" }""");
        ProjectSettings.Save(Path.Join(_temp, "projects.json"), new Project("demo", "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app", rules));
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader("\nsecret-key\nhttps://llm.example.local\n2\n");
        using var endpoint = new Endpoint();

        var code = SetupCommand.Run(
            ["--skills-dir", Path.Join(_temp, "skills"), "--models-file", Path.Join(_temp, "models.json"),
             "--projects-file", Path.Join(_temp, "projects.json"), "--no-path"],
            output, input, _ => null, endpoint, new MemoryKeys());

        Assert.Equal(0, code);
        var text = output.ToString();
        Assert.Contains("Project demo: default model for rules without their own model: model-a", text, StringComparison.Ordinal);
        Assert.Contains("* 1  model-a", text, StringComparison.Ordinal);
        Assert.Contains("Enter keeps model-a", text, StringComparison.Ordinal);
        Assert.Contains("\"defaultModel\": \"model-b\"", File.ReadAllText(Path.Join(rules, "yaar.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void Failures_are_explained_in_plain_words()
    {
        var url = new Uri("https://llm.example.local/v1/");
        var dns = new HttpRequestException("x", new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.HostNotFound));

        Assert.Contains("cannot be resolved (DNS)", SetupCommand.Explain(dns, url).What, StringComparison.Ordinal);
        Assert.Contains("rejected the API key", SetupCommand.Explain(new InvalidOperationException("model endpoint answered 401: no"), url).What, StringComparison.Ordinal);
        Assert.Contains("did not answer in time", SetupCommand.Explain(new TaskCanceledException(), url).What, StringComparison.Ordinal);
    }

    [Fact]
    public void Copilot_without_sign_in_is_explained_and_does_not_crash()
    {
        var rpc = new Microsoft.Copilot.RemoteRpcException("Not authenticated. Please authenticate first.", -32000);
        var plain = Yaar.Copilot.CopilotBackend.Plain(rpc);
        var wrapped = new InvalidOperationException("GitHub Copilot models not available (" + plain.Message + "); …", plain);

        var (what, hint) = SetupCommand.Explain(wrapped, new Uri("https://api.githubcopilot.com/"));

        Assert.Equal(Yaar.Copilot.CopilotBackend.NotSignedIn, plain.Message);
        Assert.Contains("not signed in to GitHub Copilot", what, StringComparison.Ordinal);
        Assert.Contains("copilot login", hint, StringComparison.Ordinal);
        Assert.StartsWith("GitHub Copilot: ", Yaar.Copilot.CopilotBackend.Plain(new Microsoft.Copilot.RemoteRpcException("quota", -1)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Setup_from_the_installation_asks_nothing_about_the_path()
    {
        using var output = new StringWriter();
        using var input = new StringReader("");
        var added = new List<string>();

        SetupCommand.AddToPath(output, input, @"C:\Users\me\AppData\Local\Yaar\current", _ => true, added.Add);

        Assert.Equal(@"PATH already contains C:\Users\me\AppData\Local\Yaar\current" + Environment.NewLine, output.ToString());
        Assert.Empty(added);
    }

    [Fact]
    public void Setup_from_the_zip_still_offers_the_path()
    {
        using var output = new StringWriter();
        using var input = new StringReader("y\n");
        var added = new List<string>();

        SetupCommand.AddToPath(output, input, @"C:\tools\yaar", _ => false, added.Add);

        Assert.Contains("Add C:\\tools\\yaar to your PATH", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(new[] { @"C:\tools\yaar" }, added);
    }

    [Fact]
    public void Version_names_commit_build_time_and_path()
    {
        var text = SetupCommand.Describe();

        Assert.Matches(@"^yaar [0-9A-Za-z.\-]+(\+[0-9a-f]{7})? \(built (\d{4}-\d{2}-\d{2} \d{2}:\d{2}|unknown), .+\)$", text);
        if (SetupCommand.Commit is { } commit)
        {
            Assert.Contains("+" + commit + " ", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Build_from_a_git_checkout_has_the_commit()
    {
        // CI always builds from a git checkout; locally the source may be a copy without git (change fix-version-commit).
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true")
        {
            return;
        }

        var sha = Environment.GetEnvironmentVariable("GITHUB_SHA");
        Assert.NotNull(SetupCommand.Commit);
        Assert.Matches("^[0-9a-f]{7}$", SetupCommand.Commit);
        if (!string.IsNullOrEmpty(sha) && Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") == "push")
        {
            Assert.StartsWith(SetupCommand.Commit, sha, StringComparison.Ordinal);
        }
    }
}
