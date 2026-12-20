using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Copilot;
using Yaar.Core;
using Yaar.Core.Models;

namespace Yaar.Application;

/// <summary>A skill copied into the skills folder, or a retired one removed.</summary>
public sealed record SkillInstalled(string Name, string Folder, bool Removed);

/// <summary>Where the models come from: 1 the endpoint (API key), 2 GitHub Copilot, 3 both, 4 none for now.
/// <paramref name="Endpoint"/> is the endpoint URL in use; null when it is switched off or missing.</summary>
public sealed record ModelSource(int Choice, bool SettingsExist, Uri? Endpoint);

/// <summary>Whether an API key is there: from the environment, stored, and whether a store exists at all.</summary>
public sealed record ApiKeyState(bool FromEnvironment, bool Stored, bool StoreAvailable);

/// <summary>One endpoint model probed with a tiny request; <paramref name="Problem"/> is null when it answered.</summary>
public sealed record ModelProbe(ModelInfo Model, string? Problem, double Seconds);

/// <summary>Result of the model check of <c>setup</c>.</summary>
/// <param name="EndpointModels">Models the endpoint lists (Copilot models are not probed: each call counts).</param>
public sealed record ModelCheck(ModelSettings Settings, int EndpointModels, int CopilotModels, IReadOnlyList<ModelProbe> Probes);

/// <summary>Result of the model check of the manager: the check, or what went wrong and what to do. NeedsCopilotSignIn:
/// Copilot is on and nobody is signed in on this computer.</summary>
public sealed record ModelCheckOutcome(ModelCheck? Check, bool NeedsCopilotSignIn, string? Problem, string? Hint);

/// <summary>Setup of YAAR for a user: skills for OpenCode and Copilot CLI, model source, endpoint, key, model check, PATH
/// (change add-release, decision 26). The command line asks the questions; a later tray uses the same steps.</summary>
public sealed class SetupService(YaarEnvironment environment)
{
    private static readonly JsonDocumentOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>Skills of earlier versions that were renamed, all with the former product name (decision 94); setup removes
    /// them so agents do not see both.</summary>
    private static IEnumerable<string> RetiredSkills(string target) =>
        Directory.Exists(target)
            ? Directory.GetDirectories(target, FormerName.SkillPattern).Where(d => File.Exists(Path.Join(d, "SKILL.md"))).Order(StringComparer.Ordinal)
            : [];

    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>Folder both OpenCode and Copilot CLI read personal skills from.</summary>
    public static string DefaultSkillsFolder =>
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agents", "skills");

    /// <summary>Copies every skill of <paramref name="source"/> into <paramref name="target"/> and removes retired ones;
    /// <paramref name="done"/> is told after each.</summary>
    public static void InstallSkills(string source, string target, Action<SkillInstalled> done)
    {
        ArgumentNullException.ThrowIfNull(done);
        if (!Directory.Exists(source))
        {
            throw new InvalidOperationException($"skills not found next to yaar: {source}");
        }

        foreach (var skill in Directory.EnumerateDirectories(source).Where(d => File.Exists(Path.Join(d, "SKILL.md"))).Order(StringComparer.Ordinal))
        {
            var folder = Path.Join(target, Path.GetFileName(skill));
            Directory.CreateDirectory(folder);
            File.Copy(Path.Join(skill, "SKILL.md"), Path.Join(folder, "SKILL.md"), overwrite: true);
            done(new SkillInstalled(Path.GetFileName(skill), folder, false));
        }

        foreach (var retired in RetiredSkills(target))
        {
            Directory.Delete(retired, recursive: true);
            done(new SkillInstalled(Path.GetFileName(retired), retired, true));
        }
    }

    /// <summary>The model source in the settings file; 1 (endpoint) without a file.</summary>
    public static ModelSource CurrentModelSource(string file)
    {
        var settings = File.Exists(file) ? ModelSettings.Load(file) : null;
        var choice = settings switch
        {
            null => 1,
            { Copilot: true, Endpoint: true } => 3,
            { Copilot: true } => 2,
            { Endpoint: true } => 1,
            _ => NoSource,
        };
        return new ModelSource(choice, settings is not null, settings?.BaseUrl);
    }

