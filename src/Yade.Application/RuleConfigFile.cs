using System.Text.Json;
using System.Text.Json.Nodes;
using Yade.Core;

namespace Yade.Application;

/// <summary>Changes single keys of <c>yade.json</c> in a rule folder and keeps everything else.</summary>
public static class RuleConfigFile
{
    /// <summary>Writes <c>gym.models</c>: the models the gym measures each rule with.</summary>
    public static void WriteGymModels(string rulesFolder, IReadOnlyList<string> models)
    {
        ArgumentNullException.ThrowIfNull(models);
        var json = Read(rulesFolder);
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
        Write(rulesFolder, json);
    }

    /// <summary>Writes <c>discovery.reviewers</c>: the people whose review comments rule discovery reads (decision 66);
    /// keeps the thresholds of the section.</summary>
    public static void WriteDiscoveryReviewers(string rulesFolder, IReadOnlyList<DiscoveryReviewer> reviewers)
    {
        ArgumentNullException.ThrowIfNull(reviewers);
        var json = Read(rulesFolder);
        if (json["discovery"] is not JsonObject discovery)
        {
            discovery = new JsonObject();
            json["discovery"] = discovery;
        }

        var array = new JsonArray();
        foreach (var reviewer in reviewers.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            array.Add(new JsonObject { ["name"] = reviewer.Name, ["id"] = reviewer.Id });
        }

        discovery["reviewers"] = array;
        Write(rulesFolder, json);
    }

    /// <summary>Writes <c>defaultModel</c>: the model of rules without their own.</summary>
    public static void WriteDefaultModel(string rulesFolder, string model)
    {
        var json = Read(rulesFolder);
        json["defaultModel"] = model;
        Write(rulesFolder, json);
    }

    /// <summary>True when rules of the folder have no own <c>model</c> and <c>yade.json</c> has no <c>defaultModel</c>,
    /// so none of them can be loaded.</summary>
    public static bool NeedsDefaultModel(string rulesFolder) =>
        Directory.Exists(rulesFolder)
        && YadeConfig.Load(rulesFolder, new List<RuleError>()).DefaultModel is null
        && RuleLoader.Load(rulesFolder).Errors.Any(e => e.ToString().Contains("has no defaultModel", StringComparison.Ordinal));

    /// <summary>The configuration of the rule folder; problems in it are ignored here (rule commands report them).</summary>
    public static YadeConfig Load(string rulesFolder) => YadeConfig.Load(rulesFolder, new List<RuleError>());

    /// <summary>Path of <c>yade.json</c> in the rule folder.</summary>
    public static string PathOf(string rulesFolder) => Path.Join(rulesFolder, YadeConfig.FileName);

    private static JsonObject Read(string rulesFolder)
    {
        var file = PathOf(rulesFolder);
        return File.Exists(file)
            ? JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }) as JsonObject
                ?? throw new InvalidOperationException($"{file}: expected an object")
            : new JsonObject();
    }

    private static void Write(string rulesFolder, JsonObject json) =>
        File.WriteAllText(PathOf(rulesFolder), json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
}
