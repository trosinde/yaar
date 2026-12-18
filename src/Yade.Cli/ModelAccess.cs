using Yade.Copilot;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary>The endpoint plus, when switched on in the model settings, the user's GitHub Copilot models
/// (change add-copilot-provider). Dispose it to stop the Copilot runtime.</summary>
internal sealed class ModelAccess(ModelSettings settings, HttpClient http, string key, Func<string, string?> environment) : IDisposable
{
    private readonly CopilotBackend? _copilot = settings.Copilot ? new CopilotBackend(environment, settings.Prices) : null;

    /// <summary>Models of the endpoint, followed by <c>copilot/…</c> models when switched on.</summary>
    public ModelCatalog Catalog()
    {
        var catalog = ModelCatalog.LoadAsync(settings, http, key).GetAwaiter().GetResult();
        if (_copilot is null)
        {
            return catalog;
        }

        try
        {
            // Local runs prefer the own Copilot license when both offer the same model (decision 33).
            return catalog.With(_copilot.ListModelsAsync().GetAwaiter().GetResult(), CopilotBackend.ModelPrefix);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException or OperationCanceledException)
        {
            throw new InvalidOperationException(
                $"GitHub Copilot models not available ({ex.Message}); sign in with 'copilot login' (GitHub Copilot CLI) or set {CopilotBackend.TokenVariable}, or switch it off: yade models copilot off",
                ex);
        }
    }

    public ModelGateway Gateway() => new(settings, http, key) { Backend = _copilot };

    /// <summary>The endpoint's API key; empty when only GitHub Copilot is configured.</summary>
    public static string ReadKey(ModelSettings settings, Func<string, string?> environment, IKeyStore? store)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Endpoint ? ApiKey.Read(settings.ApiKeyEnvironmentVariable, environment, store) : "";
    }

    public void Dispose() => _copilot?.DisposeAsync().AsTask().GetAwaiter().GetResult();
}