    /// <summary>The choice "none for now": both sources off (change change-model-access-optional).</summary>
    public const int NoSource = 4;

    /// <summary>Writes the model source (change add-copilot-provider). Copilot only and "none for now" switch the endpoint
    /// off but keep its URL, so choosing 1 or 3 later needs no URL again (change fix-setup-keeps-endpoint). Without a
    /// settings file nothing is written for the endpoint alone.</summary>
    public static void SetModelSource(string file, int choice)
    {
        var copilot = choice is 2 or 3;
        if (!File.Exists(file) && choice == 1)
        {
            return;
        }

        var json = File.Exists(file)
            ? JsonNode.Parse(File.ReadAllText(file), documentOptions: Lenient)!.AsObject()
            : new JsonObject { ["apiKeyEnv"] = ModelSettings.DefaultKeyVariable, ["prices"] = new JsonObject() };
        json["copilot"] = new JsonObject { ["enabled"] = copilot };
        if (choice == NoSource || (choice == 2 && json.ContainsKey("baseUrl")))
        {
            json["endpoint"] = new JsonObject { ["enabled"] = false };
        }
        else
        {
            json.Remove("endpoint");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        SharedFile.WriteText(file, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>The endpoint URL of the settings file, also while the endpoint is switched off, or null.</summary>
    public static string? CurrentEndpoint(string file)
    {
        if (!File.Exists(file))
        {
            return null;
        }

        if (ModelSettings.Load(file).BaseUrl is { } used)
        {
            return used.AbsoluteUri.TrimEnd('/');
        }

        return JsonNode.Parse(File.ReadAllText(file), documentOptions: Lenient)?["baseUrl"] is JsonValue value
            && value.TryGetValue<string>(out var stored) && !string.IsNullOrWhiteSpace(stored)
            ? stored.TrimEnd('/')
            : null;
    }

    /// <summary>The state of the model access (decision 87), read from the files without a network call.</summary>
    /// <param name="copilotSignedIn">The last known GitHub Copilot sign-in; a token in the environment counts too.</param>
    public ModelAccessState Access(string file, bool copilotSignedIn)
    {
        var settings = LoadSettings(file);
        return ModelAccessRule.Of(settings, settings is not null && _environment.HasKey(settings),
            copilotSignedIn || !string.IsNullOrWhiteSpace(_environment.Variables(CopilotBackend.TokenVariable)));
    }

    /// <summary>Asks the Copilot runtime whether somebody is signed in on this computer; false when Copilot is off. Starts
    /// a process, so never on the UI thread.</summary>
    public bool AskCopilotSignIn(string file)
    {
        if (LoadSettings(file) is not { Copilot: true } settings)
        {
            return false;
        }

        using var access = _environment.OpenModels(settings with { BaseUrl = null }, "", TimeSpan.FromSeconds(60));
        return !access.CopilotNeedsSignIn();
    }

    /// <summary>Writes the endpoint URL; keeps prices and the key variable of an existing file. Returns the normalised URL.</summary>
    public static string SetEndpoint(string file, string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0)
        {
            throw new ArgumentException("model endpoint: expected an http or https URL without credentials");
        }

        var json = File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file), documentOptions: Lenient)!.AsObject() : new JsonObject
        {
            ["apiKeyEnv"] = ModelSettings.DefaultKeyVariable,
            ["prices"] = new JsonObject(),
        };
        var normalized = ModelSettings.Normalize(uri);
        json["baseUrl"] = normalized;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        SharedFile.WriteText(file, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return normalized;
    }

    /// <summary>Sets <c>apiKeyEnv</c>, the name of the API key's environment variable (complete-settings 1.7). Letters,
    /// digits and <c>_</c>, not starting with a digit; returns the name written.</summary>
    public static string SetKeyVariable(string file, string name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0 || trimmed.Length > 100 || char.IsAsciiDigit(trimmed[0]) || !trimmed.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
        {
            throw new ArgumentException("key variable: expected a name of letters, digits and _, not starting with a digit");
        }

        var json = File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file), documentOptions: Lenient)!.AsObject() : new JsonObject
        {
            ["prices"] = new JsonObject(),
        };
        json["apiKeyEnv"] = trimmed;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        SharedFile.WriteText(file, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return trimmed;
    }

