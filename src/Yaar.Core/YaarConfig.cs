using System.Text.Json;

namespace Yaar.Core;

/// <summary>A review level, e.g. <c>L2</c> Convention.</summary>
public sealed record RuleLevel(string Id, string Label);

/// <summary>Settings of a rule repository, file <c>yaar.json</c> in its root (design D6).</summary>
/// <param name="Levels">Allowed values of <c>level</c>.</param>
/// <param name="DefaultModel">Model for rules without <c>model</c>; none means such a rule is an error.</param>
public sealed record YaarConfig(IReadOnlyList<RuleLevel> Levels, string? DefaultModel)
{
    public const string FileName = "yaar.json";

    /// <summary>The settings file <paramref name="root"/> uses: <c>yaar.json</c>, or the one of a rule repository from the
    /// time of YADE until somebody renames it (decision 94).</summary>
    public static string NameIn(string root) =>
        !File.Exists(Path.Join(root, FileName)) && File.Exists(Path.Join(root, FormerName.ConfigFile)) ? FormerName.ConfigFile : FileName;

    /// <summary>Path of <see cref="NameIn"/>.</summary>
    public static string PathIn(string root) => Path.Join(root, NameIn(root));

    /// <summary>Gym settings, key <c>gym</c> (change add-gym-measure, design D1).</summary>
    public GymSettings Gym { get; init; } = GymSettings.Default;

    /// <summary>Definitions and examples per level and severity (change add-gym-release, design D3).</summary>
    public Definitions Definitions { get; init; } = Definitions.BuiltIn;

    /// <summary>Usage statistics, key <c>stats</c> (change add-rule-usage-stats).</summary>
    public StatsSettings Stats { get; init; } = StatsSettings.Default;

    /// <summary>Thresholds of the hint "ready for released" and of the mark "noisy" (change add-manager-reporting).</summary>
    public ReleaseSettings Release { get; init; } = ReleaseSettings.Default;

    /// <summary>Decisions on findings shared with the team, key <c>triage</c> (change add-shared-triage).</summary>
    public TriageSettings Triage { get; init; } = TriageSettings.Default;

    /// <summary>Findings with one cause as one, key <c>grouping</c> (change add-finding-groups).</summary>
    public GroupingSettings Grouping { get; init; } = GroupingSettings.Default;

    /// <summary>Wiki pages of the rules, key <c>wiki</c> (change add-rule-wiki, decision 45).</summary>
    public WikiSettings Wiki { get; init; } = WikiSettings.Default;

    /// <summary>Rule discovery from review comments, key <c>discovery</c> (change add-rule-discovery, decision 66).</summary>
    public DiscoverySettings Discovery { get; init; } = DiscoverySettings.Default;

    /// <summary>Reports, key <c>reporting</c>: teams as groups of paths (change add-report-grouping).</summary>
    public ReportingSettings Reporting { get; init; } = ReportingSettings.Default;

    /// <summary>Used when the root has no <c>yaar.json</c>: levels L1 to L4, no default model.</summary>
    public static YaarConfig Default { get; } = new(
        [
            new RuleLevel("L1", "Mechanical"),
            new RuleLevel("L2", "Convention"),
            new RuleLevel("L3", "Design"),
            new RuleLevel("L4", "Systemic"),
        ],
        null);

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Reads <c>yaar.json</c> from <paramref name="root"/>. Problems are added to <paramref name="errors"/>;
    /// a value with a problem keeps its default.</summary>
    public static YaarConfig Load(string root, ICollection<RuleError> errors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentNullException.ThrowIfNull(errors);

        var file = PathIn(root);
        if (!File.Exists(file))
        {
            return Default;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllText(file), JsonOptions);
        }
        catch (JsonException ex)
        {
            errors.Add(new RuleError(FileName, (int?)(ex.LineNumber + 1), "invalid JSON: " + FirstSentence(ex.Message)));
            return Default;
        }

