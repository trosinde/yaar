namespace Yaar.Core.Models;

/// <summary>What a model call used until it failed (change fix-lost-rule-answers, design D5): a call that ends with an error
/// has cost money too. It travels with the exception, whatever its type.</summary>
/// <param name="CostUsd">Estimated cost in USD; null when the model has no price.</param>
public sealed record ModelSpend(long InputTokens, long OutputTokens, decimal? CostUsd)
{
    private const string Key = "yaar.model-spend";

    /// <summary>Notes the spend on <paramref name="error"/>. Always false, so it can stand in an exception filter and the
    /// exception goes on unchanged. Nothing used is nothing noted.</summary>
    public static bool Note(Exception error, long inputTokens, long outputTokens, decimal? costUsd)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (inputTokens + outputTokens > 0)
        {
            error.Data[Key] = new ModelSpend(inputTokens, outputTokens, costUsd);
        }

        return false;
    }

    /// <summary>The spend noted on <paramref name="error"/>, or null when the model was not reached.</summary>
    public static ModelSpend? Of(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Data[Key] as ModelSpend;
    }
}
