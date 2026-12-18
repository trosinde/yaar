using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yade.Core;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary>Guided choice of the models the gym measures (<c>gym.models</c> in <c>yade.json</c> of a rule repository).</summary>
internal static class ModelSelection
{
    /// <summary>Loads the models of the endpoint; null with a reason printed when that is not possible.</summary>
    public static ModelCatalog? LoadCatalog(
        TextWriter output, Func<string, string?> environment, HttpMessageHandler? handler, IKeyStore? store, string? modelsFile = null)
    {
        try
        {
            var settings = ModelSettings.Load(ModelSettings.ResolvePath(modelsFile, environment));
            var key = ApiKey.Read(settings.ApiKeyEnvironmentVariable, environment, store);
            using var http = handler is null ? new HttpClient { Timeout = TimeSpan.FromSeconds(30) } : new HttpClient(handler, disposeHandler: false);
            return ModelCatalog.LoadAsync(settings, http, key).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            output.WriteLine($"  Cannot list models: {ex.Message}");
            output.WriteLine("  Run 'yade setup' (endpoint and key) first; choose models later with: yade models select --project <name>");
            return null;
        }
    }

    /// <summary>Shows the models numbered (current ones marked) and reads the choice; an empty answer keeps the current
    /// selection and returns null.</summary>
    public static List<string>? Choose(IReadOnlyList<string> current, ModelCatalog catalog, TextWriter output, TextReader input)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(catalog);
        var models = catalog.Models;
        if (models.Count == 0)
        {
            output.WriteLine("  The endpoint lists no models.");
            return null;
        }

        output.WriteLine("  Models the gym measures each rule with (2 to 3 are usual: one cheap, one medium, one strong):");
        var width = models.Max(m => m.Id.Length);
        for (var i = 0; i < models.Count; i++)
        {
            var model = models[i];
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  {(current.Contains(model.Id) ? "*" : " ")} {i + 1,2}  {model.Id.PadRight(width)}  {model.Price?.ToString() ?? "no price"}"));
        }

        while (true)
        {
            output.Write(current.Count > 0
                ? $"  Numbers separated by comma (* = selected now), empty keeps {string.Join(", ", current)}: "
                : "  Numbers separated by comma, e.g. 1,3, empty for none: ");
            var answer = (input.ReadLine() ?? throw new OperationCanceledException()).Trim();
            if (answer.Length == 0)
            {
                return null;
            }

            var chosen = new List<string>();
            var valid = true;
            foreach (var token in answer.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 && n <= models.Count)
                {
                    if (!chosen.Contains(models[n - 1].Id))
                    {
                        chosen.Add(models[n - 1].Id);
                    }
                }
                else
                {
                    valid = false;
                }
            }

            if (valid && chosen.Count > 0)
            {
                return chosen;
            }

            output.WriteLine($"  Not accepted: use numbers from 1 to {models.Count}.");
        }
    }

    /// <summary>Writes <c>gym.models</c> into <c>yade.json</c> of the rule folder and keeps everything else.</summary>
    public static void Write(string rulesFolder, IReadOnlyList<string> models)
    {
        ArgumentNullException.ThrowIfNull(models);
        var json = ReadJson(rulesFolder);
        if (json["gym"] is not JsonObject gym)
        {
            gym = new JsonObject();
            json["gym"] = gym;
        }

        var array = new JsonArray();
        foreach (var model in models)
        {
            array.Add(model);
        }

        gym["models"] = array;
        WriteJson(rulesFolder, json);
    }

    /// <summary>Rules without their own <c>model</c> are rejected unless <c>yade.json</c> has <c>defaultModel</c>.
    /// When that is the case, asks for one model and writes it; returns true when it was written.</summary>
    public static bool EnsureDefaultModel(string rulesFolder, Func<ModelCatalog?> catalog, TextWriter output, TextReader input)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!Directory.Exists(rulesFolder) || YadeConfig.Load(rulesFolder, new List<RuleError>()).DefaultModel is not null
            || !RuleLoader.Load(rulesFolder).Errors.Any(e => e.ToString().Contains("has no defaultModel", StringComparison.Ordinal)))
        {
            return false;
        }

        output.WriteLine($"  Rules in {rulesFolder} have no model, so none can be loaded. Choose the model they use by default (defaultModel in {YadeConfig.FileName}).");
        var models = catalog();
        if (models is null || models.Models.Count == 0)
        {
            output.WriteLine("  Model list not available; run 'yade setup' again when the endpoint is reachable.");
            return false;
        }

        var width = models.Models.Max(m => m.Id.Length);
        for (var i = 0; i < models.Models.Count; i++)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"    {i + 1,2}  {models.Models[i].Id.PadRight(width)}  {models.Models[i].Price?.ToString() ?? "no price"}"));
        }

        while (true)
        {
            output.Write("  Number of the default model, empty to skip: ");
            var answer = (input.ReadLine() ?? throw new OperationCanceledException()).Trim();
            if (answer.Length == 0)
            {
                output.WriteLine("  Skipped; the rules stay unusable until defaultModel is set (yade setup asks again).");
                return false;
            }

            if (int.TryParse(answer, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 && n <= models.Models.Count)
            {
                var json = ReadJson(rulesFolder);
                json["defaultModel"] = models.Models[n - 1].Id;
                WriteJson(rulesFolder, json);
                output.WriteLine($"  defaultModel in {Path.Join(rulesFolder, YadeConfig.FileName)}: {models.Models[n - 1].Id} (not committed)");
                return true;
            }

            output.WriteLine($"  Not accepted: use a number from 1 to {models.Models.Count}.");
        }
    }

    private static JsonObject ReadJson(string rulesFolder)
    {
        var file = Path.Join(rulesFolder, YadeConfig.FileName);
        return File.Exists(file)
            ? JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }) as JsonObject
                ?? throw new InvalidOperationException($"{file}: expected an object")
            : new JsonObject();
    }

    private static void WriteJson(string rulesFolder, JsonObject json) =>
        File.WriteAllText(Path.Join(rulesFolder, YadeConfig.FileName), json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");

    /// <summary><c>yade models select</c>: choose and write at once. Returns false when nothing was written.</summary>
    public static bool Run(string rulesFolder, ModelCatalog catalog, TextWriter output, TextReader input)
    {
        var current = YadeConfig.Load(rulesFolder, new List<RuleError>()).Gym.Models;
        var chosen = Choose(current, catalog, output, input);
        if (chosen is null)
        {
            output.WriteLine(current.Count > 0 ? "  Models kept." : "  No models chosen; choose later with: yade models select --project <name>");
            return false;
        }

        Write(rulesFolder, chosen);
        output.WriteLine($"  gym.models in {Path.Join(rulesFolder, YadeConfig.FileName)}: {string.Join(", ", chosen)}");
        return true;
    }
}
