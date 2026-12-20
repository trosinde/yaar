using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Copilot;
using Yaar.Core;
using Yaar.Core.Models;

namespace Yaar.Application;

/// <summary>Model sources and settings: list models, switch GitHub Copilot, sign in, the API key (spec
/// <c>model-access</c>, changes add-copilot-provider and add-copilot-sign-in).</summary>
public sealed class ModelService(YaarEnvironment environment)
{
    /// <summary>Environment variable with a GitHub token for Copilot instead of the sign-in.</summary>
    public const string CopilotTokenVariable = CopilotBackend.TokenVariable;

    /// <summary>Prefix of the models of the user's GitHub Copilot license.</summary>
    public const string CopilotModelPrefix = CopilotBackend.ModelPrefix;

    /// <summary>Part of the error when nobody is signed in to GitHub Copilot.</summary>
    public const string CopilotNotSignedIn = CopilotBackend.NotSignedIn;

    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>Path of the model settings: the option, else <c>YAAR_MODELS</c>, else the default file.</summary>
    public string SettingsPath(string? option) => _environment.ModelSettingsPath(option);

    /// <summary>The models of every switched-on source.</summary>
    public ModelCatalog Catalog(string? modelsFile, TimeSpan? timeout = null)
    {
        using var access = _environment.OpenModels(modelsFile, timeout);
        return access.Catalog();
    }

    /// <summary>The models, or null when no model settings exist yet or both sources are switched off.</summary>
    public ModelCatalog? CatalogIfSetUp(string? modelsFile) =>
        File.Exists(SettingsPath(modelsFile)) && _environment.LoadModelSettings(modelsFile) is not { Endpoint: false, Copilot: false }
            ? Catalog(modelsFile)
            : null;

    /// <summary>True when the settings file switches GitHub Copilot on.</summary>
    public static bool CopilotEnabled(string file) => ModelSettings.Load(file).Copilot;

    /// <summary>Switches the user's GitHub Copilot models (<c>copilot/…</c>) on or off; changes only that key. Off makes the
    /// endpoint the only source again (change fix-setup-keeps-endpoint). False when the file does not exist.</summary>
    public static bool SetCopilot(string file, bool on)
    {
        if (!File.Exists(file))
        {
            return false;
        }

        var json = JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
        })?.AsObject() ?? throw new InvalidOperationException($"{file}: expected an object");
        json["copilot"] = new JsonObject { ["enabled"] = on };
        if (!on)
        {
            if (json.ContainsKey("baseUrl"))
            {
                json.Remove("endpoint");
            }
            else
            {
                // No endpoint either: no model access until one is set up (change change-model-access-optional).
                json["endpoint"] = new JsonObject { ["enabled"] = false };
            }
        }

        SharedFile.WriteText(file, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return true;
    }

    /// <summary>Signs in to GitHub Copilot with a code in the browser unless someone is signed in. Returns the account,
    /// or null when someone was signed in already. A missing API key does not stop it.</summary>
    public string? SignInCopilot(string file, Action<string, string> showCode)
    {
        var settings = ModelSettings.Load(file);
        string key;
        try
        {
            key = _environment.ReadKey(settings);
        }
        catch (InvalidOperationException)
        {
            key = "";
        }

        using var access = _environment.OpenModels(settings, key);
        return access.CopilotNeedsSignIn() ? access.SignInCopilot(showCode) : null;
    }

    /// <summary>Name of the API key's environment variable in the settings.</summary>
    public string KeyVariable(string? modelsFile) => _environment.LoadModelSettings(modelsFile).ApiKeyEnvironmentVariable;

    /// <summary>Stores the API key encrypted in the credential store.</summary>
    public void StoreKey(string variable, string secret) =>
        RequireStore().Write(ProtectedKeyStore.Target(variable), secret);

    /// <summary>Removes the stored API key; false when none was stored.</summary>
    public bool ClearKey(string variable) => RequireStore().Delete(ProtectedKeyStore.Target(variable));

    /// <summary>True when the credential store is available (Windows).</summary>
    public bool HasKeyStore => _environment.KeyStore is not null;

    private IKeyStore RequireStore() =>
        _environment.KeyStore ?? throw new PlatformNotSupportedException("the credential store is only available on Windows");
}
