using System.Text.Json;
using Yaar.Core.Models;

namespace Yaar.Core.Tests;

/// <summary>Replies from a queue and records the request bodies; no network.</summary>
internal sealed class FakeEndpoint(params (int Status, string Body)[] replies) : HttpMessageHandler
{
    private readonly Queue<(int Status, string Body)> _replies = new(replies);

    public List<string> Requests { get; } = [];

    public List<string?> Authorizations { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.Content is null ? request.RequestUri!.AbsolutePath : await request.Content.ReadAsStringAsync(cancellationToken));
        Authorizations.Add(request.Headers.Authorization?.Parameter);
        var (status, body) = _replies.Dequeue();
        return new HttpResponseMessage((System.Net.HttpStatusCode)status) { Content = new StringContent(body) };
    }
}

public sealed class ModelAccessTests : IDisposable
{
    private readonly List<HttpClient> _clients = [];

    private const string Key = "test-key-123";

    private static readonly ModelSettings Settings = new(
        new Uri("https://llm.example.local/v1/"),
        "YAAR_API_KEY",
        new Dictionary<string, ModelPrice> { ["model-a"] = new(2.0m, 8.0m) });

    private static readonly ModelInfo ModelA = new("model-a", 1_000_000, 128_000, new ModelPrice(2.0m, 8.0m));

