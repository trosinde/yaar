using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Yaar.Application;
using Yaar.Core.Models;

namespace Yaar.Spike.Knowledge;

/// <summary>A model that answers with one JSON object. Every call is written down (design D8).</summary>
internal interface IAsk
{
    Answer Ask(string step, int pullRequest, string system, string user, IReadOnlyList<IReadTool>? tools = null);
}

internal sealed record Answer(JsonElement Json, long InputTokens, long OutputTokens, decimal? Usd, double Seconds);

/// <summary>Writes tokens and cost of every call to <c>calls.jsonl</c>, also of a failed one.</summary>
internal sealed class CountedModel(string model, Func<string, string, IReadOnlyList<IReadTool>, GatewayResult> call, DataFolder folder) : IAsk
{
    public string Model => model;

    public Answer Ask(string step, int pullRequest, string system, string user, IReadOnlyList<IReadTool>? tools = null)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var result = call(system, user, tools ?? []);
            var seconds = watch.Elapsed.TotalSeconds;
            folder.AddCall(new ModelCall(step, pullRequest, result.FallbackModel ?? model, result.InputTokens, result.OutputTokens, result.CostUsd, seconds, UsageMissing: result.UsageMissing));
            return new Answer(result.Json, result.InputTokens, result.OutputTokens, result.CostUsd, seconds);
        }
        catch (Exception ex) when (Failed(ex, step, pullRequest, watch))
        {
            throw;
        }
    }

    /// <summary>Always false, so it can stand in an exception filter.</summary>
    private bool Failed(Exception error, string step, int pullRequest, Stopwatch watch)
    {
        var spent = ModelSpend.Of(error);
        folder.AddCall(new ModelCall(step, pullRequest, model, spent?.InputTokens ?? 0, spent?.OutputTokens ?? 0, spent is null ? 0m : spent.CostUsd,
            watch.Elapsed.TotalSeconds, Failed: true));
        return false;
    }
}

/// <summary>The models of YAAR: endpoint and GitHub Copilot, as set up in YAAR.</summary>
internal sealed class YaarModels : IDisposable
{
    private readonly ModelAccess _access;
    private readonly ModelCatalog _catalog;
    private readonly ModelGateway _gateway;

    public YaarModels(YaarEnvironment environment)
    {
        _access = environment.OpenModels(null, TimeSpan.FromMinutes(5));
        try
        {
            _catalog = _access.Catalog();
            _gateway = _access.Gateway();
        }
        catch
        {
            _access.Dispose();
            throw;
        }
    }

    public IReadOnlyList<ModelInfo> All => _catalog.Models;

    /// <summary>The model with exactly this id. YAAR itself would take the same model from the endpoint first; here the owner decides who
    /// pays, so <c>copilot/…</c> stays with GitHub Copilot.</summary>
    public ModelInfo Find(string id) => _catalog.Models.FirstOrDefault(m => m.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? _catalog.Require(id);

    public CountedModel Open(string id, DataFolder folder)
    {
        var model = Find(id);
        return new CountedModel(model.Id, (system, user, tools) => _gateway.RunAsync(model, system, user, tools).GetAwaiter().GetResult(), folder);
    }

    public string? Probe(string id) => _gateway.ProbeAsync(Find(id)).GetAwaiter().GetResult();

    public void Dispose() => _access.Dispose();
}

/// <summary>Stops a model that reads without end: every read costs input tokens again.</summary>
internal sealed class LimitedReads(int max)
{
    private int _used;

    public IReadTool Wrap(IReadTool tool) => new Limited(tool, this, max);

    private sealed class Limited(IReadTool tool, LimitedReads reads, int max) : IReadTool
    {
        public string Name => tool.Name;

        public string Description => tool.Description;

        public string ParametersSchema => tool.ParametersSchema;

        public string Execute(JsonElement arguments) => Interlocked.Increment(ref reads._used) > max
            ? string.Create(CultureInfo.InvariantCulture, $"Nothing more can be read (limit of {max}). Answer now with the JSON object.")
            : tool.Execute(arguments);
    }
}

/// <summary>Reads the answers of a model without trusting their shape.</summary>
internal static class JsonAnswers
{
    public static IEnumerable<JsonElement> List(this JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];

    public static string? Text(this JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString()?.Trim() is { Length: > 0 } text ? text : null;

    public static int? Number(this JsonElement json, string name)
    {
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number
            : value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number) ? number
            : null;
    }

    public static bool Yes(this JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    public static IReadOnlyList<string> Texts(this JsonElement json, string name) =>
        [.. json.List(name).Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!.Trim()).Where(v => v.Length > 0)];
}
