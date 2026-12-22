using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Cache;

namespace Yaar.Application;

/// <summary>A level with its label, definition and examples, as the project settings edit it.</summary>
public sealed record LevelSetting(string Id, string Label, string Definition, string Examples);

/// <summary>A severity with its definition and examples.</summary>
public sealed record SeveritySetting(string Id, string Definition, string Examples);

/// <summary>Every setting of <c>yaar.json</c> the manager edits (owner request 19.12.2026: everything of a project in
/// the project settings, nothing only in files). Examples are one per line.</summary>
public sealed record RepositorySettings(
    string? DefaultModel, IReadOnlyList<string> GymModels, int MinBadCases, int MinGoodCases,
    string WikiFolder, string? WikiPageUrl,
    int MinPullRequests, double MinPrecision, double NoisyPrecision,
    bool StatsEnabled, int MinReviews,
    IReadOnlyList<LevelSetting> Levels, IReadOnlyList<SeveritySetting> Severities,
    bool ShareDecisions = true, int LineTolerance = 3, string Teams = "",
    bool GroupFindings = true, string? GroupingModel = null);

/// <summary>Changes single keys of <c>yaar.json</c> in a rule folder and keeps everything else.</summary>
public static class RuleConfigFile
{
    public static readonly IReadOnlyList<string> SeverityIds = ["critical", "major", "minor"];

    /// <summary>The settings of the rule folder as they apply now (defaults where <c>yaar.json</c> says nothing).</summary>
    public static RepositorySettings Settings(string rulesFolder)
    {
        var config = Load(rulesFolder);
        static string Lines(IReadOnlyList<string> list) => string.Join("\n", list);
        return new RepositorySettings(
            config.DefaultModel, config.Gym.Models, config.Gym.MinBadCases, config.Gym.MinGoodCases,
            config.Wiki.Folder, config.Wiki.PageUrl,
            config.Release.Global.MinPullRequests, config.Release.Global.MinPrecision, config.Release.NoisyPrecision,
            config.Stats.Enabled, config.Stats.MinReviews,
            [.. config.Levels.Select(l => config.Definitions.Levels.TryGetValue(l.Id, out var d)
                ? new LevelSetting(l.Id, l.Label, d.Text, Lines(d.Examples))
                : new LevelSetting(l.Id, l.Label, "", ""))],
            [.. SeverityIds.Select(id => config.Definitions.Severities.TryGetValue(id, out var d)
                ? new SeveritySetting(id, d.Text, Lines(d.Examples))
                : new SeveritySetting(id, "", ""))],
            config.Triage.Shared, config.Triage.LineTolerance, TeamsText(config.Reporting.Teams),
            config.Grouping.Enabled, config.Grouping.Model);
    }

    /// <summary>Teams as the settings form shows them, one per line: "Weighing: src/Weighing/, src/Tare/".</summary>
    public static string TeamsText(IReadOnlyList<ReportTeam> teams)
    {
        ArgumentNullException.ThrowIfNull(teams);
        return string.Join("\n", teams.Select(t => t.Name + ": " + string.Join(", ", t.Paths)));
    }

