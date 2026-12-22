using System.Globalization;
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

    /// <summary>The model had used all its tool rounds and was told to answer with what it had read (change
    /// fix-lost-rule-answers): "nothing found" may be incomplete.</summary>
    public bool LimitReached { get; init; }
}

/// <summary>One call per rule with forced JSON and read tools (design D3, D4).</summary>
public sealed class ModelGateway(ModelSettings settings, HttpClient http, string apiKey)
{
    public const int DefaultMaxToolRounds = 8;
    private const int DefaultMaxOutputTokens = 16_000;

    /// <summary>From this number of rounds left on, the model is told how many there are.</summary>
    private const int RoundsLeftNotice = 2;

    private const string AnswerNow =
        "No more files can be read. Answer now with the JSON object, based on what you have read. Report only what you can prove from it.";

    /// <summary>The second question when an answer was not one JSON object (change fix-lost-rule-answers, design D4).</summary>
    public const string OnlyTheObject = "Your answer was not a single JSON object. Send only the JSON object, no other text.";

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
            // Rounds the endpoint answered before it failed are paid too.
            return (ModelSpend.Of(ex) is { } spent
                ? answer with { InputTokens = answer.InputTokens + spent.InputTokens, OutputTokens = answer.OutputTokens + spent.OutputTokens, CostUsd = answer.CostUsd + spent.CostUsd }
                : answer) with { FallbackModel = fallback.Id, FallbackReason = ex.Message };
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
        // At the limit and for a correction the model gets no tools: it has to answer.
        bool atLimit = false, corrected = false;
        try
        {
            for (var round = 1; ; round++)
            {
                var answer = atLimit || corrected
                    ? await PostClosingAsync(model, messages, tools, cancellationToken).ConfigureAwait(false)
                    : await PostAsync(model, messages, tools, "auto", cancellationToken).ConfigureAwait(false);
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

                var choice = answer["choices"]?[0];
                var message = choice?["message"]
                    ?? throw new InvalidOperationException($"model {model.Id} returned no message");
                var raw = message["content"] is JsonValue content && content.TryGetValue<string>(out var text) ? text : "";
                var finish = choice["finish_reason"] is JsonValue reason && reason.TryGetValue<string>(out var name) ? name : null;
                if (message["tool_calls"] is JsonArray calls && calls.Count > 0)
                {
                    if (atLimit)
                    {
                        throw new InvalidOperationException("tool round limit reached");
                    }

                    if (corrected)
                    {
                        throw NoObject(model.Id, raw, finish, MaxOutputTokens(model));
                    }

                    messages.Add(message.DeepClone());
                    foreach (var call in calls)
                    {
                        messages.Add(RunTool(call!, tools));
                    }

                    var left = maxToolRounds - round;
                    if (left <= 0)
                    {
                        atLimit = true;
                        messages.Add(new JsonObject { ["role"] = "user", ["content"] = AnswerNow });
                    }
                    else if (left <= RoundsLeftNotice)
                    {
                        // Part of the message only: the file text the quotes are checked against stays as it is.
                        var last = messages[^1]!;
                        last["content"] = last["content"]!.GetValue<string>()
                            + string.Create(CultureInfo.InvariantCulture, $"\n[YAAR: {left} {(left == 1 ? "round" : "rounds")} left. Ask for several files in one round.]");
                    }

                    continue;
                }

                if (FindObject(raw) is { } json)
                {
                    return new GatewayResult(json, raw, input, output, model.Price?.Cost(input, output), usageMissing, round) { LimitReached = atLimit };
                }

                // Cut off or filtered, it would end the same way again.
                if (corrected || finish is "length" or "content_filter")
                {
                    throw NoObject(model.Id, raw, finish, MaxOutputTokens(model));
                }

                corrected = true;
                if (raw.Length > 0)
                {
                    messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = raw });
                }

