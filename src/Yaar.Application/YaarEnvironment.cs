using Yaar.Core.Cache;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>What every workflow needs from its client: environment variables, the credential store and, for tests, an
/// HTTP handler. It builds the infrastructure (HTTP, git, repository cache, model access, Azure DevOps), so a client
/// never does (decision 43).</summary>
public sealed class YaarEnvironment
{
    private readonly HttpMessageHandler? _handler;

    /// <summary>An environment from its variables, credential store and HTTP handler.</summary>
    /// <param name="variables">Reads an environment variable; null when it is not set.</param>
    /// <param name="keyStore">The credential store, or null where there is none (not Windows).</param>
    /// <param name="handler">HTTP handler for tests; null uses the network.</param>
    /// <param name="gitEnvironment">Extra environment for git, e.g. the access header of one project (YAAR Web).</param>
    /// <param name="cancel">Stops git, e.g. when a job of YAAR Web is stopped.</param>
    public YaarEnvironment(Func<string, string?> variables, IKeyStore? keyStore = null, HttpMessageHandler? handler = null,
        IReadOnlyDictionary<string, string>? gitEnvironment = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(variables);
        Variables = variables;
        KeyStore = keyStore;
        _handler = handler;
        Git = new GitRunner
        {
            Environment = gitEnvironment ?? new Dictionary<string, string>(),
            Timeout = GitRunner.ReadTimeout(variables(GitRunner.TimeoutVariable)),
            Cancel = cancel,
        };
    }

    /// <summary>The environment of the current process and user, with the Windows credential store where available.</summary>
    public static YaarEnvironment ForCurrentUser() =>
        new(Environment.GetEnvironmentVariable, ProtectedKeyStore.IsSupported ? new ProtectedKeyStore() : null);

    public Func<string, string?> Variables { get; }

    public IKeyStore? KeyStore { get; }

    /// <summary>The git command line.</summary>
    public GitRunner Git { get; }

    /// <summary>A new HTTP client; <paramref name="timeout"/> applies to the network only (tests keep their handler).</summary>
    public HttpClient CreateHttp(TimeSpan? timeout = null)
    {
        if (_handler is not null)
        {
            return new HttpClient(_handler, disposeHandler: false);
        }

        var http = new HttpClient();
        if (timeout is { } limit)
        {
            http.Timeout = limit;
        }

        return http;
    }

