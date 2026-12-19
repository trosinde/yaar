using System.Globalization;
using Yade.Core.Models;

namespace Yade.Application.Tests;

/// <summary>"Update pricing" and own prices in <c>models.json</c> (change polish-prices).</summary>
public sealed class PriceServiceTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _file;

    public PriceServiceTests()
    {
        Directory.CreateDirectory(_temp);
        _file = Path.Join(_temp, "models.json");
        File.WriteAllText(_file, """
            {
              // comments stay readable
              "baseUrl": "https://llm.example.local",
              "apiKeyEnv": "YADE_API_KEY",
              "prices": { "model-own": { "inputPerMillion": 0.15, "outputPerMillion": 0.60 } },
            }
            """);
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private static readonly string[] Models = ["azure_ai/claude-opus-5-5", "azure_ai/gpt-6.1-sol", "copilot/claude-opus-5.5", "model-own", "model-unknown"];

    [Fact]
    public void Update_sets_list_prices_keeps_own_ones_and_skips_copilot()
    {
        var update = PriceService.Update(_file, Models);

        Assert.Equal((2, 1, 1), (update.Set, update.OwnKept, update.Copilot));
        Assert.Equal(new[] { "model-unknown" }, update.Unknown);
        var prices = ModelSettings.Load(_file).Prices;
        Assert.Equal(new ModelPrice(4m, 20m), prices["azure_ai/claude-opus-5-5"]);
        Assert.Equal(new ModelPrice(2m, 10m), prices["azure_ai/gpt-6.1-sol"]);
        Assert.Equal(new ModelPrice(0.15m, 0.60m), prices["model-own"]);
        Assert.False(prices.ContainsKey("copilot/claude-opus-5.5"));

        var entries = PriceService.Read(_file, Models).ToDictionary(e => e.Model);
        Assert.Equal(PriceSource.Reference, entries["azure_ai/claude-opus-5-5"].Source);
        Assert.Equal(PriceSource.Own, entries["model-own"].Source);
        Assert.Equal(PriceSource.CopilotPlan, entries["copilot/claude-opus-5.5"].Source);
        Assert.Equal(PriceSource.None, entries["model-unknown"].Source);
    }

    [Fact]
    public void An_own_price_wins_over_the_list_price_until_it_is_removed()
    {
        PriceService.SetOwn(_file, "azure_ai/claude-opus-5-5", 3.2m, 16m);
        PriceService.Update(_file, Models);
        Assert.Equal(new ModelPrice(3.2m, 16m), ModelSettings.Load(_file).Prices["azure_ai/claude-opus-5-5"]);

        PriceService.Clear(_file, "azure_ai/claude-opus-5-5");
        PriceService.Update(_file, Models);
        Assert.Equal(new ModelPrice(4m, 20m), ModelSettings.Load(_file).Prices["azure_ai/claude-opus-5-5"]);
        Assert.NotNull(ModelSettings.Load(_file).BaseUrl);
    }

    [Theory]
    [InlineData("azure_ai/GPT-6.2-Sol", "gpt-6-2-sol")]
    [InlineData("gpt-6.1-sol-2026-11", "gpt-6-1-sol")]
    [InlineData("claude-haiku-5-5", "claude-haiku-5-5")]
    [InlineData("claude-fable-5-2", "claude-fable-5-2")]
    [InlineData("gpt-6.3-astra", "gpt-6-3-astra")]
    public void List_prices_match_provider_prefixes_and_dated_deployments(string model, string key) =>
        Assert.Equal(key, ReferencePrices.Find(model)?.Key);

    [Theory]
    [InlineData("4", "4")]
    [InlineData(" 4,50 ", "4.50")]
    [InlineData("$0.1", "0.1")]
    public void Prices_are_read_with_dot_or_comma(string text, string expected) =>
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), PriceService.Parse(text));

    [Fact]
    public void Wrong_prices_are_refused() => Assert.Null(PriceService.Parse("-1") ?? PriceService.Parse("abc"));
}
