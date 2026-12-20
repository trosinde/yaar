using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yaar.Core.Tests;

/// <summary>Fake model endpoint for gym tests: lists models and answers chat calls through a script; no network.</summary>
/// <param name="script">Model id, user prompt and the number of the call for this model and prompt (1-based) give the
/// status and the message content.</param>
internal sealed class GymFakeEndpoint(string[] models, Func<string, string, int, (int Status, string Content)> script) : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, int> _calls = new(StringComparer.Ordinal);

    public ConcurrentQueue<string> ChatModels { get; } = new();

    /// <summary>Answer of a model that finds the swallowed exception of the demo bad case and nothing else.</summary>
    public static (int, string) Correct(string user) =>
        (200, user.Contains("// ignored", StringComparison.Ordinal) ? Finding("src/Demo/OrderWorker.cs", 11) : NoFindings);

    public const string NoFindings = """{"findings":[]}""";

    public static string Finding(string file, int line) =>
        JsonSerializer.Serialize(new { findings = new[] { new { file, line, code = "catch (InvalidOperationException)", message = "Exception is swallowed.", fix = "Log the InvalidOperationException." } } });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Get)
        {
            var list = JsonSerializer.Serialize(new { data = models.Select(id => new { id }) });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(list) };
        }

        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        var model = body["model"]!.GetValue<string>();
        var user = body["messages"]![1]!["content"]!.GetValue<string>();
        ChatModels.Enqueue(model);
        var call = _calls.AddOrUpdate(model + "\n" + user, 1, (_, n) => n + 1);
        var (status, content) = script(model, user, call);
        var answer = JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { role = "assistant", content } } },
            usage = new { prompt_tokens = 1000, completion_tokens = 100 },
        });
        return new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(status == 200 ? answer : "failure") };
    }
}
