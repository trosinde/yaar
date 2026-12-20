using System.Globalization;
using System.Text.Json;

namespace Yade.Core.Models;

/// <summary>Price of a model in USD per million tokens.</summary>
public sealed record ModelPrice(decimal InputPerMillion, decimal OutputPerMillion)
{
    public decimal Cost(long inputTokens, long outputTokens) =>
        (inputTokens * InputPerMillion + outputTokens * OutputPerMillion) / 1_000_000m;

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{InputPerMillion:0.00}/{OutputPerMillion:0.00} USD per 1M");
}

/// <summary>Machine settings of the model endpoint, file <c>models.json</c> (design D1).</summary>
/// <param name="Copilot">True when <c>"copilot": { "enabled": true }</c>: the models of the user's GitHub Copilot license are
/// offered too, as <c>copilot/&lt;id&gt;</c>.</param>
/// <param name="BaseUrl">The OpenAI-format endpoint; null when only GitHub Copilot is used, or no source at all (change
/// change-model-access-optional).</param>
public sealed record ModelSettings(Uri? BaseUrl, string ApiKeyEnvironmentVariable, IReadOnlyDictionary<string, ModelPrice> Prices, bool Copilot = false)
{
    public const string FileName = "models.json";

    /// <summary>True when an endpoint is configured (API key and base URL).</summary>
    public bool Endpoint => BaseUrl is not null;

    /// <summary>The endpoint's base URL; throws with a readable reason when the endpoint is not used.</summary>
    public Uri RequireBaseUrl() =>
        BaseUrl ?? throw new InvalidOperationException(Copilot
            ? "no model endpoint configured (only GitHub Copilot); run yade setup to add one"
            : "no model endpoint configured; run yade setup to add one");
    public const string EnvironmentVariable = "YADE_MODELS";
    public const string DefaultKeyVariable = "YADE_API_KEY";

    /// <summary>Option, else <c>YADE_MODELS</c>, else <c>models.json</c> in the local application data folder.</summary>
    public static string ResolvePath(string? option, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (!string.IsNullOrWhiteSpace(option))
        {
            return option;
        }

        var fromEnvironment = environment(EnvironmentVariable);
        return !string.IsNullOrWhiteSpace(fromEnvironment)
            ? fromEnvironment
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yade", FileName);
    }

    /// <summary>Reads the settings; throws <see cref="InvalidOperationException"/> with a readable message.</summary>
    public static ModelSettings Load(string file)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        if (!File.Exists(file))
        {
            throw new InvalidOperationException($"settings file not found: {file}");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"{file}: invalid JSON: {ex.Message}", ex);
        }

        using (document)
        {
            var json = document.RootElement;
            if (json.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException($"{file}: expected an object with baseUrl and prices");
            }

            var copilot = ReadCopilot(json, file);
            // The endpoint can be switched off without losing its URL (change fix-setup-keeps-endpoint), also while Copilot
            // is off: then there is no model access (change change-model-access-optional).
            var baseUrl = !ReadEndpointEnabled(json, file) || (copilot && !json.TryGetProperty("baseUrl", out _)) ? null : ReadBaseUrl(json, file);
            return new ModelSettings(baseUrl, ReadKeyVariable(json, file), ReadPrices(json, file), copilot);
        }
    }

    private static Uri ReadBaseUrl(JsonElement json, string file)
    {
        if (!json.TryGetProperty("baseUrl", out var value)
            || value.ValueKind != JsonValueKind.String
            || !Uri.TryCreate(value.GetString(), UriKind.Absolute, out var url)
            || url.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException($"{file}: baseUrl: expected an http or https URL");
        }

        if (url.UserInfo.Length > 0)
        {
            throw new InvalidOperationException($"{file}: baseUrl: must not contain user information");
        }

        // A trailing slash keeps relative paths ("models") below the last segment.
        return new Uri(Normalize(url) + "/");
    }

    /// <summary>Turns what the user typed into the OpenAI-format base URL: a bare host gets <c>/v1</c>; a pasted
    /// <c>/anthropic</c>, <c>/v1/messages</c> or <c>/chat/completions</c> endpoint is reduced to <c>/v1</c> of the same host.
    /// All vendors answer on the OpenAI format there (docs/spikes/model-endpoint.md). Any other path is kept.</summary>
    public static string Normalize(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var path = url.AbsolutePath.TrimEnd('/');
        string[] suffixes = ["/v1/messages", "/v1/chat/completions", "/chat/completions", "/anthropic", "/models"];
        if (suffixes.FirstOrDefault(s => path.EndsWith(s, StringComparison.OrdinalIgnoreCase)) is { } suffix)
        {
            var replacement = suffix.StartsWith("/v1", StringComparison.Ordinal) || suffix == "/anthropic" ? "/v1" : "";
            path = string.Concat(path.AsSpan(0, path.Length - suffix.Length), replacement);
        }

        if (path.Length == 0)
        {
            path = "/v1";
        }

        return url.GetLeftPart(UriPartial.Authority) + path;
    }

    private static string ReadKeyVariable(JsonElement json, string file)
    {
        if (!json.TryGetProperty("apiKeyEnv", out var value))
        {
            return DefaultKeyVariable;
        }

        return value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : throw new InvalidOperationException($"{file}: apiKeyEnv: expected the name of an environment variable");
    }

    /// <summary><c>"endpoint": { "enabled": false }</c> keeps <c>baseUrl</c> in the file but does not use it.</summary>
    private static bool ReadEndpointEnabled(JsonElement json, string file)
    {
        if (!json.TryGetProperty("endpoint", out var value))
        {
            return true;
        }

        return value.ValueKind == JsonValueKind.Object && value.TryGetProperty("enabled", out var enabled)
            && enabled.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? enabled.GetBoolean()
            : throw new InvalidOperationException($"{file}: endpoint: expected {{ \"enabled\": true }} or {{ \"enabled\": false }}");
    }

    private static bool ReadCopilot(JsonElement json, string file)
    {
        if (!json.TryGetProperty("copilot", out var value))
        {
            return false;
        }

        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }

        return value.ValueKind == JsonValueKind.Object && value.TryGetProperty("enabled", out var enabled)
            && enabled.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? enabled.GetBoolean()
            : throw new InvalidOperationException($"{file}: copilot: expected true, false or {{ \"enabled\": true }}");
    }

    private static Dictionary<string, ModelPrice> ReadPrices(JsonElement json, string file)
    {
        var prices = new Dictionary<string, ModelPrice>(StringComparer.Ordinal);
        if (!json.TryGetProperty("prices", out var list))
        {
            return prices;
        }

        if (list.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"{file}: prices: expected an object with one entry per model");
        }

        foreach (var entry in list.EnumerateObject())
        {
            prices[entry.Name] = new ModelPrice(
                Price(entry, "inputPerMillion", file),
                Price(entry, "outputPerMillion", file));
        }

        return prices;
    }

    private static decimal Price(JsonProperty model, string name, string file)
    {
        if (model.Value.ValueKind == JsonValueKind.Object
            && model.Value.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetDecimal(out var price)
            && price >= 0)
        {
            return price;
        }

        throw new InvalidOperationException($"{file}: prices.{model.Name}.{name}: expected a number of 0 or more");
    }
}
