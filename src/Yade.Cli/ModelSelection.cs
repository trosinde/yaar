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
        var file = Path.Join(rulesFolder, YadeConfig.FileName);
        var json = File.Exists(file)
            ? JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }) as JsonObject
                ?? throw new InvalidOperationException($"{file}: expected an object")
            : new JsonObject();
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
        File.WriteAllText(file, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }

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
