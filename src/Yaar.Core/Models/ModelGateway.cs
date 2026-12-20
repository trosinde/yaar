using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yaar.Core.Models;

/// <summary>A read-only tool the model may call.</summary>
public interface IReadTool
{
    string Name { get; }

    string Description { get; }

    /// <summary>JSON schema (an object) of the arguments.</summary>
    string ParametersSchema { get; }

    /// <summary>Runs the tool; the returned text goes back to the model.</summary>
    string Execute(JsonElement arguments);
}

/// <summary>Result of one gateway call: tokens and cost are summed over all tool rounds.</summary>
/// <param name="CostUsd">Estimated cost in USD; null when the model has no price.</param>
/// <param name="UsageMissing">True when an answer had no usage; its tokens count as 0.</param>
public sealed record GatewayResult(
    JsonElement Json, string RawText, long InputTokens, long OutputTokens, decimal? CostUsd, bool UsageMissing, int Rounds)
{
    /// <summary>The model that answered instead, when the endpoint failed and the fallback provider took over
    /// (decision 38); null when the requested model answered.</summary>
    public string? FallbackModel { get; init; }

    /// <summary>Why the endpoint failed, when <see cref="FallbackModel"/> answered.</summary>
    public string? FallbackReason { get; init; }
}

/// <summary>One call per rule with forced JSON and read tools (design D3, D4).</summary>
public sealed class ModelGateway(ModelSettings settings, HttpClient http, string apiKey)
{
    public const int DefaultMaxToolRounds = 8;
    private const int DefaultMaxOutputTokens = 16_000;

    /// <summary>Creates a gateway with the key from the variable named in the settings, else from the key store.</summary>
    public static ModelGateway Create(ModelSettings settings, HttpClient http, Func<string, string?> environment, IKeyStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new ModelGateway(settings, http, settings.Endpoint ? ApiKey.Read(settings.ApiKeyEnvironmentVariable, environment, store) : "");
    }

    /// <summary>Serves the models whose id starts with its prefix (e.g. GitHub Copilot); null: endpoint only.</summary>
    public IModelBackend? Backend { get; init; }

    /// <summary>The same model of <see cref="Backend"/> for an endpoint model, used when the endpoint call fails
    /// (error status, budget, network, time-out); a wrong answer is not retried (decision 38).</summary>
    public Func<ModelInfo, ModelInfo?>? FallbackFor { get; init; }