        using (document)
        {
            var json = document.RootElement;
            if (json.ValueKind != JsonValueKind.Object)
            {
                errors.Add(new RuleError(FileName, null, "expected an object with levels and defaultModel"));
                return Default;
            }

            return new YaarConfig(ReadLevels(json, errors) ?? Default.Levels, ReadDefaultModel(json, errors))
            {
                Gym = ReadGym(json, errors),
                Definitions = ReadDefinitions(json, errors),
                Stats = ReadStats(json, errors),
                Release = ReadRelease(json, errors),
                Triage = ReadTriage(json, errors),
                Grouping = ReadGrouping(json, errors),
                Wiki = ReadWiki(json, errors),
                Discovery = ReadDiscovery(json, errors),
                Reporting = ReadReporting(json, errors),
            };
        }
    }

    private static List<RuleLevel>? ReadLevels(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("levels", out var levels))
        {
            return null;
        }

        if (levels.ValueKind != JsonValueKind.Array || levels.GetArrayLength() == 0)
        {
            errors.Add(new RuleError(FileName, null, "levels: expected a list of at least one level"));
            return null;
        }

        var result = new List<RuleLevel>();
        foreach (var level in levels.EnumerateArray())
        {
            if (level.ValueKind != JsonValueKind.Object
                || !level.TryGetProperty("id", out var id)
                || id.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(id.GetString()))
            {
                errors.Add(new RuleError(FileName, null, "levels: every level needs an id, e.g. { \"id\": \"L1\", \"label\": \"Mechanical\" }"));
                return null;
            }

            var label = level.TryGetProperty("label", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString()! : "";
            var levelId = id.GetString()!.Trim();
            if (result.Exists(r => r.Id == levelId))
            {
                errors.Add(new RuleError(FileName, null, $"levels: duplicate id '{levelId}'"));
                return null;
            }

            result.Add(new RuleLevel(levelId, label));
        }

        return result;
    }

    private static string? ReadDefaultModel(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("defaultModel", out var model) || model.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (model.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(model.GetString()))
        {
            errors.Add(new RuleError(FileName, null, "defaultModel: expected a model name"));
            return null;
        }

        return model.GetString()!.Trim();
    }

    private static GymSettings ReadGym(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("gym", out var gym) || gym.ValueKind == JsonValueKind.Null)
        {
            return GymSettings.Default;
        }

        if (gym.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new RuleError(FileName, null, "gym: expected an object with minBadCases, minGoodCases and models"));
            return GymSettings.Default;
        }

        var models = new List<string>();
        if (gym.TryGetProperty("models", out var list))
        {
            if (list.ValueKind != JsonValueKind.Array
                || list.EnumerateArray().Any(m => m.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(m.GetString())))
            {
                errors.Add(new RuleError(FileName, null, "gym.models: expected a list of model ids"));
            }
            else
            {
                models.AddRange(list.EnumerateArray().Select(m => m.GetString()!.Trim()).Distinct(StringComparer.Ordinal));
            }
        }

        return new GymSettings(
            Minimum(gym, "minBadCases", errors),
            Minimum(gym, "minGoodCases", errors),
            models);
    }

    private static WikiSettings ReadWiki(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("wiki", out var wiki) || wiki.ValueKind == JsonValueKind.Null)
        {
            return WikiSettings.Default;
        }

        if (wiki.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new RuleError(FileName, null, "wiki: expected an object with folder and pageUrl"));
            return WikiSettings.Default;
        }

        var folder = WikiSettings.Default.Folder;
        if (wiki.TryGetProperty("folder", out var f))
        {
            var text = f.ValueKind == JsonValueKind.String ? f.GetString()!.Trim().Replace('\\', '/').Trim('/') : "";
            if (text.Length == 0 || Path.IsPathRooted(text) || text.Split('/').Any(part => part is "." or ".." or ""))
            {
                errors.Add(new RuleError(FileName, null, "wiki.folder: expected a folder below the rule repository, e.g. \"wiki\""));
            }
            else
            {
                folder = text;
            }
        }

        string? pageUrl = null;
        if (wiki.TryGetProperty("pageUrl", out var u) && u.ValueKind != JsonValueKind.Null)
        {
            var text = u.ValueKind == JsonValueKind.String ? u.GetString()!.Trim() : "";
            if (!text.Contains("{id}", StringComparison.Ordinal)
                || !Uri.TryCreate(text.Replace("{id}", "x", StringComparison.Ordinal).Replace("{category}", "x", StringComparison.Ordinal), UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https"))
            {
                errors.Add(new RuleError(FileName, null, "wiki.pageUrl: expected an http or https URL with {id} (and optionally {category})"));
            }
            else
            {
                pageUrl = text;
            }
        }

        var hyphensAsSpaces = wiki.TryGetProperty("hyphensAsSpaces", out var h) && h.ValueKind == JsonValueKind.True;
        return new WikiSettings(folder, pageUrl, hyphensAsSpaces);
    }

    private static StatsSettings ReadStats(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("stats", out var stats) || stats.ValueKind == JsonValueKind.Null)
        {
            return StatsSettings.Default;
        }

        if (stats.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new RuleError(FileName, null, "stats: expected an object with enabled and minReviews"));
            return StatsSettings.Default;
        }

        var enabled = StatsSettings.Default.Enabled;
        if (stats.TryGetProperty("enabled", out var value))
        {
            if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                enabled = value.GetBoolean();
            }
            else
            {
                errors.Add(new RuleError(FileName, null, "stats.enabled: expected true or false"));
            }
        }

        var minReviews = StatsSettings.Default.MinReviews;
        if (stats.TryGetProperty("minReviews", out var number))
        {
            if (number.ValueKind == JsonValueKind.Number && number.TryGetInt32(out var parsed) && parsed >= 1)
            {
                minReviews = parsed;
            }
            else
            {
                errors.Add(new RuleError(FileName, null, "stats.minReviews: expected a whole number of at least 1"));
            }
        }

        return new StatsSettings(enabled, minReviews);
    }

    private static GroupingSettings ReadGrouping(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("grouping", out var grouping) || grouping.ValueKind == JsonValueKind.Null)
        {
            return GroupingSettings.Default;
        }

        if (grouping.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new RuleError(FileName, null, "grouping: expected an object with enabled and model"));
            return GroupingSettings.Default;
        }

        var enabled = GroupingSettings.Default.Enabled;
        if (grouping.TryGetProperty("enabled", out var value))
        {
            if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                enabled = value.GetBoolean();
            }
            else
            {
                errors.Add(new RuleError(FileName, null, "grouping.enabled: expected true or false"));
            }
        }

        string? model = null;
        if (grouping.TryGetProperty("model", out var name) && name.ValueKind != JsonValueKind.Null)
        {
            if (name.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(name.GetString()))
            {
                model = name.GetString()!.Trim();
            }
            else
            {
                errors.Add(new RuleError(FileName, null, "grouping.model: expected the id of a model, or leave it out for the default model"));
            }
        }

        return new GroupingSettings(enabled, model);
    }

    private static TriageSettings ReadTriage(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("triage", out var triage) || triage.ValueKind == JsonValueKind.Null)
        {
            return TriageSettings.Default;
        }

        if (triage.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new RuleError(FileName, null, "triage: expected an object with shared and lineTolerance"));
            return TriageSettings.Default;
        }

        var shared = TriageSettings.Default.Shared;
        if (triage.TryGetProperty("shared", out var value))
        {
            if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                shared = value.GetBoolean();
            }
            else
            {
                errors.Add(new RuleError(FileName, null, "triage.shared: expected true or false"));
            }
        }

        var tolerance = TriageSettings.Default.LineTolerance;
        if (triage.TryGetProperty("lineTolerance", out var number))
        {
            if (number.ValueKind == JsonValueKind.Number && number.TryGetInt32(out var parsed) && parsed is >= 0 and <= 50)
            {
                tolerance = parsed;
            }
            else
            {
                errors.Add(new RuleError(FileName, null, "triage.lineTolerance: expected a whole number from 0 to 50"));
            }
        }

        return new TriageSettings(shared, tolerance);
    }

    private static ReleaseSettings ReadRelease(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("release", out var release) || release.ValueKind == JsonValueKind.Null)
        {
            return ReleaseSettings.Default;
        }

        if (release.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new RuleError(FileName, null, "release: expected an object with minPullRequests, minPrecision, noisyPrecision and rules"));
            return ReleaseSettings.Default;
        }

        var global = ReadThreshold(release, "release", ReleaseSettings.Default.Global, errors);
        var noisy = ReleaseSettings.Default.NoisyPrecision;
        if (release.TryGetProperty("noisyPrecision", out var n))
        {
            if (n.ValueKind == JsonValueKind.Number && n.TryGetDouble(out var value) && value is >= 0 and <= 1)
            {
                noisy = value;
            }
            else
            {
                errors.Add(new RuleError(FileName, null, "release.noisyPrecision: expected a number from 0 to 1"));
            }
        }

        var rules = new Dictionary<string, ReleaseThreshold>(StringComparer.Ordinal);
        if (release.TryGetProperty("rules", out var perRule) && perRule.ValueKind == JsonValueKind.Object)
        {
            foreach (var rule in perRule.EnumerateObject())
            {
                rules[rule.Name] = rule.Value.ValueKind == JsonValueKind.Object
                    ? ReadThreshold(rule.Value, "release.rules." + rule.Name, global, errors)
                    : global;
            }
        }

        return new ReleaseSettings(global, noisy, rules);
    }

    private static ReleaseThreshold ReadThreshold(JsonElement json, string where, ReleaseThreshold fallback, ICollection<RuleError> errors)
    {
        var prs = fallback.MinPullRequests;
        if (json.TryGetProperty("minPullRequests", out var p))
        {
            if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var value) && value >= 1)
            {
                prs = value;
            }
            else
            {
                errors.Add(new RuleError(FileName, null, where + ".minPullRequests: expected a whole number of at least 1"));
            }
        }

        var precision = fallback.MinPrecision;
        if (json.TryGetProperty("minPrecision", out var q))
        {
            if (q.ValueKind == JsonValueKind.Number && q.TryGetDouble(out var value) && value is >= 0 and <= 1)
            {
                precision = value;
            }
            else
            {
                errors.Add(new RuleError(FileName, null, where + ".minPrecision: expected a number from 0 to 1"));
            }
        }

        return new ReleaseThreshold(prs, precision);
    }

    private static Definitions ReadDefinitions(JsonElement json, ICollection<RuleError> errors)
    {
        var levels = new Dictionary<string, Definition>(Definitions.BuiltIn.Levels, StringComparer.Ordinal);
        if (json.TryGetProperty("levels", out var levelList) && levelList.ValueKind == JsonValueKind.Array)
        {
            var withId = levelList.EnumerateArray()
                .Where(l => l.ValueKind == JsonValueKind.Object
                    && l.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                .Select(l => (Id: l.GetProperty("id").GetString()!.Trim(), Item: l));
            foreach (var (levelId, item) in withId)
            {
                if (ReadDefinition(item, $"levels[{levelId}]", errors) is { } definition)
                {
                    levels[levelId] = definition;
                }
            }
        }

        var severities = new Dictionary<string, Definition>(Definitions.BuiltIn.Severities, StringComparer.Ordinal);
        if (json.TryGetProperty("severities", out var severityList))
        {
            if (severityList.ValueKind != JsonValueKind.Array)
            {
                errors.Add(new RuleError(FileName, null, "severities: expected a list of { \"id\", \"definition\", \"examples\" }"));
            }
            else
            {
                foreach (var severity in severityList.EnumerateArray())
                {
                    var id = severity.ValueKind == JsonValueKind.Object && severity.TryGetProperty("id", out var i)
                        && i.ValueKind == JsonValueKind.String ? i.GetString()! : "";
                    if (!Definitions.BuiltIn.Severities.ContainsKey(id))
                    {
                        errors.Add(new RuleError(FileName, null, $"severities: unknown id '{id}' (expected critical, major, minor)"));
                    }
                    else if (ReadDefinition(severity, $"severities[{id}]", errors) is { } definition)
                    {
                        severities[id] = definition;
                    }
                }
            }
        }

        return new Definitions(levels, severities);
    }

    private static Definition? ReadDefinition(JsonElement item, string name, ICollection<RuleError> errors)
    {
        if (!item.TryGetProperty("definition", out var text))
        {
            return null;
        }

        if (text.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(text.GetString()))
        {
            errors.Add(new RuleError(FileName, null, $"{name}.definition: expected text"));
            return null;
        }

        var examples = new List<string>();
        if (item.TryGetProperty("examples", out var list))
        {
            if (list.ValueKind != JsonValueKind.Array || list.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String))
            {
                errors.Add(new RuleError(FileName, null, $"{name}.examples: expected a list of text"));
                return null;
            }

            examples.AddRange(list.EnumerateArray().Select(e => e.GetString()!));
        }

        return new Definition(text.GetString()!.Trim(), examples);
    }

    private static DiscoveryReviewer? ReadReviewer(JsonElement entry) => entry.ValueKind switch
    {
        JsonValueKind.String when !string.IsNullOrWhiteSpace(entry.GetString()) => new DiscoveryReviewer(entry.GetString()!.Trim(), entry.GetString()!.Trim()),
        JsonValueKind.Object when entry.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(id.GetString()) =>
            new DiscoveryReviewer(
                entry.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(name.GetString()) ? name.GetString()!.Trim() : id.GetString()!.Trim(),
                id.GetString()!.Trim()),
        _ => null,
    };

    private static ReportingSettings ReadReporting(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("reporting", out var reporting) || reporting.ValueKind == JsonValueKind.Null)
        {
            return ReportingSettings.Default;
        }

        const string expected = "reporting.teams: expected a list of { \"name\": \"Weighing\", \"paths\": [\"src/Weighing/\"] }";
        if (reporting.ValueKind != JsonValueKind.Object
            || (reporting.TryGetProperty("teams", out var teams) && teams.ValueKind != JsonValueKind.Array))
        {
            errors.Add(new RuleError(FileName, null, expected));
            return ReportingSettings.Default;
        }

        var list = new List<ReportTeam>();
        if (reporting.TryGetProperty("teams", out teams))
        {
            foreach (var entry in teams.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object
                    || !entry.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(name.GetString())
                    || !entry.TryGetProperty("paths", out var paths) || paths.ValueKind != JsonValueKind.Array
                    || paths.EnumerateArray().Any(p => p.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(p.GetString())))
                {
                    errors.Add(new RuleError(FileName, null, expected));
                    return ReportingSettings.Default;
                }

                list.Add(new ReportTeam(name.GetString()!.Trim(), [.. paths.EnumerateArray().Select(p => ReportTeam.Normalize(p.GetString()!))]));
            }
        }

        if (list.GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            errors.Add(new RuleError(FileName, null, $"reporting.teams: the name '{twice.Key}' is used twice"));
            return ReportingSettings.Default;
        }

        return new ReportingSettings(list);
    }

    private static DiscoverySettings ReadDiscovery(JsonElement json, ICollection<RuleError> errors)
    {
        if (!json.TryGetProperty("discovery", out var discovery) || discovery.ValueKind == JsonValueKind.Null)
        {
            return DiscoverySettings.Default;
        }

        if (discovery.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new RuleError(FileName, null, "discovery: expected an object with reviewers, minComments and minPullRequests"));
            return DiscoverySettings.Default;
        }

        var reviewers = new List<DiscoveryReviewer>();
        if (discovery.TryGetProperty("reviewers", out var list))
        {
            if (list.ValueKind != JsonValueKind.Array)
            {
                errors.Add(new RuleError(FileName, null, "discovery.reviewers: expected a list of { \"name\", \"id\" }"));
            }
            else
            {
                foreach (var reviewer in list.EnumerateArray().Select(ReadReviewer))
                {
                    if (reviewer is null)
                    {
                        errors.Add(new RuleError(FileName, null, "discovery.reviewers: every entry needs an id, e.g. { \"name\": \"Ada Example\", \"id\": \"ada@example.local\" }"));
                        continue;
                    }

                    if (!reviewers.Exists(r => r.Id.Equals(reviewer.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        reviewers.Add(reviewer);
                    }
                }
            }
        }

        return new DiscoverySettings(
            reviewers,
            Whole(discovery, "minComments", DiscoverySettings.Default.MinComments, errors),
            Whole(discovery, "minPullRequests", DiscoverySettings.Default.MinPullRequests, errors));
    }

    private static int Whole(JsonElement section, string name, int fallback, ICollection<RuleError> errors)
    {
        if (!section.TryGetProperty(name, out var value))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number >= 1)
        {
            return number;
        }

        errors.Add(new RuleError(FileName, null, $"discovery.{name}: expected a whole number of at least 1"));
        return fallback;
    }

    private static int Minimum(JsonElement gym, string name, ICollection<RuleError> errors)
    {
        if (!gym.TryGetProperty(name, out var value))
        {
            return 1;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number >= 1)
        {
            return number;
        }

        errors.Add(new RuleError(FileName, null, $"gym.{name}: expected a whole number of at least 1"));
        return 1;
    }

    private static string FirstSentence(string message)
    {
        var end = message.IndexOf(". ", StringComparison.Ordinal);
        return end < 0 ? message : message[..(end + 1)];
    }
}

