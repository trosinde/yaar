using System.Globalization;
using Yaar.Core.Models;

namespace Yaar.Cli.Tests;

/// <summary>Saved gym and default models stay marked when the model source names them differently
/// (change fix-gym-models-preselect).</summary>
public sealed class ModelSelectionTests
{
    private static async Task<ModelCatalog> EndpointCatalog(params string[] models)
    {
        using var endpoint = new GymFakeEndpoint(models, (_, _, _) => (200, GymFakeEndpoint.NoFindings));
        using var http = new HttpClient(endpoint, disposeHandler: false);
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY", new Dictionary<string, ModelPrice>());
        return await ModelCatalog.LoadAsync(settings, http, "test-key", TestContext.Current.CancellationToken);
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    [Fact]
    public async Task Saved_models_of_another_source_are_marked_and_enter_keeps_them()
    {
        var catalog = await EndpointCatalog("azure_ai/gpt-6.2-luna", "azure_ai/gpt-6.2-sol", "azure_ai/claude-sonnet-5-5");
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader("\n");

        var chosen = ModelSelection.Choose(["copilot/gpt-6.2-sol", "azure_ai/claude-sonnet-5-5", "gone-model"], catalog, output, input);

        Assert.Null(chosen);
        var lines = Lines(output.ToString());
        Assert.Contains(lines, l => l.StartsWith("* ", StringComparison.Ordinal) && l.Contains("azure_ai/gpt-6.2-sol", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("* ", StringComparison.Ordinal) && l.Contains("azure_ai/claude-sonnet-5-5", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.StartsWith("* ", StringComparison.Ordinal) && l.Contains("luna", StringComparison.Ordinal));
        Assert.Contains("Selected now, but not offered by the model source: gone-model (Enter keeps them)", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Saved_default_model_of_another_source_is_marked()
    {
        var catalog = await EndpointCatalog("azure_ai/gpt-6.2-luna", "azure_ai/gpt-6.2-sol");
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader("\n");

        Assert.Null(ModelSelection.ChooseDefault("copilot/gpt-6.2-sol", catalog, output, input));

        Assert.Contains(Lines(output.ToString()), l => l.StartsWith("* 2", StringComparison.Ordinal) && l.Contains("azure_ai/gpt-6.2-sol", StringComparison.Ordinal));
    }
}
