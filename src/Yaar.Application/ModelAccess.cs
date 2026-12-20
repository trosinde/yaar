using Yaar.Copilot;
using Yaar.Core.Models;

namespace Yaar.Application;

/// <summary>The endpoint plus, when switched on in the model settings, the user's GitHub Copilot models
/// (change add-copilot-provider). Dispose it to stop the Copilot runtime. Moved from the command line into the
/// application layer (decision 43).</summary>
public sealed class ModelAccess : IDisposable
{
    private readonly ModelSettings _settings;
    private readonly HttpClient _http;
    private readonly string _key;
    private readonly bool _ownsHttp;
    private readonly CopilotBackend? _copilot;
    private ModelCatalog? _catalog;

    /// <summary>Opens the sources of <paramref name="settings"/>; GitHub Copilot starts only when switched on.</summary>
    /// <param name="ownsHttp">True when the access disposes <paramref name="http"/> with itself.</param>
    public ModelAccess(ModelSettings settings, HttpClient http, string key, Func<string, string?> environment, bool ownsHttp = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(environment);
        _settings = settings;
        _http = http;
        _key = key;
        _ownsHttp = ownsHttp;
        _copilot = settings.Copilot ? new CopilotBackend(environment, settings.Prices) : null;
    }

    /// <summary>The model settings the access was opened with.</summary>
    public ModelSettings Settings => _settings;

    /// <summary>Models of the endpoint, followed by <c>copilot/…</c> models when switched on.</summary>
    public ModelCatalog Catalog()
    {
        var catalog = ModelCatalog.LoadAsync(_settings, _http, _key).GetAwaiter().GetResult();
        if (_copilot is null)
        {
            return _catalog = catalog;
        }

        try
        {
            // The endpoint first; the own Copilot license only for models the endpoint lacks and as the fallback when
            // an endpoint call fails (decision 38, replaces the Copilot preference of decision 33).
            return _catalog = catalog.With(_copilot.ListModelsAsync().GetAwaiter().GetResult(), CopilotBackend.ModelPrefix);
        }
        catch (InvalidOperationException ex) when (_settings.Endpoint && ex.Message == CopilotBackend.NotSignedIn)
        {
            // One usable source is enough: the endpoint works without the sign-in (decision 87).
            return _catalog = catalog;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException or OperationCanceledException)
        {
            throw new InvalidOperationException(
                $"GitHub Copilot models not available ({ex.Message}); sign in with 'yaar models copilot login' or set {CopilotBackend.TokenVariable}, or switch it off: yaar models copilot off",
                ex);
        }
    }

    /// <summary>The gateway; after <see cref="Catalog"/> it falls back to the same Copilot model when an endpoint call
    /// fails (decision 38).</summary>
    public ModelGateway Gateway() => new(_settings, _http, _key) { Backend = _copilot, FallbackFor = m => _catalog?.Fallback(m) };

    /// <summary>True when GitHub Copilot is switched on and nobody is signed in for it on this computer.</summary>
    public bool CopilotNeedsSignIn() => _copilot is not null && !_copilot.IsSignedInAsync().GetAwaiter().GetResult();

    /// <summary>Signs in to GitHub Copilot with a one-time code in the browser (change add-copilot-sign-in).
    /// <paramref name="showCode"/> gets the page and the code (empty when the page needs none) and shows them to the
    /// user. Returns the account's name. Open a new access afterwards.</summary>
    public string SignInCopilot(Action<string, string> showCode)
    {
        ArgumentNullException.ThrowIfNull(showCode);
        var copilot = _copilot ?? throw new InvalidOperationException("GitHub Copilot is off; switch it on: yaar models copilot on");
        return copilot.SignInAsync(showCode).GetAwaiter().GetResult();
    }

    /// <summary>Opens an https page in the default browser on Windows; elsewhere, or when that fails, the client shows
    /// the page and the user opens it.</summary>
    public static void OpenBrowser(string page)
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
            // The client shows the page; the user opens it.
        }
    }

    /// <summary>The endpoint's API key; empty when only GitHub Copilot is configured.</summary>
    public static string ReadKey(ModelSettings settings, Func<string, string?> environment, IKeyStore? store)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Endpoint ? ApiKey.Read(settings.ApiKeyEnvironmentVariable, environment, store) : "";
    }

    public void Dispose()
    {
        _copilot?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        if (_ownsHttp)
        {
            _http.Dispose();
        }
    }
}