    /// <summary>Name of the API key's variable: from the settings file, else the default.</summary>
    public static string KeyVariable(string file) =>
        File.Exists(file) ? ModelSettings.Load(file).ApiKeyEnvironmentVariable : ModelSettings.DefaultKeyVariable;

    public ApiKeyState KeyState(string variable) => new(
        !string.IsNullOrWhiteSpace(_environment.Variables(variable)),
        !string.IsNullOrWhiteSpace(_environment.KeyStore?.Read(ProtectedKeyStore.Target(variable))),
        _environment.KeyStore is not null);

    /// <summary>Stores the API key encrypted.</summary>
    public void StoreKey(string variable, string secret) =>
        (_environment.KeyStore ?? throw new PlatformNotSupportedException("the credential store is only available on Windows"))
            .Write(ProtectedKeyStore.Target(variable), secret);

    /// <summary>The model settings, or null when there is no settings file yet.</summary>
    public static ModelSettings? LoadSettings(string file) => File.Exists(file) ? ModelSettings.Load(file) : null;

    /// <summary>The API key of the settings; throws <see cref="InvalidOperationException"/> when there is none.</summary>
    public string ReadKey(ModelSettings settings) => _environment.ReadKey(settings);

    /// <summary>Opens the model sources for the check (60 s per call). Open a new one after a Copilot sign-in.</summary>
    public ModelAccess OpenForCheck(ModelSettings settings, string key) => _environment.OpenModels(settings, key, TimeSpan.FromSeconds(60));

    /// <summary>Lists the models of every source and probes each endpoint model with a tiny request, all at once.</summary>
    public static ModelCheck CheckModels(ModelAccess access)
    {
        ArgumentNullException.ThrowIfNull(access);
        var all = access.Catalog();
        var gateway = access.Gateway();
        var endpointModels = all.Models.Where(m => !m.Id.StartsWith(CopilotBackend.ModelPrefix, StringComparison.Ordinal)).ToList();
        var checks = endpointModels.Select(m => (Model: m, Task: TimedProbe(gateway, m))).ToList();
        var probes = checks.Select(c =>
        {
            var (problem, seconds) = c.Task.GetAwaiter().GetResult();
            return new ModelProbe(c.Model, problem, seconds);
        }).ToList();
        return new ModelCheck(access.Settings, endpointModels.Count, all.Models.Count - endpointModels.Count, probes);
    }

