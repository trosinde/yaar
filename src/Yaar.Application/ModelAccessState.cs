using Yaar.Core.Models;

namespace Yaar.Application;

/// <summary>Whether YAAR can call a model (change change-model-access-optional, decision 87). Only
/// <see cref="Available"/> allows reviews, measurements and proposals.</summary>
public enum ModelAccessState
{
    /// <summary>The endpoint has a key, or GitHub Copilot is switched on and signed in.</summary>
    Available,

    /// <summary>No model settings yet.</summary>
    NotChosen,

    /// <summary>"None for now": both sources are switched off.</summary>
    SwitchedOff,

    /// <summary>The endpoint is switched on, but there is no API key.</summary>
    KeyMissing,

    /// <summary>GitHub Copilot is switched on, but nobody is signed in on this computer.</summary>
    SignInMissing,
}

/// <summary>The one rule for "is there model access?", used by every client. It looks only at what is set up; an endpoint
/// that does not answer or refuses the key is an error of the call, not missing access.</summary>
public static class ModelAccessRule
{
    /// <summary>What the pages say while nothing that needs a model is shown.</summary>
    public const string Hint = "No model access: reviews and training are off.";

    /// <summary>The state for settings, key and Copilot sign-in. One usable source is enough.</summary>
    /// <param name="settings">The model settings; null when there are none yet.</param>
    /// <param name="hasKey">An API key is stored or set in the environment.</param>
    /// <param name="copilotSignedIn">The last known GitHub Copilot sign-in on this computer.</param>
    public static ModelAccessState Of(ModelSettings? settings, bool hasKey, bool copilotSignedIn) => settings switch
    {
        null => ModelAccessState.NotChosen,
        { Endpoint: true } when hasKey => ModelAccessState.Available,
        { Copilot: true } when copilotSignedIn => ModelAccessState.Available,
        { Endpoint: false, Copilot: false } => ModelAccessState.SwitchedOff,
        { Endpoint: true } => ModelAccessState.KeyMissing,
        _ => ModelAccessState.SignInMissing,
    };

    /// <summary>The access of a project of YAAR Web: its own endpoint and its own key, never GitHub Copilot (decision 81).</summary>
    public static ModelAccessState OfEndpoint(string? endpoint, bool hasKey) =>
        !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ? ModelAccessState.NotChosen
        : hasKey ? ModelAccessState.Available
        : ModelAccessState.KeyMissing;

    /// <summary>The reason as the settings show it: "No API key yet".</summary>
    public static string Reason(ModelAccessState state) => state switch
    {
        ModelAccessState.Available => "",
        ModelAccessState.NotChosen => "No model source yet",
        ModelAccessState.SwitchedOff => "None for now",
        ModelAccessState.KeyMissing => "No API key yet",
        _ => "Not signed in to GitHub Copilot",
    };
}