/// <summary>Gym settings of a rule repository: minimum cases per rule and the models to compare.</summary>
public sealed record GymSettings(int MinBadCases, int MinGoodCases, IReadOnlyList<string> Models)
{
    public static GymSettings Default { get; } = new(1, 1, []);
}

/// <summary>What a level or severity means, with examples, for consistent classification.</summary>
public sealed record Definition(string Text, IReadOnlyList<string> Examples);

/// <summary>Definitions per level id and per severity (critical, major, minor).</summary>
public sealed record Definitions(IReadOnlyDictionary<string, Definition> Levels, IReadOnlyDictionary<string, Definition> Severities)
{
    /// <summary>Used where <c>yaar.json</c> gives no definition.</summary>
    public static Definitions BuiltIn { get; } = new(
        new Dictionary<string, Definition>(StringComparer.Ordinal)
        {
            ["L1"] = new("Mechanical: a local, syntactic check a linter could almost do.", ["Unused using directive.", "Missing null check on a public argument."]),
            ["L2"] = new("Convention: an agreed team convention that needs some context.", ["Every caught exception is logged.", "Logging goes through the agreed facade."]),
            ["L3"] = new("Design: a design principle across classes or layers.", ["Fields that own disposable objects are disposed.", "No direct database access from the UI layer."]),
            ["L4"] = new("Systemic: architecture across components or services.", ["Public summaries are kept current with the architecture.", "No new dependency between product lines."]),
        },
        new Dictionary<string, Definition>(StringComparer.Ordinal)
        {
            ["critical"] = new("Causes data loss, a security issue or an outage when merged.", ["Secret in source code.", "Unvalidated input in a query."]),
            ["major"] = new("Likely causes a defect or hides one; must be fixed before merge.", ["Swallowed exception.", "Leaked disposable resource."]),
            ["minor"] = new("Maintainability or consistency; fix when convenient.", ["Naming outside the guideline.", "Outdated documentation link."]),
        });