                messages.Add(new JsonObject { ["role"] = "user", ["content"] = OnlyTheObject });
            }
        }
        catch (Exception ex) when (ModelSpend.Note(ex, input, output, model.Price?.Cost(input, output)))
        {
            throw;
        }
    }

    /// <summary>A request the model has to answer without tools. The tools stay listed, because the conversation holds calls
    /// of them; an endpoint that does not know <c>tool_choice: none</c> (400) is asked the usual way.</summary>
    private async Task<JsonNode> PostClosingAsync(
        ModelInfo model, JsonArray messages, IReadOnlyList<IReadTool> tools, CancellationToken cancellationToken)
    {
        try
        {
            return await PostAsync(model, messages, tools, "none", cancellationToken).ConfigureAwait(false);
        }
        catch (ModelUnavailableException ex) when (ex.StatusCode == (int)HttpStatusCode.BadRequest && tools.Count > 0)
        {
            return await PostAsync(model, messages, tools, "auto", cancellationToken).ConfigureAwait(false);
        }
    }

    private static int MaxOutputTokens(ModelInfo model) => (int)Math.Min(DefaultMaxOutputTokens, model.MaxOutputTokens ?? DefaultMaxOutputTokens);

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
        ModelInfo model, JsonArray messages, IReadOnlyList<IReadTool> tools, string toolChoice, CancellationToken cancellationToken)
    {
        var request = new JsonObject
        {
            ["model"] = model.Id,
            ["messages"] = messages.DeepClone(),
            ["response_format"] = new JsonObject { ["type"] = "json_object" },
            ["max_completion_tokens"] = MaxOutputTokens(model),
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
            request["tool_choice"] = toolChoice;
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

    /// <summary>The JSON object of an answer; throws with the model id and the reason when there is not exactly one.</summary>
    public static JsonElement ParseJson(string modelId, string text) => FindObject(text) ?? throw NoObject(modelId, text, null, null);

    /// <summary>The one JSON object of an answer: the whole text, the content of a code fence, or the only object in the text
    /// around it (change fix-lost-rule-answers, design D3). Null when there is none, more than one, or a broken one: YAAR does
    /// not guess which one is meant.</summary>
    public static JsonElement? FindObject(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        if (Parse(trimmed) is { } whole)
        {
            return whole.ValueKind == JsonValueKind.Object ? whole : null;
        }

        var open = trimmed.IndexOf("```", StringComparison.Ordinal);
        var close = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        if (open >= 0 && close > open && trimmed.IndexOf('\n', open) is var line && line >= 0 && line < close
            && Parse(trimmed[(line + 1)..close].Trim()) is { ValueKind: JsonValueKind.Object } fenced)
        {
            return fenced;
        }

        return OnlyObjectIn(System.Text.Encoding.UTF8.GetBytes(trimmed));
    }

    private static JsonElement? Parse(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonElement? OnlyObjectIn(ReadOnlySpan<byte> text)
    {
        JsonElement? found = null;
        for (var at = 0; at < text.Length; at++)
        {
            if (text[at] is not ((byte)'{' or (byte)'['))
            {
                continue;
            }

            var reader = new Utf8JsonReader(text[at..]);
            JsonElement value;
            try
            {
                using var document = JsonDocument.ParseValue(ref reader);
                value = document.RootElement.Clone();
            }
            catch (JsonException)
            {
                if (text[at] == (byte)'[')
                {
                    // "[see the rule]" is text.
                    continue;
                }

                // A broken object may hold whole ones; taking one of them would be a guess.
                return null;
            }

            if (value.ValueKind == JsonValueKind.Object)
            {
                if (found is not null)
                {
                    return null;
                }

                found = value;
            }
            else if (value.EnumerateArray().Any(e => e.ValueKind == JsonValueKind.Object))
            {
                return null;
            }

            at += (int)reader.BytesConsumed - 1;
        }

        return found;
    }

    /// <summary>The error for an answer without a usable object. It says what came back, never the text itself: that may quote
    /// code, and errors are shown, exported and shared.</summary>
    private static InvalidOperationException NoObject(string modelId, string text, string? finish, int? maxOutputTokens)
    {
        var length = text.Trim().Length;
        var what = finish == "length"
            ? string.Create(CultureInfo.InvariantCulture, $"cut off at {maxOutputTokens} output tokens")
            : (length == 0 ? "empty answer" : string.Create(CultureInfo.InvariantCulture, $"{length} characters of text"))
                + (finish is { Length: > 0 and <= 40 } ? ", finish reason " + finish : "");
        return new InvalidOperationException($"model {modelId} did not return a JSON object ({what})");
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
