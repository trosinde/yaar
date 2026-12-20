using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Models;

namespace Yaar.Application;

/// <summary>Where the price of a model comes from.</summary>
public enum PriceSource
{
    /// <summary>No price: costs are not shown.</summary>
    None,

    /// <summary>Public list price from <see cref="ReferencePrices"/>, as an order of magnitude.</summary>
    Reference,

    /// <summary>Entered by the user (company agreement); "Update pricing" never changes it.</summary>
    Own,

    /// <summary>GitHub Copilot: billed by the Copilot plan, not per token.</summary>
    CopilotPlan,
}

/// <summary>The price of one model as the settings show it.</summary>
public sealed record ModelPriceEntry(string Model, ModelPrice? Price, PriceSource Source);

/// <summary>Result of <see cref="PriceService.Update"/>: prices set from the list, own prices kept, models without a list
/// price, Copilot models.</summary>
public sealed record PriceUpdate(int Set, int OwnKept, IReadOnlyList<string> Unknown, int Copilot);

/// <summary>Prices in <c>models.json</c> (change polish-prices, decision 61): "Update pricing" fills public list prices,
/// own prices override them and are never touched by an update. An entry carries <c>"source": "reference"</c> or
/// <c>"own"</c>; an entry without source was written by hand and counts as own.</summary>
public static class PriceService
{
    public const string ReferenceSource = "reference";

    public const string OwnSource = "own";

    private static readonly JsonDocumentOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>The price and its source for each of <paramref name="models"/>.</summary>
    public static IReadOnlyList<ModelPriceEntry> Read(string modelsFile, IEnumerable<string> models)
    {
        ArgumentNullException.ThrowIfNull(models);
        var prices = Prices(Load(modelsFile));
        return [.. models.Select(model => Entry(model, prices))];
    }

    /// <summary>Sets the list price for every model that has one and no own price; writes <c>models.json</c>.</summary>
    public static PriceUpdate Update(string modelsFile, IEnumerable<string> models)
    {
        ArgumentNullException.ThrowIfNull(models);
        var json = Load(modelsFile);
        var prices = Prices(json);
        int set = 0, own = 0, copilot = 0;
        var unknown = new List<string>();
        foreach (var model in models.Distinct(StringComparer.Ordinal))
        {
            if (ReferencePrices.IsCopilot(model))
            {
                copilot++;
                continue;
            }

            if (prices[model] is JsonObject existing && SourceOf(existing) == PriceSource.Own)
            {
                own++;
                continue;
            }

            if (ReferencePrices.Find(model) is not { } reference)
            {
                unknown.Add(model);
                continue;
            }

            prices[model] = Node(reference.InputPerMillion, reference.OutputPerMillion, ReferenceSource + " " + ReferencePrices.AsOf);
            set++;
        }

        Save(modelsFile, json);
        return new PriceUpdate(set, own, unknown, copilot);
    }

    /// <summary>Stores an own price for <paramref name="model"/> (USD per million tokens).</summary>
    public static void SetOwn(string modelsFile, string model, decimal inputPerMillion, decimal outputPerMillion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        if (inputPerMillion < 0 || outputPerMillion < 0)
        {
            throw new ArgumentException("a price is 0 or more USD per million tokens");
        }

        var json = Load(modelsFile);
        Prices(json)[model] = Node(inputPerMillion, outputPerMillion, OwnSource);
        Save(modelsFile, json);
    }

    /// <summary>Removes the price of <paramref name="model"/>; the next update sets the list price again.</summary>
    public static void Clear(string modelsFile, string model)
    {
        var json = Load(modelsFile);
        Prices(json).Remove(model);
        Save(modelsFile, json);
    }

    /// <summary>"4.00" from "4", "4.00" or "4,00"; null for empty or not a number of 0 or more.</summary>
    public static decimal? Parse(string? text)
    {
        var value = (text ?? "").Trim().Replace(',', '.').TrimStart('$').Trim();
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) && price >= 0 ? price : null;
    }

    private static ModelPriceEntry Entry(string model, JsonObject prices)
    {
        if (ReferencePrices.IsCopilot(model) && prices[model] is null)
        {
            return new ModelPriceEntry(model, null, PriceSource.CopilotPlan);
        }

        return prices[model] is JsonObject entry
            && entry["inputPerMillion"]?.GetValue<decimal>() is { } input
            && entry["outputPerMillion"]?.GetValue<decimal>() is { } output
            ? new ModelPriceEntry(model, new ModelPrice(input, output), SourceOf(entry))
            : new ModelPriceEntry(model, null, PriceSource.None);
    }

    private static PriceSource SourceOf(JsonObject entry) =>
        entry["source"]?.GetValue<string>() is { } source && source.StartsWith(ReferenceSource, StringComparison.Ordinal)
            ? PriceSource.Reference
            : PriceSource.Own;

    private static JsonObject Node(decimal input, decimal output, string source) => new()
    {
        ["inputPerMillion"] = input,
        ["outputPerMillion"] = output,
        ["source"] = source,
    };

    private static JsonObject Load(string modelsFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelsFile);
        if (!File.Exists(modelsFile))
        {
            throw new InvalidOperationException("No model source set up yet (models.json missing); run the setup first.");
        }

        return JsonNode.Parse(File.ReadAllText(modelsFile), documentOptions: Lenient)?.AsObject()
            ?? throw new InvalidOperationException(modelsFile + ": expected a JSON object");
    }

    private static JsonObject Prices(JsonObject json)
    {
        if (json["prices"] is JsonObject prices)
        {
            return prices;
        }

        var created = new JsonObject();
        json["prices"] = created;
        return created;
    }

    private static void Save(string modelsFile, JsonObject json)
    {
        SharedFile.WriteText(modelsFile, json.ToJsonString(Indented));
        _ = ModelSettings.Load(modelsFile); // the reader of every command must still accept the file
    }
}