    private static string Answer(string content, long input = 1000, long output = 500, string finish = "stop") =>
        JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { role = "assistant", content }, finish_reason = finish } },
            usage = new { prompt_tokens = input, completion_tokens = output },
        });

    private static string ToolAnswer(string args, long input = 100, long output = 10) =>
        JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new
                {
                    message = new
                    {
                        role = "assistant",
                        content = default(string),
                        tool_calls = new[] { new { id = "c1", type = "function", function = new { name = "read_file", arguments = args } } },
                    },
                },
            },
            usage = new { prompt_tokens = input, completion_tokens = output },
        });

    private ModelGateway Gateway(FakeEndpoint endpoint) => new(Settings, Client(endpoint), Key);

    private HttpClient Client(HttpMessageHandler? handler = null)
    {
        var client = handler is null ? new HttpClient() : new HttpClient(handler);
        _clients.Add(client);
        return client;
    }

    public void Dispose()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }
    }

    private sealed class ReadFile : IReadTool
    {
        public string? LastPath { get; private set; }

        public string Name => "read_file";

        public string Description => "Reads a file.";

        public string ParametersSchema => """{"type":"object","properties":{"path":{"type":"string"}},"required":["path"]}""";

        public string Execute(JsonElement arguments)
        {
            LastPath = arguments.GetProperty("path").GetString();
            return "file text";
        }
    }

    [Fact]
    public async Task Catalog_joins_prices_and_reports_unknown_models()
    {
        const string list = """{"data":[{"id":"model-b","max_input_tokens":10},{"id":"model-a","max_input_tokens":1000000,"max_output_tokens":128000}]}""";
        var endpoint = new FakeEndpoint((200, list));

        var catalog = await ModelCatalog.LoadAsync(Settings, Client(endpoint), Key, TestContext.Current.CancellationToken);

        Assert.Equal(new ModelPrice(2.0m, 8.0m), catalog.Require("model-a").Price);
        Assert.Null(catalog.Require("model-b").Price);
        Assert.Null(catalog.Require("model-b").MaxOutputTokens);
        var error = Assert.Throws<InvalidOperationException>(() => catalog.Require("model-x"));
        Assert.Equal("unknown model 'model-x'; available: model-a, model-b", error.Message);
        Assert.Equal("/v1/models", endpoint.Requests[0]);
        Assert.Equal(Key, endpoint.Authorizations[0]);
    }

    [Fact]
    public async Task Plain_and_fenced_json_are_returned_with_cost()
    {
        var endpoint = new FakeEndpoint((200, Answer("{\"findings\":[]}")), (200, Answer("```json\n{\"findings\":[1]}\n```")));
        var gateway = Gateway(endpoint);

        var plain = await gateway.RunAsync(ModelA, "system", "user", cancellationToken: TestContext.Current.CancellationToken);
        var fenced = await gateway.RunAsync(ModelA, "system", "user", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, plain.Json.GetProperty("findings").GetArrayLength());
        Assert.Equal(1, fenced.Json.GetProperty("findings").GetArrayLength());
        Assert.Equal(0.006m, plain.CostUsd);
        Assert.Equal((1000, 500), (plain.InputTokens, plain.OutputTokens));
        Assert.Contains("\"response_format\":{\"type\":\"json_object\"}", endpoint.Requests[0], StringComparison.Ordinal);
        Assert.Contains("\"model\":\"model-a\"", endpoint.Requests[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Text_without_json_object_is_asked_for_once_more_and_fails_with_the_reason_and_the_cost()
    {
        var endpoint = new FakeEndpoint((200, Answer("Let me look first.")), (200, Answer("Looks fine to me.", 2000, 50)));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Gateway(endpoint).RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("model model-a did not return a JSON object (17 characters of text, finish reason stop)", error.Message);
        Assert.Equal(2, endpoint.Requests.Count);
        Assert.Contains("Let me look first.", endpoint.Requests[1], StringComparison.Ordinal);
        Assert.Contains(ModelGateway.OnlyTheObject, endpoint.Requests[1], StringComparison.Ordinal);
        Assert.Equal(new ModelSpend(3000, 550, 0.0104m), ModelSpend.Of(error));
    }

    [Fact]
    public async Task Corrected_answer_counts_with_the_tokens_of_both_requests()
    {
        var endpoint = new FakeEndpoint((200, ToolAnswer("{\"path\":\"a\"}")), (200, Answer("The change follows the rule.")), (200, Answer("{\"findings\":[]}")));

        var result = await Gateway(endpoint).RunAsync(ModelA, "s", "u", [new ReadFile()], cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, result.Json.GetProperty("findings").GetArrayLength());
        Assert.Equal((2100L, 1010L, false), (result.InputTokens, result.OutputTokens, result.LimitReached));
        Assert.Contains("\"tool_choice\":\"auto\"", endpoint.Requests[1], StringComparison.Ordinal);
        Assert.Contains("\"tool_choice\":\"none\"", endpoint.Requests[2], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("length", "cut off at 16000 output tokens")]
    [InlineData("content_filter", "empty answer, finish reason content_filter")]
    public async Task Cut_off_or_filtered_answer_is_not_asked_again(string finish, string reason)
    {
        var endpoint = new FakeEndpoint((200, Answer(finish == "length" ? "{\"findings\":[{\"file\":" : "", finish: finish)));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Gateway(endpoint).RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal($"model model-a did not return a JSON object ({reason})", error.Message);
        Assert.Single(endpoint.Requests);
    }

    [Fact]
    public async Task Empty_answer_is_asked_again_without_an_empty_message()
    {
        var endpoint = new FakeEndpoint((200, Answer("")), (200, Answer("")));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Gateway(endpoint).RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken));

        Assert.EndsWith("(empty answer, finish reason stop)", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("\"role\":\"assistant\"", endpoint.Requests[1], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("I checked the files. {\"findings\":[]}")]
    [InlineData("{\"findings\":[]}\nNothing else to report [see the rule].")]
    [InlineData("Result:\n```json\n{\"findings\":[]}\n```\nDone.")]
    [InlineData("Found: {\"findings\":[],\"note\":\"if (x) { return; } // } {\"}")]
    public void One_object_in_text_is_found(string text) =>
        Assert.Equal(0, ModelGateway.FindObject(text)!.Value.GetProperty("findings").GetArrayLength());

    [Theory]
    [InlineData("")]
    [InlineData("no object")]
    [InlineData("[{\"findings\":[]}]")]
    [InlineData("Here: [{\"findings\":[]}]")]
    [InlineData("{\"findings\":[]} or {\"findings\":[1]}")]
    [InlineData("{\"findings\":[{\"file\":\"a.cs\",\"line\":1}")]
    public void No_several_or_broken_objects_are_not_guessed(string text) => Assert.Null(ModelGateway.FindObject(text));

    [Fact]
    public async Task Model_without_price_has_unknown_cost_and_missing_usage_is_flagged()
    {
        var noUsage = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = "{}" } } } });
        var gateway = Gateway(new FakeEndpoint((200, noUsage)));

        var result = await gateway.RunAsync(new ModelInfo("model-b", null, null, null), "s", "u", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Null(result.CostUsd);
        Assert.True(result.UsageMissing);
    }

    [Fact]
    public async Task Tool_call_runs_the_tool_and_sums_all_rounds()
    {
        var endpoint = new FakeEndpoint((200, ToolAnswer("{\"path\":\"a.txt\"}")), (200, Answer("{\"ok\":true}", 200, 20)));
        var tool = new ReadFile();

        var result = await Gateway(endpoint).RunAsync(ModelA, "s", "u", [tool], cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("a.txt", tool.LastPath);
        Assert.True(result.Json.GetProperty("ok").GetBoolean());
        Assert.Equal((300, 30, 2), (result.InputTokens, result.OutputTokens, result.Rounds));
        Assert.Contains("\"role\":\"tool\"", endpoint.Requests[1], StringComparison.Ordinal);
        Assert.Contains("file text", endpoint.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task At_the_limit_the_model_answers_with_what_it_has_read()
    {
        var endpoint = new FakeEndpoint((200, ToolAnswer("{\"path\":\"a\"}")), (200, ToolAnswer("{\"path\":\"b\"}")), (200, Answer("{\"findings\":[]}")));
        var tool = new ReadFile();

        var result = await Gateway(endpoint).RunAsync(ModelA, "s", "u", [tool], maxToolRounds: 2, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.LimitReached);
        Assert.Equal("b", tool.LastPath);
        Assert.Equal(3, endpoint.Requests.Count);
        Assert.Contains("[YAAR: 1 round left.", endpoint.Requests[1], StringComparison.Ordinal);
        Assert.Contains("\"tool_choice\":\"none\"", endpoint.Requests[2], StringComparison.Ordinal);
        Assert.Contains("No more files can be read.", endpoint.Requests[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rounds_left_are_named_only_near_the_limit()
    {
        var endpoint = new FakeEndpoint([.. Enumerable.Repeat((200, ToolAnswer("{\"path\":\"a\"}")), 6), (200, Answer("{}"))]);

        var result = await Gateway(endpoint).RunAsync(ModelA, "s", "u", [new ReadFile()], cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(result.LimitReached);
        Assert.DoesNotContain("rounds left", endpoint.Requests[5], StringComparison.Ordinal);
        Assert.Contains("[YAAR: 2 rounds left.", endpoint.Requests[6], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tool_call_after_the_limit_fails_and_keeps_the_cost()
    {
        var endpoint = new FakeEndpoint((200, ToolAnswer("{\"path\":\"a\"}")), (200, ToolAnswer("{\"path\":\"b\"}")), (200, ToolAnswer("{\"path\":\"c\"}")));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Gateway(endpoint).RunAsync(ModelA, "s", "u", [new ReadFile()], maxToolRounds: 2, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("tool round limit reached", error.Message);
        Assert.Equal((300L, 30L), (ModelSpend.Of(error)!.InputTokens, ModelSpend.Of(error)!.OutputTokens));
    }

    [Fact]
    public async Task Endpoint_without_tool_choice_none_is_asked_the_usual_way()
    {
        var endpoint = new FakeEndpoint((200, ToolAnswer("{\"path\":\"a\"}")), (400, "tool_choice none is not supported"), (200, Answer("{}")));

        var result = await Gateway(endpoint).RunAsync(ModelA, "s", "u", [new ReadFile()], maxToolRounds: 1, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.LimitReached);
        Assert.Contains("\"tool_choice\":\"auto\"", endpoint.Requests[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Endpoint_that_fails_after_some_rounds_keeps_their_cost_and_an_unreachable_one_has_none()
    {
        var late = await Assert.ThrowsAsync<ModelUnavailableException>(() => Gateway(new FakeEndpoint((200, ToolAnswer("{\"path\":\"a\"}")), (503, "down")))
            .RunAsync(ModelA, "s", "u", [new ReadFile()], cancellationToken: TestContext.Current.CancellationToken));
        var early = await Assert.ThrowsAsync<ModelUnavailableException>(() => Gateway(new FakeEndpoint((503, "down")))
            .RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(100, ModelSpend.Of(late)!.InputTokens);
        Assert.Null(ModelSpend.Of(early));
    }

    [Fact]
    public async Task Unknown_tool_is_answered_to_the_model()
    {
        var endpoint = new FakeEndpoint((200, ToolAnswer("{}")), (200, Answer("{}")));

        await Gateway(endpoint).RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains("error: unknown tool", endpoint.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Endpoint_error_and_missing_key_do_not_leak_the_key()
    {
        var gateway = Gateway(new FakeEndpoint((401, "unauthorized")));

        var error = await Assert.ThrowsAsync<ModelUnavailableException>(
            () => gateway.RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken));
        var missing = Assert.Throws<InvalidOperationException>(() => ModelGateway.Create(Settings, Client(), _ => null));

        Assert.StartsWith("model endpoint answered 401", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Key, error.ToString(), StringComparison.Ordinal);
        Assert.Equal("environment variable YAAR_API_KEY is not set", missing.Message);
    }

    [Fact]
    public void Settings_are_read_and_checked()
    {
        using var temp = new TempRoot()
            .With("ok.json", """{"baseUrl":"https://llm.example.local/v1","prices":{"model-a":{"inputPerMillion":1,"outputPerMillion":4}}}""")
            .With("bad-url.json", """{"baseUrl":"https://user:secret@llm.example.local/v1"}""")
            .With("negative.json", """{"baseUrl":"https://llm.example.local/v1","prices":{"m":{"inputPerMillion":-1,"outputPerMillion":4}}}""");

        var settings = ModelSettings.Load(Path.Join(temp.Root, "ok.json"));

        Assert.Equal("https://llm.example.local/v1/", settings.RequireBaseUrl().AbsoluteUri);
        Assert.Equal("YAAR_API_KEY", settings.ApiKeyEnvironmentVariable);
        Assert.Equal(new ModelPrice(1, 4), settings.Prices["model-a"]);
        Assert.Contains("must not contain user information",
            Assert.Throws<InvalidOperationException>(() => ModelSettings.Load(Path.Join(temp.Root, "bad-url.json"))).Message, StringComparison.Ordinal);
        Assert.Contains("prices.m.inputPerMillion",
            Assert.Throws<InvalidOperationException>(() => ModelSettings.Load(Path.Join(temp.Root, "negative.json"))).Message, StringComparison.Ordinal);
        Assert.StartsWith("settings file not found:",
            Assert.Throws<InvalidOperationException>(() => ModelSettings.Load(Path.Join(temp.Root, "none.json"))).Message, StringComparison.Ordinal);
        Assert.Equal("opt.json", ModelSettings.ResolvePath("opt.json", _ => "env.json"));
        Assert.Equal("env.json", ModelSettings.ResolvePath(null, _ => "env.json"));
    }

    [Theory]
    [InlineData("https://llm.example.local", "https://llm.example.local/v1")]
    [InlineData("https://llm.example.local/", "https://llm.example.local/v1")]
    [InlineData("https://llm.example.local/anthropic", "https://llm.example.local/v1")]
    [InlineData("https://llm.example.local/v1/messages", "https://llm.example.local/v1")]
    [InlineData("https://llm.example.local/v1/chat/completions", "https://llm.example.local/v1")]
    [InlineData("https://llm.example.local/v1", "https://llm.example.local/v1")]
    [InlineData("https://llm.example.local/gateway/v2", "https://llm.example.local/gateway/v2")]
    public void Base_url_is_completed_to_the_openai_endpoint(string typed, string expected) =>
        Assert.Equal(expected, ModelSettings.Normalize(new Uri(typed)));

    private sealed class MemoryStore(string? value) : IKeyStore
    {
        public string? Read(string target) => target == "yaar/YAAR_API_KEY" ? value : null;

        public void Write(string target, string secret) => throw new NotSupportedException();

        public bool Delete(string target) => throw new NotSupportedException();
    }

    [Fact]
    public void Key_comes_from_the_environment_first_then_from_the_store()
    {
        Assert.Equal("from-env", ApiKey.Read("YAAR_API_KEY", _ => "from-env", new MemoryStore("from-store")));
        Assert.Equal("from-store", ApiKey.Read("YAAR_API_KEY", _ => null, new MemoryStore(" from-store ")));
        Assert.Equal(
            "environment variable YAAR_API_KEY is not set and no key is stored; run 'yaar models key set'",
            Assert.Throws<InvalidOperationException>(() => ApiKey.Read("YAAR_API_KEY", _ => null, new MemoryStore(null))).Message);
    }

    public static bool IsWindows => OperatingSystem.IsWindows();

    [Fact(SkipUnless = nameof(IsWindows), SkipType = typeof(ModelAccessTests), Skip = "DPAPI is Windows only")]
    public void Protected_key_store_round_trip()
    {
        using var temp = new TempRoot();
        var store = new ProtectedKeyStore(temp.Root);
        var target = ProtectedKeyStore.Target("YAAR_TEST_KEY");

        Assert.Null(store.Read(target));

        store.Write(target, "secret-value-äöü");

        Assert.Equal("secret-value-äöü", store.Read(target));
        Assert.DoesNotContain("secret-value", File.ReadAllText(Directory.GetFiles(temp.Root)[0], System.Text.Encoding.Latin1), StringComparison.Ordinal);
        Assert.True(store.Delete(target));
        Assert.Null(store.Read(target));
        Assert.False(store.Delete(target));
    }

    private sealed class FakeBackend : IModelBackend
    {
        public List<string> Calls { get; } = [];

        public string Prefix => "copilot/";

        public Task<IReadOnlyList<ModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModelInfo>>([new ModelInfo("copilot/model-c", null, null, null)]);

        public Task<GatewayResult> RunAsync(ModelInfo model, string system, string user, IReadOnlyList<IReadTool> tools, CancellationToken cancellationToken = default)
        {
            Calls.Add(model.Id);
            using var document = JsonDocument.Parse("{\"findings\":[]}");
            return Task.FromResult(new GatewayResult(document.RootElement.Clone(), "{}", 1, 1, null, false, 1));
        }

        public Task<string?> ProbeAsync(ModelInfo model, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
    }

    [Fact]
    public async Task Prefixed_model_goes_to_the_backend_and_others_to_the_endpoint()
    {
        var backend = new FakeBackend();
        var endpoint = new FakeEndpoint((200, Answer("{\"findings\":[]}")));
        var gateway = new ModelGateway(Settings, Client(endpoint), Key) { Backend = backend };

        await gateway.RunAsync(new ModelInfo("copilot/model-c", null, null, null), "s", "u", cancellationToken: TestContext.Current.CancellationToken);
        await gateway.RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new[] { "copilot/model-c" }, backend.Calls);
        Assert.Single(endpoint.Requests);
    }

    [Fact]
    public async Task Failing_endpoint_falls_back_to_the_same_copilot_model()
    {
        var backend = new FakeBackend();
        var endpoint = new FakeEndpoint((422, "budget exceeded"), (200, Answer("no json")), (200, Answer("no json")));
        var gateway = new ModelGateway(Settings, Client(endpoint), Key)
        {
            Backend = backend,
            FallbackFor = m => m.Id == "model-a" ? new ModelInfo("copilot/model-c", null, null, null) : null,
        };

        var answer = await gateway.RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new[] { "copilot/model-c" }, backend.Calls);
        Assert.Equal("copilot/model-c", answer.FallbackModel);
        Assert.StartsWith("model endpoint answered 422", answer.FallbackReason, StringComparison.Ordinal);

        // A wrong answer of the endpoint is the model's answer, not a failure of the endpoint: no fallback.
        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Single(backend.Calls);
    }

    [Fact]
    public async Task Catalog_with_backend_models_keeps_the_endpoint_models()
    {
        var catalog = await ModelCatalog.LoadAsync(Settings, Client(new FakeEndpoint((200, """{"data":[{"id":"model-a"}]}"""))), Key, TestContext.Current.CancellationToken);

        var all = catalog.With(await new FakeBackend().ListModelsAsync(TestContext.Current.CancellationToken));

        Assert.Equal(new[] { "copilot/model-c", "model-a" }, all.Models.Select(m => m.Id));
        Assert.Equal(new ModelPrice(2.0m, 8.0m), all.Require("model-a").Price);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData(",\"copilot\":true", true)]
    [InlineData(",\"copilot\":{\"enabled\":true}", true)]
    [InlineData(",\"copilot\":{\"enabled\":false}", false)]
    public void Copilot_switch_is_read_from_the_settings(string part, bool expected)
    {
        var file = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", System.Globalization.CultureInfo.InvariantCulture) + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "{\"baseUrl\":\"https://llm.example.local/v1\"" + part + "}");
        try
        {
            Assert.Equal(expected, ModelSettings.Load(file).Copilot);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task Same_model_of_another_provider_is_found_by_name()
    {
        var endpoint = await ModelCatalog.LoadAsync(Settings, Client(new FakeEndpoint((200, """{"data":[{"id":"azure_ai/claude-sonnet-5-5"},{"id":"model-a"}]}"""))), Key, TestContext.Current.CancellationToken);
        var both = endpoint.With([new ModelInfo("copilot/claude-sonnet-5.5", null, null, null), new ModelInfo("copilot/gpt-only", null, null, null)], "copilot/");

        // Decision 38: the endpoint first, Copilot only as the fallback and for models the endpoint lacks.
        Assert.Equal("azure_ai/claude-sonnet-5-5", both.Require("azure_ai/claude-sonnet-5-5").Id);
        Assert.Equal("azure_ai/claude-sonnet-5-5", both.Require("copilot/claude-sonnet-5.5").Id);
        Assert.Equal("copilot/gpt-only", both.Require("gpt-only").Id);
        Assert.Equal("copilot/claude-sonnet-5.5", both.Fallback(both.Require("azure_ai/claude-sonnet-5-5"))?.Id);
        Assert.Null(both.Fallback(both.Require("copilot/gpt-only")));
        Assert.Null(both.Fallback(both.Require("model-a")));
        Assert.Null(endpoint.Fallback(endpoint.Require("azure_ai/claude-sonnet-5-5")));
        Assert.Equal("azure_ai/claude-sonnet-5-5", endpoint.Require("copilot/claude-sonnet-5.5").Id);
        Assert.Equal("azure_ai/claude-sonnet-5-5", endpoint.Require("azure_ai/claude-sonnet-5-5").Id);
        Assert.Equal("claude-sonnet-5-5", ModelCatalog.Name("copilot/Claude_Sonnet-5.5"));
        Assert.Throws<InvalidOperationException>(() => endpoint.Require("gpt-unknown"));
    }

    [Fact]
    public void Settings_without_endpoint_need_copilot()
    {
        var folder = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(folder);
        try
        {
            var copilotOnly = Path.Join(folder, "a.json");
            File.WriteAllText(copilotOnly, """{"copilot":{"enabled":true}}""");
            var nothing = Path.Join(folder, "b.json");
            File.WriteAllText(nothing, "{}");

            var settings = ModelSettings.Load(copilotOnly);

            Assert.False(settings.Endpoint);
            Assert.Throws<InvalidOperationException>(settings.RequireBaseUrl);
            Assert.Throws<InvalidOperationException>(() => ModelSettings.Load(nothing));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