    public Definition Level(string id) => Levels.GetValueOrDefault(id) ?? new Definition("(no definition)", []);

    public Definition Severity(string id) => Severities.GetValueOrDefault(id) ?? new Definition("(no definition)", []);
}

/// <summary>Wiki pages of the rules (change add-rule-wiki, decision 45): generated into <paramref name="Folder"/> of the
/// rule repository, which is published as a code wiki. <paramref name="PageUrl"/> is the address of a rule's page with
/// <c>{id}</c> and optionally <c>{category}</c>; null means review comments carry no link.
/// <paramref name="HyphensAsSpaces"/>: the wiki shows the file <c>DEMO-001.md</c> as page "DEMO 001" (Azure DevOps reads a
/// hyphen in a file name as a space), so the address has the spaces.</summary>
public sealed record WikiSettings(string Folder, string? PageUrl, bool HyphensAsSpaces = false)
{
    public static WikiSettings Default { get; } = new("wiki", null);

    /// <summary>The page address of a rule, or null without <see cref="PageUrl"/>.</summary>
    public string? UrlOf(Rule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return PageUrl?.Replace("{category}", Part(rule.Category), StringComparison.Ordinal)
            .Replace("{id}", Part(rule.Id), StringComparison.Ordinal);
    }

    private string Part(string name) => Uri.EscapeDataString(HyphensAsSpaces ? name.Replace('-', ' ') : name);
}

