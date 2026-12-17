using System.Text.Json;

namespace Yade.Core;

/// <summary>A review level, e.g. <c>L2</c> Convention.</summary>
public sealed record RuleLevel(string Id, string Label);

/// <summary>Settings of a rule repository, file <c>yade.json</c> in its root (design D6).</summary>
/// <param name="Levels">Allowed values of <c>level</c>.</param>
/// <param name="DefaultModel">Model for rules without <c>model</c>; none means such a rule is an error.</param>
public sealed record YadeConfig(IReadOnlyList<RuleLevel> Levels, string? DefaultModel)
{
    public const string FileName = "yade.json";

    /// <summary>Gym settings, key <c>gym</c> (change add-gym-measure, design D1).</summary>
    public GymSettings Gym { get; init; } = GymSettings.Default;

    /// <summary>Used when the root has no <c>yade.json</c>: levels L1 to L4, no default model.</summary>
    public static YadeConfig Default { get; } = new(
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

    /// <summary>Reads <c>yade.json</c> from <paramref name="root"/>. Problems are added to <paramref name="errors"/>;
    /// a value with a problem keeps its default.</summary>
    public static YadeConfig Load(string root, ICollection<RuleError> errors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentNullException.ThrowIfNull(errors);

        var file = Path.Join(root, FileName);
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

            return new YadeConfig(ReadLevels(json, errors) ?? Default.Levels, ReadDefaultModel(json, errors))
            {
                Gym = ReadGym(json, errors),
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
