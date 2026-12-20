namespace Yaar.Core.Models;

/// <summary>A second way to reach models besides the OpenAI-format endpoint, e.g. the user's GitHub Copilot license
/// (change add-copilot-provider). Its model ids start with <see cref="Prefix"/>.</summary>
public interface IModelBackend
{
    /// <summary>Prefix of the model ids this backend serves, e.g. <c>copilot/</c>.</summary>
    string Prefix { get; }

    /// <summary>The models of the backend, ids with <see cref="Prefix"/>.</summary>
    Task<IReadOnlyList<ModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default);

    /// <summary>One call with system prompt, user prompt and read tools; the answer must be one JSON object.</summary>
    Task<GatewayResult> RunAsync(ModelInfo model, string system, string user, IReadOnlyList<IReadTool> tools, CancellationToken cancellationToken = default);

    /// <summary>A tiny call; null when the model answers, else a short reason.</summary>
    Task<string?> ProbeAsync(ModelInfo model, CancellationToken cancellationToken = default);
}
