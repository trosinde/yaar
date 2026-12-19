using System.Globalization;
using Yade.Core;
using Yade.Core.Models;

namespace Yade.Application;

/// <summary>A model offered for the gym: its id, the price per million tokens as text, and whether <c>yade.json</c>
/// already lists it.</summary>
public sealed record GymModelOption(string Model, string Price, bool Chosen);

/// <summary>The models the setup assistant offers for <c>gym.models</c>, cheapest first (gym strategy: measure with the
/// cheapest model first, a dearer one only when it fails). Models without a token price come last: GitHub Copilot models
/// are billed by the plan, others have no price yet (change polish-manager-first-use, task 3.5).</summary>
public static class GymModelChoice
{
    public static IReadOnlyList<GymModelOption> Options(
        IReadOnlyList<string> models, IReadOnlyDictionary<string, ModelPrice> prices, IReadOnlyList<string> configured)
    {
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(configured);
        var chosen = configured.ToHashSet(StringComparer.Ordinal);
        return
        [
            .. models.Distinct(StringComparer.Ordinal)
                .Select(id => (id, price: prices.TryGetValue(id, out var p) ? p : null))
                .OrderBy(m => m.price is null)
                .ThenBy(m => m.price is { } p ? p.InputPerMillion + p.OutputPerMillion : 0m)
                .ThenBy(m => m.id, StringComparer.Ordinal)
                .Select(m => new GymModelOption(m.id, Text(m.id, m.price), chosen.Contains(m.id))),
        ];
    }

    /// <summary>The models listed in <c>yade.json</c> of the rule folder (<c>gym.models</c>); none when it cannot be read.</summary>
    public static IReadOnlyList<string> Configured(string rulesFolder) =>
        Directory.Exists(rulesFolder) ? YadeConfig.Load(rulesFolder, new List<RuleError>()).Gym.Models : [];

    /// <summary>Writes the chosen models to <c>gym.models</c> like <c>yade projects add</c>; not committed.</summary>
    public static void Save(string rulesFolder, IReadOnlyList<string> models) => RuleConfigFile.WriteGymModels(rulesFolder, models);

    private static string Text(string id, ModelPrice? price) => price is { } p
        ? string.Create(CultureInfo.InvariantCulture, $"{p.InputPerMillion:0.##} / {p.OutputPerMillion:0.##} USD")
        : id.StartsWith("copilot/", StringComparison.Ordinal) ? "Copilot plan" : "no price";
}
