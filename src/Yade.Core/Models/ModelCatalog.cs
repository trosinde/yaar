using System.Text.Json;

namespace Yade.Core.Models;

/// <summary>A model the endpoint offers. <see cref="Price"/> is null when <c>models.json</c> has none.</summary>
public sealed record ModelInfo(string Id, long? MaxInputTokens, long? MaxOutputTokens, ModelPrice? Price);

/// <summary>Models of the endpoint joined with the price list (design D2).</summary>
public sealed class ModelCatalog
{
    private readonly Dictionary<string, ModelInfo> _models;

    private ModelCatalog(IEnumerable<ModelInfo> models) =>
        _models = models.ToDictionary(m => m.Id, StringComparer.Ordinal);

    public IReadOnlyList<ModelInfo> Models => [.. _models.Values.OrderBy(m => m.Id, StringComparer.Ordinal)];

    public static async Task<ModelCatalog> LoadAsync(
        ModelSettings settings, HttpClient http, string apiKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(http);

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

    /// <summary>This catalog plus <paramref name="more"/> (e.g. the models of GitHub Copilot); ids already present win.</summary>
    public ModelCatalog With(IEnumerable<ModelInfo> more)
    {
        ArgumentNullException.ThrowIfNull(more);
        return new ModelCatalog(_models.Values.Concat(more.Where(m => !_models.ContainsKey(m.Id))));
    }

    /// <summary>Returns the model; an unknown id is an error that lists the known ones.</summary>
    public ModelInfo Require(string id)
    {
        if (_models.TryGetValue(id, out var model))
        {
            return model;
        }

        throw new InvalidOperationException(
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
