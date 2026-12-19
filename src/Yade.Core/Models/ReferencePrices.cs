namespace Yade.Core.Models;

/// <summary>A public list price of a model family: USD per million tokens, standard tier, short context.</summary>
/// <param name="Key">Normalised model name: lower case, dots as dashes, without the provider prefix
/// (<c>gpt-6-1-sol</c> for <c>azure_ai/gpt-6.1-sol</c>).</param>
public sealed record ReferencePrice(string Key, decimal InputPerMillion, decimal OutputPerMillion, string Vendor);

/// <summary>Public list prices of common models (change polish-prices, decision 61), as a guide to the order of
/// magnitude: company agreements, Azure regions and long-context or cached tokens differ. Researched from the vendors'
/// price pages; updated with each YADE release. Models of GitHub Copilot are billed by the Copilot plan (premium
/// requests), not per token, and get no price here.</summary>
public static class ReferencePrices
{
    /// <summary>When the list was checked.</summary>
    public const string AsOf = "2026-12-19";

    /// <summary>Where the prices come from.</summary>
    public static readonly IReadOnlyList<string> Sources =
    [
        "https://platform.claude.com/docs/en/about-claude/pricing",
        "https://developers.openai.com/api/docs/pricing",
    ];

    public static readonly IReadOnlyList<ReferencePrice> All =
    [
        new("claude-fable-5-2", 8m, 40m, "Anthropic"),
        new("claude-fable-5-1", 10m, 50m, "Anthropic"),
        new("claude-opus-5-5", 4m, 20m, "Anthropic"),
        new("claude-sonnet-5-5", 2m, 10m, "Anthropic"),
        new("claude-haiku-5-5", 0.10m, 0.50m, "Anthropic"),
        new("gpt-6-3-astra", 8m, 40m, "OpenAI"),
        new("gpt-6-2-astra", 8m, 40m, "OpenAI"),
        new("gpt-6-astra", 10m, 50m, "OpenAI"),
        new("gpt-6-2-sol", 2m, 10m, "OpenAI"),
        new("gpt-6-1-sol", 2m, 10m, "OpenAI"),
        new("gpt-6-sol", 2m, 10m, "OpenAI"),
        new("gpt-6-1-terra", 1m, 5m, "OpenAI"),
        new("gpt-6-luna", 0.10m, 0.50m, "OpenAI"),
    ];

    /// <summary>"gpt-6-1-sol" for "azure_ai/GPT-6.1-Sol".</summary>
    public static string Normalize(string modelId)
    {
        ArgumentNullException.ThrowIfNull(modelId);
        var name = modelId[(modelId.LastIndexOf('/') + 1)..];
        return name.ToLowerInvariant().Replace('.', '-').Replace('_', '-');
    }

    /// <summary>True for models of the user's GitHub Copilot license (<c>copilot/&lt;id&gt;</c>).</summary>
    public static bool IsCopilot(string modelId) =>
        modelId is not null && modelId.StartsWith("copilot/", StringComparison.OrdinalIgnoreCase);

    /// <summary>The list price of a model: exact name, else the longest key the name starts with (a dated or suffixed
    /// deployment such as <c>gpt-6-1-sol-2026-11</c>); null for Copilot models and unknown ones.</summary>
    public static ReferencePrice? Find(string modelId)
    {
        ArgumentNullException.ThrowIfNull(modelId);
        if (IsCopilot(modelId))
        {
            return null;
        }

        var key = Normalize(modelId);
        return All.FirstOrDefault(p => p.Key == key)
            ?? All.Where(p => key.StartsWith(p.Key + "-", StringComparison.Ordinal)).OrderByDescending(p => p.Key.Length).FirstOrDefault();
    }
}