/// <summary>A team in the reports: the paths of the code it owns ("src/Weighing/"); a file belongs to the team with the
/// longest matching path (change add-report-grouping).</summary>
public sealed record ReportTeam(string Name, IReadOnlyList<string> Paths)
{
    /// <summary>"\\src\\Weighing" → "src/Weighing/".</summary>
    public static string Normalize(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var trimmed = path.Trim().Replace('\\', '/').TrimStart('/');
        return trimmed.Length == 0 || trimmed.EndsWith('/') ? trimmed : trimmed + "/";
    }
}

/// <summary>Settings of the reports: the teams; without teams the reports group by path only.</summary>
public sealed record ReportingSettings(IReadOnlyList<ReportTeam> Teams)
{
    public static ReportingSettings Default { get; } = new([]);

    /// <summary>The team owning <paramref name="file"/> (longest matching path), or null.</summary>
    public string? TeamOf(string? file)
    {
        if (file is null)
        {
            return null;
        }

        var path = file.Replace('\\', '/').TrimStart('/');
        return Teams
            .SelectMany(t => t.Paths.Select(p => (t.Name, Path: p)))
            .Where(t => t.Path.Length > 0 && path.StartsWith(t.Path, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => t.Path.Length)
            .Select(t => t.Name)
            .FirstOrDefault();
    }
}

/// <summary>A person whose review comments rule discovery reads: display name and identity (unique name) from Azure DevOps.</summary>
public sealed record DiscoveryReviewer(string Name, string Id);

/// <summary>Rule discovery (decision 66): the people whose review comments are read, and the least comments and pull
/// requests a candidate needs.</summary>
public sealed record DiscoverySettings(IReadOnlyList<DiscoveryReviewer> Reviewers, int MinComments, int MinPullRequests)
{
    public static DiscoverySettings Default { get; } = new([], 3, 2);
}

/// <summary>Usage statistics of the rule repository (change add-rule-usage-stats): reviews record which rules applied;
/// marks in <c>yaar stats show</c> start at <paramref name="MinReviews"/> reviews.</summary>
public sealed record StatsSettings(bool Enabled, int MinReviews)
{
    public static StatsSettings Default { get; } = new(true, 20);
}

/// <summary>Decisions on findings (change add-shared-triage): <paramref name="Shared"/> stores them for the team on the
/// branch <c>yaar-stats</c>; a shared decision matches a finding at most <paramref name="LineTolerance"/> lines away.</summary>
public sealed record TriageSettings(bool Shared, int LineTolerance)
{
    public static TriageSettings Default { get; } = new(true, 3);
}

/// <summary>Findings with one cause as one entry, one decision and one comment (change add-finding-groups): <paramref name="Model"/> is
/// asked once per pull request, null takes the default model.</summary>
public sealed record GroupingSettings(bool Enabled, string? Model)
{
    public static GroupingSettings Default { get; } = new(true, null);
}

/// <summary>When an observe rule is "ready for released": checked on at least <paramref name="MinPullRequests"/> pull
/// requests and a precision of at least <paramref name="MinPrecision"/> from the triage decisions.</summary>
public sealed record ReleaseThreshold(int MinPullRequests, double MinPrecision);

/// <summary>Thresholds in <c>yaar.json</c> under <c>release</c> (change add-manager-reporting): global, per rule, and the
/// precision below which a rule is marked "noisy". A hint only: releasing stays a decision of the user.</summary>
public sealed record ReleaseSettings(ReleaseThreshold Global, double NoisyPrecision, IReadOnlyDictionary<string, ReleaseThreshold> Rules)
{
    public static ReleaseSettings Default { get; } = new(new ReleaseThreshold(10, 0.8), 0.7, new Dictionary<string, ReleaseThreshold>());

    public ReleaseThreshold For(string ruleId) => Rules.TryGetValue(ruleId, out var threshold) ? threshold : Global;
}
