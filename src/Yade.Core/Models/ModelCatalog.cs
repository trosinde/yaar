using System.Text.Json;

namespace Yade.Core.Models;

/// <summary>A model the endpoint offers. <see cref="Price"/> is null when <c>models.json</c> has none.</summary>
public sealed record ModelInfo(string Id, long? MaxInputTokens, long? MaxOutputTokens, ModelPrice? Price);

/// <summary>Models of the endpoint joined with the price list (design D2).</summary>
public sealed class ModelCatalog
{
    private readonly Dictionary<string, ModelInfo> _models;

    private ModelCatalog(IEnumerable<ModelInfo> models, string? fallbackPrefix = null)
    {
        _models = models.ToDictionary(m => m.Id, StringComparer.Ordinal);
        FallbackPrefix = fallbackPrefix;
    }

    /// <summary>Models with this id prefix (e.g. <c>copilot/</c>) are only used when no other provider offers the same
    /// model, and as the fallback when the endpoint fails (decision 38).</summary>
    public string? FallbackPrefix { get; }

    public IReadOnlyList<ModelInfo> Models => [.. _models.Values.OrderBy(m => m.Id, StringComparer.Ordinal)];

    public static async Task<ModelCatalog> LoadAsync(
        ModelSettings settings, HttpClient http, string apiKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(http);
        if (settings.BaseUrl is null)
        {
            return new ModelCatalog([]);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(settings.BaseUrl, "models"));
        request.Headers.Authorization = new("Bearer", apiKey);
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw ModelGateway.EndpointError(response, body);
        }

        return new ModelCatalog(Parse(body, settings));
    }

    /// <summary>This catalog plus <paramref name="more"/> (e.g. the models of GitHub Copilot); ids already present
    /// stay. With <paramref name="fallbackPrefix"/> the added provider is only the fallback for models both offer.</summary>
    public ModelCatalog With(IEnumerable<ModelInfo> more, string? fallbackPrefix = null)
    {
        ArgumentNullException.ThrowIfNull(more);
        return new ModelCatalog(_models.Values.Concat(more.Where(m => !_models.ContainsKey(m.Id))), fallbackPrefix ?? FallbackPrefix);
    }

    /// <summary>The same model of the fallback provider (by <see cref="Name"/>), or null: when there is no fallback
    /// provider, <paramref name="model"/> already is one of its models, or it does not offer that model.</summary>
    public ModelInfo? Fallback(ModelInfo model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (FallbackPrefix is null || IsFallback(model))
        {
            return null;
        }

        var name = Name(model.Id);
        return _models.Values
            .Where(m => IsFallback(m) && Name(m.Id) == name)
            .OrderBy(m => m.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private bool IsFallback(ModelInfo model) =>
        FallbackPrefix is not null && model.Id.StartsWith(FallbackPrefix, StringComparison.Ordinal);

    /// <summary>Provider-neutral name of a model id, so a rule measured with one provider runs with another
    /// (decision 33): the part after the last <c>/</c>, lower case, <c>.</c> and <c>_</c> as <c>-</c>.
    /// <c>azure_ai/claude-sonnet-5-5</c> and <c>copilot/claude-sonnet-5.5</c> both become <c>claude-sonnet-5-5</c>.</summary>
    public static string Name(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return id[(id.LastIndexOf('/') + 1)..].ToLowerInvariant().Replace('.', '-').Replace('_', '-');
    }

    /// <summary>The model for <paramref name="id"/>, also when it was written with another provider's id: among the
    /// models with the same <see cref="Name"/>, the endpoint before the fallback provider (decision 38), then the exact
    /// id. An unknown model is
    /// an error that lists the known ones.</summary>
    public ModelInfo Require(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var name = Name(id);
        var match = _models.Values
            .Where(m => Name(m.Id) == name)
            .OrderBy(m => IsFallback(m) ? 1 : 0)
            .ThenBy(m => m.Id == id ? 0 : 1)
            .ThenBy(m => m.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        return match ?? throw new InvalidOperationException(
            $"unknown model '{id}'; available: {string.Join(", ", Models.Select(m => m.Id))}");
    }

    private static List<ModelInfo> Parse(string body, ModelSettings settings)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var result = new List<ModelInfo>();
            foreach (var item in document.RootElement.GetProperty("data").EnumerateArray())
            {
                var id = item.GetProperty("id").GetString()!;
                result.Add(new ModelInfo(id, Limit(item, "max_input_tokens"), Limit(item, "max_output_tokens"),
                    settings.Prices.GetValueOrDefault(id)));
            }

            return result;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or NullReferenceException)
        {
            throw new InvalidOperationException("model endpoint answered an unexpected model list", ex);
        }
    }

    private static long? Limit(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var n)
            ? n
            : null;
}