    /// <summary>Path of the model settings: the option, else <c>YAAR_MODELS</c>, else the default file.</summary>
    /// <summary>An HTTP client whose server certificate is checked by <paramref name="accept"/> (change add-review-results-sync: a
    /// self-signed certificate of YAAR Web is accepted only when its fingerprint was confirmed). Tests with their own handler get
    /// that handler; there is no certificate then.</summary>
    public HttpClient CreateHttp(Func<System.Security.Cryptography.X509Certificates.X509Certificate2?, System.Net.Security.SslPolicyErrors, bool> accept, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(accept);
        if (_handler is not null)
        {
            return new HttpClient(_handler, disposeHandler: false) { Timeout = timeout };
        }

        var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, certificate, _, errors) => accept(certificate, errors) };
        return new HttpClient(handler, disposeHandler: true) { Timeout = timeout };
    }

    public string ModelSettingsPath(string? option) => ModelSettings.ResolvePath(option, Variables);

    public ModelSettings LoadModelSettings(string? option) => ModelSettings.Load(ModelSettingsPath(option));

    /// <summary>The API key of the settings from the environment or the credential store; empty without endpoint.</summary>
    public string ReadKey(ModelSettings settings) => ModelAccess.ReadKey(settings, Variables, KeyStore);

    /// <summary>Opens the model sources of the settings file: reads the settings and the key, then the access owns its
    /// HTTP client.</summary>
    public ModelAccess OpenModels(string? modelsFile, TimeSpan? timeout = null)
    {
        var settings = LoadModelSettings(modelsFile);
        if (settings is { Endpoint: true, Copilot: true } && !HasKey(settings))
        {
            // One usable source is enough: without a key only GitHub Copilot is used (decision 87).
            settings = settings with { BaseUrl = null };
        }

        return OpenModels(settings, ReadKey(settings), timeout);
    }

    /// <summary>An API key for the endpoint of the settings is stored or set in the environment.</summary>
    public bool HasKey(ModelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var variable = settings.ApiKeyEnvironmentVariable;
        return !string.IsNullOrWhiteSpace(Variables(variable)) || !string.IsNullOrWhiteSpace(KeyStore?.Read(ProtectedKeyStore.Target(variable)));
    }

    /// <summary>Opens the model sources with settings and key already read. Without a source it stops here, before any
    /// request (change change-model-access-optional).</summary>
    public ModelAccess OpenModels(ModelSettings settings, string key, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings is { Endpoint: false, Copilot: false })
        {
            throw new InvalidOperationException(
                "no model access: neither an API key with an endpoint nor GitHub Copilot is set up; run yaar setup, or open Settings › Model source in the YAAR Manager");
        }

        var http = CreateHttp(timeout);
        try
        {
            return new ModelAccess(settings, http, key, Variables, ownsHttp: true);
        }
        catch
        {
            http.Dispose();
            throw;
        }
    }

    /// <summary>The cache layout: the option, else <c>YAAR_CACHE</c>, else the local application data folder.</summary>
    public CacheLayout CacheAt(string? option) => new(CacheLayout.ResolveRoot(option, Variables));

    /// <summary>The repository cache; <paramref name="log"/> gets its progress messages.</summary>
    public RepoCache OpenCache(string? option, Action<string>? log = null) => new(CacheAt(option), Git) { Log = log };

    /// <summary>Azure DevOps with <c>YAAR_AZDO_TOKEN</c>, else the pipeline's <c>SYSTEM_ACCESSTOKEN</c> (bearer, change
    /// add-pipeline), else the Windows sign-in.</summary>
    public AzureConnection ConnectAzure(string? apiVersion = null)
    {
        var token = Variables(AzureDevOpsHost.TokenVariable);
        var pipeline = string.IsNullOrEmpty(token) ? Variables(AzureDevOpsHost.PipelineTokenVariable) : null;
        return string.IsNullOrEmpty(pipeline)
            ? new(_handler, string.IsNullOrEmpty(token) ? null : token, apiVersion ?? AzureDevOpsHost.DefaultApiVersion)
            : new(_handler, pipeline, apiVersion ?? AzureDevOpsHost.DefaultApiVersion, bearer: true);
    }
}

/// <summary>An HTTP connection to Azure DevOps Server; one <see cref="AzureDevOpsHost"/> per repository.</summary>
public sealed class AzureConnection : IDisposable
{
    private readonly HttpClient _http;
    private readonly string? _token;
    private readonly string _apiVersion;
    private readonly bool _bearer;

    internal AzureConnection(HttpMessageHandler? handler, string? token, string apiVersion, bool bearer = false)
    {
        _token = token;
        _apiVersion = apiVersion;
        _bearer = bearer;
        _http = handler is null
            ? new HttpClient(new HttpClientHandler { UseDefaultCredentials = token is null })
            : new HttpClient(handler, disposeHandler: false);
    }

    /// <summary>How YAAR signs in: the token's variable or the Windows sign-in.</summary>
    public string SignIn => _token is null ? "Windows sign-in" : _bearer ? AzureDevOpsHost.PipelineTokenVariable : AzureDevOpsHost.TokenVariable;

    /// <summary>The host of a repository URL; throws <see cref="ArgumentException"/> for a URL that is no Azure DevOps
    /// repository.</summary>
    public AzureDevOpsHost Host(string repositoryUrl) =>
        new(_http, AzureDevOpsRepo.Parse(repositoryUrl), _token, _apiVersion, _bearer);

    public void Dispose() => _http.Dispose();
}
