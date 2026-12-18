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
                $"GitHub Copilot models not available ({ex.Message}); sign in with 'yade models copilot login' or set {CopilotBackend.TokenVariable}, or switch it off: yade models copilot off",
                ex);
        }
    }

    public ModelGateway Gateway() => new(settings, http, key) { Backend = _copilot };

    /// <summary>True when GitHub Copilot is switched on and nobody is signed in for it on this computer.</summary>
    public bool CopilotNeedsSignIn() => _copilot is not null && !_copilot.IsSignedInAsync().GetAwaiter().GetResult();

    /// <summary>Signs in to GitHub Copilot with a one-time code in the browser (change add-copilot-sign-in); the page is
    /// opened when possible. Returns the account's name. Create a new <see cref="ModelAccess"/> afterwards.</summary>
    public string SignInCopilot(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var copilot = _copilot ?? throw new InvalidOperationException("GitHub Copilot is off; switch it on: yade models copilot on");
        return copilot.SignInAsync((page, code) =>
        {
            output.WriteLine(code.Length == 0
                ? $"  Open {page} and sign in to GitHub."
                : $"  Open {page} and enter the code {code}");
            output.WriteLine("  Waiting until you confirmed it in the browser ...");
            OpenBrowser(page);
        }).GetAwaiter().GetResult();
    }

    private static void OpenBrowser(string page)
    {
        if (!OperatingSystem.IsWindows() || !Uri.TryCreate(page, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        try
        {
            using var browser = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // The page is printed above; the user opens it.
        }
    }

    /// <summary>The endpoint's API key; empty when only GitHub Copilot is configured.</summary>
    public static string ReadKey(ModelSettings settings, Func<string, string?> environment, IKeyStore? store)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Endpoint ? ApiKey.Read(settings.ApiKeyEnvironmentVariable, environment, store) : "";
    }

    public void Dispose() => _copilot?.DisposeAsync().AsTask().GetAwaiter().GetResult();
}