    private static async Task<(string? Problem, double Seconds)> TimedProbe(ModelGateway gateway, ModelInfo model)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var problem = await gateway.ProbeAsync(model).ConfigureAwait(false);
        return (problem, watch.Elapsed.TotalSeconds);
    }

    /// <summary>The model check of the manager's setup assistant: reads settings and key, signs in to Copilot when
    /// <paramref name="showCode"/> is given and nobody is signed in, then lists and probes the models. Never throws for
    /// network, key or sign-in problems; they come back as problem and hint.</summary>
    public ModelCheckOutcome RunModelCheck(string file, Action<string, string>? showCode = null)
    {
        if (LoadSettings(file) is not { } settings)
        {
            return new(null, false, "No model source set up.", "Choose a model source first.");
        }

        if (settings is { Endpoint: false, Copilot: false })
        {
            return new(null, false, "No model source chosen.", "Choose GitHub Copilot or an API key first.");
        }

        string key;
        try
        {
            key = ReadKey(settings);
        }
        catch (InvalidOperationException)
        {
            return new(null, false, "No API key.", $"Enter the key, or set {settings.ApiKeyEnvironmentVariable}.");
        }

        try
        {
            if (settings.Copilot)
            {
                using var signIn = OpenForCheck(settings, key);
                if (signIn.CopilotNeedsSignIn())
                {
                    if (showCode is null)
                    {
                        return new(null, true, "You are not signed in to GitHub Copilot on this computer.", "Sign in with a code in the browser.");
                    }

                    signIn.SignInCopilot(showCode);
                }
            }

            using var access = OpenForCheck(settings, key);
            return new(CheckModels(access), false, null, null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            var (what, hint) = ExplainModelProblem(ex, settings.BaseUrl ?? new Uri("https://api.githubcopilot.com/"));
            return new(null, false, what, hint);
        }
    }

    /// <summary>What went wrong in a model check and what to do, for a person (DNS, timeout, key, URL, Copilot).</summary>
    public static (string What, string Hint) ExplainModelProblem(Exception ex, Uri url)
    {
        ArgumentNullException.ThrowIfNull(ex);
        ArgumentNullException.ThrowIfNull(url);
        var host = url.Host;
        if (ex is TaskCanceledException)
        {
            return ($"{host} did not answer in time.", "Check the network or VPN connection.");
        }

        if (ex is HttpRequestException { InnerException: System.Net.Sockets.SocketException socket })
        {
            return socket.SocketErrorCode switch
            {
                System.Net.Sockets.SocketError.HostNotFound or System.Net.Sockets.SocketError.NoData or System.Net.Sockets.SocketError.TryAgain =>
                    ($"The host name {host} cannot be resolved (DNS).",
                     "Usually you are not in the company network or VPN, or the host name is wrong. Test: nslookup " + host),
                System.Net.Sockets.SocketError.ConnectionRefused or System.Net.Sockets.SocketError.TimedOut or System.Net.Sockets.SocketError.NetworkUnreachable
                    or System.Net.Sockets.SocketError.HostUnreachable =>
                    ($"{host} is not reachable ({socket.SocketErrorCode}).", "Check the network, VPN or proxy."),
                _ => ($"Connection to {host} failed ({socket.SocketErrorCode}).", "Check the network, VPN or proxy."),
            };
        }

        if (ex.Message.StartsWith("GitHub Copilot models not available", StringComparison.Ordinal))
        {
            return (ex.InnerException?.Message.Contains(CopilotBackend.NotSignedIn, StringComparison.Ordinal) == true
                    ? "You are not signed in to GitHub Copilot on this computer."
                    : ex.Message,
                "Sign in: yaar models copilot login (a code in the browser), or set YAAR_COPILOT_TOKEN; then run 'yaar setup' again.");
        }

        if (ex.Message.StartsWith("model endpoint answered 401", StringComparison.Ordinal) || ex.Message.StartsWith("model endpoint answered 403", StringComparison.Ordinal))
        {
            return ($"The endpoint rejected the API key ({ex.Message["model endpoint answered ".Length..][..3]}).", "Enter a valid key: run 'yaar setup' and type the key at step 2.");
        }

        if (ex.Message.StartsWith("model endpoint answered 404", StringComparison.Ordinal))
        {
            return ("The endpoint has no model list at this URL (404).", $"Check the URL; expected {url.AbsoluteUri}models. A host alone is enough.");
        }

        return (ex.Message, "Check the URL, the key and the network.");
    }

    /// <summary>The folder of the running program, as it would appear in PATH.</summary>
    public static string ProgramFolder => AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

    /// <summary>True when the user's PATH contains <paramref name="folder"/> (Windows only).</summary>
    public static bool UserPathContains(string folder)
    {
        var path = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "";
        return path.Split(';').Any(p => p.TrimEnd(Path.DirectorySeparatorChar).Equals(folder, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Appends <paramref name="folder"/> to the user's PATH (Windows only).</summary>
    public static void AddToUserPath(string folder)
    {
        var path = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "";
        Environment.SetEnvironmentVariable("PATH", path.Length == 0 ? folder : path.TrimEnd(';') + ";" + folder, EnvironmentVariableTarget.User);
    }
}
