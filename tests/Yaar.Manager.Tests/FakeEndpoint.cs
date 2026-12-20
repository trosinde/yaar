using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yaar.Manager.Tests;

/// <summary>Fake model endpoint: lists three models and answers each chat call through <paramref name="answer"/>
/// (the user prompt in, the message content out). No network.</summary>
internal sealed class FakeEndpoint(Func<string, string> answer) : HttpMessageHandler
{
    public const string NoFindings = """{"findings":[]}""";

    /// <summary>Finds the swallowed exception of the demo bad case and nothing else.</summary>
    public static FakeEndpoint Correct() => new(user => user.Contains("// ignored", StringComparison.Ordinal)
        ? JsonSerializer.Serialize(new { findings = new[] { new { file = "src/Demo/OrderWorker.cs", line = 11, code = "catch (InvalidOperationException)", message = "Exception is swallowed.", fix = "Log the InvalidOperationException." } } })
        : NoFindings);

    /// <summary>Never finds anything: no model passes gate 1.</summary>
    public static FakeEndpoint Blind() => new(_ => NoFindings);

    private int _calls;

    public int Calls => _calls;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Get)
        {
            var list = JsonSerializer.Serialize(new { data = new[] { new { id = "model-a" }, new { id = "model-b" }, new { id = "gpt-4.1-mini" }, new { id = "gpt-4.1" } } });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(list) };
        }

        Interlocked.Increment(ref _calls);
        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        // The probe of the model check has one message, a review or measurement a system and a user prompt.
        var user = body["messages"]!.AsArray()[^1]!["content"]!.GetValue<string>();
        var content = JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { role = "assistant", content = answer(user) } } },
            usage = new { prompt_tokens = 1000, completion_tokens = 100 },
        });
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content) };
    }
}