    /// <summary>Reads the lines of <see cref="TeamsText"/>; empty lines are ignored; throws with the line that is wrong.</summary>
    public static IReadOnlyList<ReportTeam> ParseTeams(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var teams = new List<ReportTeam>();
        foreach (var line in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            var paths = colon < 0 ? [] : line[(colon + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (colon <= 0 || paths.Length == 0)
            {
                throw new ArgumentException($"Teams: \"{line}\" – write one team per line as name: path, path (e.g. Weighing: src/Weighing/).");
            }

            var name = line[..colon].Trim();
            if (teams.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException($"Teams: the name \"{name}\" is used twice.");
            }

            teams.Add(new ReportTeam(name, [.. paths.Select(ReportTeam.Normalize)]));
        }

        return teams;
    }

    /// <summary>Writes every key of <paramref name="settings"/> into <c>yaar.json</c>, keeps all other keys (for example
    /// per-rule release thresholds), and checks the file with the same reader as every command: on a problem the old file
    /// comes back and the problems are thrown. With a git work tree the file is committed (not pushed). Returns the
    /// commit or null.</summary>
    public static string? Save(string rulesFolder, RepositorySettings settings, GitRunner? git = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var file = PathOf(rulesFolder);
        var original = File.Exists(file) ? File.ReadAllText(file) : null;
        var json = Read(rulesFolder);
        if (string.IsNullOrWhiteSpace(settings.DefaultModel))
        {
            json.Remove("defaultModel");
        }
        else
        {
            json["defaultModel"] = settings.DefaultModel.Trim();
        }

        var gym = Child(json, "gym");
        gym["models"] = new JsonArray([.. settings.GymModels.Select(m => (JsonNode?)JsonValue.Create(m))]);
        gym["minBadCases"] = settings.MinBadCases;
        gym["minGoodCases"] = settings.MinGoodCases;

        var wiki = Child(json, "wiki");
        wiki["folder"] = string.IsNullOrWhiteSpace(settings.WikiFolder) ? WikiSettings.Default.Folder : settings.WikiFolder.Trim();
        if (string.IsNullOrWhiteSpace(settings.WikiPageUrl))
        {
            wiki.Remove("pageUrl");
        }
        else
        {
            wiki["pageUrl"] = settings.WikiPageUrl.Trim();
        }

        var release = Child(json, "release");
        release["minPullRequests"] = settings.MinPullRequests;
        release["minPrecision"] = settings.MinPrecision;
        release["noisyPrecision"] = settings.NoisyPrecision;

        var stats = Child(json, "stats");
        stats["enabled"] = settings.StatsEnabled;
        stats["minReviews"] = settings.MinReviews;

        var triage = Child(json, "triage");
        triage["shared"] = settings.ShareDecisions;
        triage["lineTolerance"] = settings.LineTolerance;

        var grouping = Child(json, "grouping");
        grouping["enabled"] = settings.GroupFindings;
        if (string.IsNullOrWhiteSpace(settings.GroupingModel))
        {
            grouping.Remove("model");
        }
        else
        {
            grouping["model"] = settings.GroupingModel.Trim();
        }

        var teams = ParseTeams(settings.Teams);
        if (teams.Count == 0)
        {
            if (json["reporting"] is JsonObject old)
            {
                old.Remove("teams");
                if (old.Count == 0)
                {
                    json.Remove("reporting");
                }
            }
        }
        else
        {
            Child(json, "reporting")["teams"] = new JsonArray([.. teams.Select(t => (JsonNode?)new JsonObject
            {
                ["name"] = t.Name,
                ["paths"] = new JsonArray([.. t.Paths.Select(p => (JsonNode?)JsonValue.Create(p))]),
            })]);
        }

        json["levels"] = new JsonArray([.. settings.Levels.Select(l => (JsonNode?)Definition(new JsonObject { ["id"] = l.Id.Trim(), ["label"] = l.Label.Trim() }, l.Definition, l.Examples))]);
        json["severities"] = new JsonArray([.. settings.Severities.Select(s => (JsonNode?)Definition(new JsonObject { ["id"] = s.Id }, s.Definition, s.Examples))]);

        Write(rulesFolder, json);
        var errors = new List<RuleError>();
        YaarConfig.Load(rulesFolder, errors);
        if (errors.Count > 0)
        {
            if (original is null)
            {
                File.Delete(file);
            }
            else
            {
                File.WriteAllText(file, original);
            }

            throw new InvalidOperationException("Not saved: " + string.Join("; ", errors.Select(e => e.Message)));
        }

        if (git is null || !new RuleRepository(git).IsWorkTree(rulesFolder))
        {
            return null;
        }

        var name = YaarConfig.NameIn(rulesFolder);
        git.Check(rulesFolder, "add", "--", name);
        if (git.Run(rulesFolder, "diff", "--cached", "--quiet", "--", name).Succeeded)
        {
            return null;
        }

        git.Check(rulesFolder, "commit", "--quiet", "-m", $"Project settings ({name}) from the YAAR manager", "--", name);
        return new RuleRepository(git).Head(rulesFolder);
    }

    private static JsonObject Child(JsonObject json, string name)
    {
        if (json[name] is JsonObject child)
        {
            return child;
        }

        var created = new JsonObject();
        json[name] = created;
        return created;
    }

    private static JsonObject Definition(JsonObject item, string definition, string examples)
    {
        if (!string.IsNullOrWhiteSpace(definition))
        {
            item["definition"] = definition.Trim();
            var list = examples.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            item["examples"] = new JsonArray([.. list.Select(e => (JsonNode?)JsonValue.Create(e))]);
        }

        return item;
    }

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

    /// <summary>True when rules of the folder have no own <c>model</c> and <c>yaar.json</c> has no <c>defaultModel</c>,
    /// so none of them can be loaded.</summary>
    public static bool NeedsDefaultModel(string rulesFolder) =>
        Directory.Exists(rulesFolder)
        && YaarConfig.Load(rulesFolder, new List<RuleError>()).DefaultModel is null
        && RuleLoader.Load(rulesFolder).Errors.Any(e => e.ToString().Contains("has no defaultModel", StringComparison.Ordinal));

    /// <summary>The configuration of the rule folder; problems in it are ignored here (rule commands report them).</summary>
    public static YaarConfig Load(string rulesFolder) => YaarConfig.Load(rulesFolder, new List<RuleError>());

    /// <summary>Path of <c>yaar.json</c> in the rule folder.</summary>
    public static string PathOf(string rulesFolder) => YaarConfig.PathIn(rulesFolder);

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