    public async Task<GatewayResult> RunAsync(
        ModelInfo model,
        string system,
        string user,
        IReadOnlyList<IReadTool>? tools = null,
        int maxToolRounds = DefaultMaxToolRounds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        tools ??= [];
        if (Backend is { } backend && model.Id.StartsWith(backend.Prefix, StringComparison.Ordinal))
        {
            return await backend.RunAsync(model, system, user, tools, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            return await RunEndpointAsync(model, system, user, tools, maxToolRounds, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ModelUnavailableException or HttpRequestException or TaskCanceledException
            && !cancellationToken.IsCancellationRequested
            && Backend is { } fallbackBackend
            && FallbackFor?.Invoke(model) is { } fallback
            && fallback.Id.StartsWith(fallbackBackend.Prefix, StringComparison.Ordinal))
        {
            var answer = await fallbackBackend.RunAsync(fallback, system, user, tools, cancellationToken).ConfigureAwait(false);
            return answer with { FallbackModel = fallback.Id, FallbackReason = ex.Message };
        }
    }

    private async Task<GatewayResult> RunEndpointAsync(
        ModelInfo model, string system, string user, IReadOnlyList<IReadTool> tools, int maxToolRounds, CancellationToken cancellationToken)
    {
        var messages = new JsonArray
        {
            new JsonObject { ["role"] = "system", ["content"] = system },
            new JsonObject { ["role"] = "user", ["content"] = user },
        };

        long input = 0, output = 0;
        var usageMissing = false;
        for (var round = 1; round <= maxToolRounds + 1; round++)
        {
            var answer = await PostAsync(model, messages, tools, cancellationToken).ConfigureAwait(false);
            var usage = answer["usage"];
            if (usage is null)
            {
                usageMissing = true;
            }
            else
            {
                input += usage["prompt_tokens"]?.GetValue<long>() ?? 0;
                output += usage["completion_tokens"]?.GetValue<long>() ?? 0;
            }

            var message = answer["choices"]?[0]?["message"]
                ?? throw new InvalidOperationException($"model {model.Id} returned no message");
            if (message["tool_calls"] is JsonArray calls && calls.Count > 0)
            {
                if (round > maxToolRounds)
                {
                    throw new InvalidOperationException("tool round limit reached");
                }

                messages.Add(message.DeepClone());
                foreach (var call in calls)
                {
                    messages.Add(RunTool(call!, tools));
                }

                continue;
            }

            var raw = message["content"]?.GetValue<string>() ?? "";
            return new GatewayResult(
                ParseJson(model.Id, raw), raw, input, output, model.Price?.Cost(input, output), usageMissing, round);
        }

        throw new InvalidOperationException("tool round limit reached");
    }

    /// <summary>Sends a tiny request to check that the model answers; returns null when it does, else a short reason.</summary>
    public async Task<string?> ProbeAsync(ModelInfo model, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (Backend is { } backend && model.Id.StartsWith(backend.Prefix, StringComparison.Ordinal))
        {
            return await backend.ProbeAsync(model, cancellationToken).ConfigureAwait(false);
        }

        var request = new JsonObject
        {
            ["model"] = model.Id,
            ["messages"] = new JsonArray { new JsonObject { ["role"] = "user", ["content"] = "Reply with: ok" } },
            ["max_completion_tokens"] = 64,
        };
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(settings.RequireBaseUrl(), "chat/completions"))
            {
                Content = new StringContent(request.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
            };
            message.Headers.Authorization = new("Bearer", apiKey);
            using var response = await http.SendAsync(message, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return $"{(int)response.StatusCode}: {(body.Length > 120 ? body[..120] : body)}".ReplaceLineEndings(" ");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return ex.Message;
        }
    }

    internal static ModelUnavailableException EndpointError(HttpResponseMessage response, string body)
    {
        var shown = body.Length > 200 ? body[..200] : body;
        var status = (int)response.StatusCode;
        return new ModelUnavailableException($"model endpoint answered {status}: {shown}", ModelUnavailableException.IsTransient(status), status);
    }

    private async Task<JsonNode> PostAsync(
        ModelInfo model, JsonArray messages, IReadOnlyList<IReadTool> tools, CancellationToken cancellationToken)
    {
        var request = new JsonObject
        {
            ["model"] = model.Id,
            ["messages"] = messages.DeepClone(),
            ["response_format"] = new JsonObject { ["type"] = "json_object" },
            ["max_completion_tokens"] = Math.Min(DefaultMaxOutputTokens, model.MaxOutputTokens ?? DefaultMaxOutputTokens),
        };
        if (tools.Count > 0)
        {
            var list = new JsonArray();
            foreach (var tool in tools)
            {
                list.Add(new JsonObject
                {
                    ["type"] = "function",
                    ["function"] = new JsonObject
                    {
                        ["name"] = tool.Name,
                        ["description"] = tool.Description,
                        ["parameters"] = JsonNode.Parse(tool.ParametersSchema),
                    },
                });
            }

            request["tools"] = list;
            request["tool_choice"] = "auto";
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(settings.RequireBaseUrl(), "chat/completions"))
        {
            Content = new StringContent(request.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
        };
        message.Headers.Authorization = new("Bearer", apiKey);
        using var response = await http.SendAsync(message, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw EndpointError(response, body);
        }

        try
        {
            return JsonNode.Parse(body) ?? throw new JsonException("empty answer");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("model endpoint answered invalid JSON", ex);
        }
    }

    private static JsonObject RunTool(JsonNode call, IReadOnlyList<IReadTool> tools)
    {
        var id = call["id"]?.GetValue<string>();
        var name = call["function"]?["name"]?.GetValue<string>();
        var tool = tools.FirstOrDefault(t => t.Name == name);
        string text;
        if (tool is null)
        {
            text = $"error: unknown tool '{name}'";
        }
        else
        {
            try
            {
                using var arguments = JsonDocument.Parse(call["function"]?["arguments"]?.GetValue<string>() ?? "{}");
                text = tool.Execute(arguments.RootElement);
            }
            catch (Exception ex) when (ex is JsonException or IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
            {
                text = "error: " + ex.Message;
            }
        }

        return new JsonObject { ["role"] = "tool", ["tool_call_id"] = id, ["content"] = text };
    }

    /// <summary>Removes a markdown fence around the JSON and requires a JSON object.</summary>
    /// <summary>The JSON object of an answer (a code fence around it is removed); throws with the model id when there is none.</summary>
    public static JsonElement ParseJson(string modelId, string text)
    {
        var trimmed = text.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstLine = trimmed.IndexOf('\n', StringComparison.Ordinal);
            var end = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (firstLine >= 0 && end > firstLine)
            {
                trimmed = trimmed[(firstLine + 1)..end].Trim();
            }
        }

        try
        {
            using var document = JsonDocument.Parse(trimmed);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                return document.RootElement.Clone();
            }
        }
        catch (JsonException)
        {
            // Reported below with the same message.
        }

        throw new InvalidOperationException($"model {modelId} did not return a JSON object");
    }
}

/// <summary>Reads the API key from the environment, else from the key store; it is never printed.</summary>
public static class ApiKey
{
    public static string Read(string variable, Func<string, string?> environment, IKeyStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var value = environment(variable);
        if (string.IsNullOrWhiteSpace(value) && store is not null)
        {
            value = store.Read(ProtectedKeyStore.Target(variable));
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"environment variable {variable} is not set and no key is stored; run 'yaar models key set'");
            }
        }

        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"environment variable {variable} is not set")
            : value.Trim();
    }
}
