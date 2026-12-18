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
            var key = ModelAccess.ReadKey(settings, environment, store);
            using var http = handler is null ? new HttpClient { Timeout = TimeSpan.FromSeconds(30) } : new HttpClient(handler, disposeHandler: false);
            using var access = new ModelAccess(settings, http, key, environment);
            return access.Catalog();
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
        var marked = Marked(current, models);
        for (var i = 0; i < models.Count; i++)
        {
            var model = models[i];
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  {(marked.Contains(model.Id) ? "*" : " ")} {i + 1,2}  {model.Id.PadRight(width)}  {model.Price?.ToString() ?? "no price"}"));
        }

        var missing = current.Where(id => Match(id, models) is null).ToList();
        if (missing.Count > 0)
        {
            output.WriteLine("    Selected now, but not offered by the model source: " + string.Join(", ", missing) + " (Enter keeps them)");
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

    /// <summary>The listed model a saved id stands for: the same id, else the same model of another provider
    /// (<c>copilot/gpt-6.2-sol</c> and <c>azure_ai/gpt-6.2-sol</c>, decision 33), so a choice made with one model source
    /// is still marked with the other (change fix-gym-models-preselect).</summary>
    private static ModelInfo? Match(string id, IReadOnlyList<ModelInfo> models) =>
        models.FirstOrDefault(m => m.Id == id)
        ?? models.FirstOrDefault(m => ModelCatalog.Name(m.Id) == ModelCatalog.Name(id));

    private static HashSet<string> Marked(IReadOnlyList<string> current, IReadOnlyList<ModelInfo> models) =>
        current.Select(id => Match(id, models)?.Id).OfType<string>().ToHashSet(StringComparer.Ordinal);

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

    /// <summary>True when rules of the folder have no own <c>model</c> and <c>yade.json</c> has no <c>defaultModel</c>,
    /// so none of them can be loaded.</summary>
    public static bool NeedsDefaultModel(string rulesFolder) =>
        Directory.Exists(rulesFolder)
        && YadeConfig.Load(rulesFolder, new List<RuleError>()).DefaultModel is null
        && RuleLoader.Load(rulesFolder).Errors.Any(e => e.ToString().Contains("has no defaultModel", StringComparison.Ordinal));

    /// <summary>Shows the models numbered with the current default marked and reads one number. Enter (or end of input)
    /// keeps the current one and returns null.</summary>
    public static string? ChooseDefault(string? current, ModelCatalog catalog, TextWriter output, TextReader input)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var models = catalog.Models;
        if (models.Count == 0)
        {
            output.WriteLine("  The endpoint lists no models.");
            return null;
        }

        var width = models.Max(m => m.Id.Length);
        var marked = current is null ? new HashSet<string>(StringComparer.Ordinal) : Marked([current], models);
        for (var i = 0; i < models.Count; i++)
        {
            var mark = marked.Contains(models[i].Id) ? "*" : " ";
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"   {mark}{i + 1,2}  {models[i].Id.PadRight(width)}  {models[i].Price?.ToString() ?? "no price"}"));
        }

        while (true)
        {
            output.Write(current is null ? "  Number of the default model, Enter to skip: " : $"  Number of the default model, Enter keeps {current}: ");
            var answer = input.ReadLine()?.Trim() ?? "";
            if (answer.Length == 0)
            {
                return null;
            }

            if (int.TryParse(answer, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 && n <= models.Count)
            {
                return models[n - 1].Id;
            }

            output.WriteLine($"  Not accepted: use a number from 1 to {models.Count}.");
        }
    }

    /// <summary>Writes <c>defaultModel</c> into <c>yade.json</c> of the rule folder and keeps everything else.</summary>
    public static void WriteDefault(string rulesFolder, string model)
    {
        var json = ReadJson(rulesFolder);
        json["defaultModel"] = model;
        WriteJson(rulesFolder, json);
    }

    /// <summary>The default-model step of <c>yade setup</c> for one rule folder: shows the current value and lets the
    /// user keep or change it; warns when rules cannot be loaded without one.</summary>
    public static void AskDefaultModel(string label, string rulesFolder, Func<ModelCatalog?> catalog, TextWriter output, TextReader input)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!Directory.Exists(rulesFolder))
        {
            return;
        }

        var config = YadeConfig.Load(rulesFolder, new List<RuleError>());
        var current = config.DefaultModel;
        output.WriteLine($"  {label}: gym models: {(config.Gym.Models.Count == 0 ? "none" : string.Join(", ", config.Gym.Models))} (change with yade models select)");
        output.WriteLine($"  {label}: default model for rules without their own model: {current ?? "none"}");
        if (NeedsDefaultModel(rulesFolder))
        {
            output.WriteLine("  Rules have no model and no default is set, so none of them can be loaded.");
        }

        var models = catalog();
        if (models is null)
        {
            output.WriteLine("  Model list not available; run 'yade setup' again when the endpoint is reachable.");
            return;
        }

        if (ChooseDefault(current, models, output, input) is { } chosen && chosen != current)
        {
            WriteDefault(rulesFolder, chosen);
            output.WriteLine($"  defaultModel in {Path.Join(rulesFolder, YadeConfig.FileName)}: {chosen} (not committed)");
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
