using System.Text.Json;
using Yade.Core.Models;

namespace Yade.Core.Tests;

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
        "YADE_API_KEY",
        new Dictionary<string, ModelPrice> { ["model-a"] = new(2.0m, 8.0m) });

    private static readonly ModelInfo ModelA = new("model-a", 1_000_000, 128_000, new ModelPrice(2.0m, 8.0m));

    private static string Answer(string content, long input = 1000, long output = 500) =>
        JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { role = "assistant", content } } },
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
    public async Task Text_without_json_object_fails()
    {
        var gateway = Gateway(new FakeEndpoint((200, Answer("Looks fine to me."))));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gateway.RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("model model-a did not return a JSON object", error.Message);
    }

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
    public async Task Tool_round_limit_stops_the_call()
    {
        var endpoint = new FakeEndpoint((200, ToolAnswer("{\"path\":\"a\"}")), (200, ToolAnswer("{\"path\":\"b\"}")), (200, ToolAnswer("{\"path\":\"c\"}")));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Gateway(endpoint).RunAsync(ModelA, "s", "u", [new ReadFile()], maxToolRounds: 2, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("tool round limit reached", error.Message);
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

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gateway.RunAsync(ModelA, "s", "u", cancellationToken: TestContext.Current.CancellationToken));
        var missing = Assert.Throws<InvalidOperationException>(() => ModelGateway.Create(Settings, Client(), _ => null));

        Assert.StartsWith("model endpoint answered 401", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Key, error.ToString(), StringComparison.Ordinal);
        Assert.Equal("environment variable YADE_API_KEY is not set", missing.Message);
    }

    [Fact]
    public void Settings_are_read_and_checked()
    {
        using var temp = new TempRoot()
            .With("ok.json", """{"baseUrl":"https://llm.example.local/v1","prices":{"model-a":{"inputPerMillion":1,"outputPerMillion":4}}}""")
            .With("bad-url.json", """{"baseUrl":"https://user:secret@llm.example.local/v1"}""")
            .With("negative.json", """{"baseUrl":"https://llm.example.local/v1","prices":{"m":{"inputPerMillion":-1,"outputPerMillion":4}}}""");

        var settings = ModelSettings.Load(Path.Join(temp.Root, "ok.json"));

        Assert.Equal("https://llm.example.local/v1/", settings.BaseUrl.AbsoluteUri);
        Assert.Equal("YADE_API_KEY", settings.ApiKeyEnvironmentVariable);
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
        public string? Read(string target) => target == "yade/YADE_API_KEY" ? value : null;

        public void Write(string target, string secret) => throw new NotSupportedException();

        public bool Delete(string target) => throw new NotSupportedException();
    }

    [Fact]
    public void Key_comes_from_the_environment_first_then_from_the_store()
    {
        Assert.Equal("from-env", ApiKey.Read("YADE_API_KEY", _ => "from-env", new MemoryStore("from-store")));
        Assert.Equal("from-store", ApiKey.Read("YADE_API_KEY", _ => null, new MemoryStore(" from-store ")));
        Assert.Equal(
            "environment variable YADE_API_KEY is not set and no key is stored; run 'yade models key set'",
            Assert.Throws<InvalidOperationException>(() => ApiKey.Read("YADE_API_KEY", _ => null, new MemoryStore(null))).Message);
    }

    public static bool IsWindows => OperatingSystem.IsWindows();

    [Fact(SkipUnless = nameof(IsWindows), SkipType = typeof(ModelAccessTests), Skip = "DPAPI is Windows only")]
    public void Protected_key_store_round_trip()
    {
        using var temp = new TempRoot();
        var store = new ProtectedKeyStore(temp.Root);
        var target = ProtectedKeyStore.Target("YADE_TEST_KEY");

        Assert.Null(store.Read(target));

        store.Write(target, "secret-value-äöü");

        Assert.Equal("secret-value-äöü", store.Read(target));
        Assert.DoesNotContain("secret-value", File.ReadAllText(Directory.GetFiles(temp.Root)[0], System.Text.Encoding.Latin1), StringComparison.Ordinal);
        Assert.True(store.Delete(target));
        Assert.Null(store.Read(target));
        Assert.False(store.Delete(target));
    }
}
