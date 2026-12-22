using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Yaar.Core.Review;

namespace Yaar.Core.Stats;

/// <summary>One rule of a usage record: outcome, number of findings, model, tokens, cost. No text, no files.</summary>
/// <param name="Status">Status of the rule when it ran (<c>draft</c>, <c>observe</c>, <c>released</c>); null in records
/// written before change fix-costs-count-every-call, which take the current status.</param>
/// <param name="Seconds">Time of the rule's call (change add-performance-reporting); null before and for rules not asked.</param>
public sealed record UsageEntry(
    string Id, RuleOutcome Outcome, int Findings, string? Model, long InputTokens, long OutputTokens, decimal? CostUsd,
    string? Status = null, double? Seconds = null);

/// <summary>What one review over several rules did per rule (change add-rule-usage-stats, design D1). Holds ids,
/// commits and counts only: no code, no finding text, no file names, no names of people.</summary>
/// <param name="Origin"><c>local</c> or <c>pipeline</c>.</param>
/// <param name="Yaar">Version of YAAR that wrote the record.</param>
/// <param name="Kind"><see cref="ReviewKind"/> for the usage statistics; <see cref="RuleTestKind"/> (single-rule run) and
/// <see cref="CostOnlyKind"/> (statistics switched off) count for the cost only (change fix-costs-count-every-call).</param>
public sealed record UsageRecord(
    string Id, DateTimeOffset Time, string Origin, string Yaar, string RulesRepository, string? RulesCommit,
    string Repository, int PullRequest, string SourceCommit, IReadOnlyList<UsageEntry> Rules, string Kind = UsageRecord.ReviewKind)
{
    /// <summary>Time of the whole review (change add-performance-reporting); null in records written before.</summary>
    public double? Seconds { get; init; }

    /// <summary>The model calls that grouped the findings (change add-finding-groups); null without one. It costs money, but it is no
    /// rule: the statistics of the rules leave it out.</summary>
    public UsageEntry? Grouping { get; init; }

    /// <summary>Name of <see cref="Grouping"/> in the costs.</summary>
    public const string GroupingId = "Grouping";

    public const string ReviewKind = "review";

    public const string RuleTestKind = "rule-test";

    public const string CostOnlyKind = "cost-only";

    /// <summary>Prefix of <see cref="RulesRepository"/> for a rule folder without remote: the record stays on this computer.</summary>
    public const string LocalPrefix = "local:";

    /// <summary>True for records the usage statistics count; the others count for the cost only.</summary>
    [JsonIgnore]
    public bool CountsForUsage => string.IsNullOrEmpty(Kind) || Kind == ReviewKind;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower) },
    };

    /// <summary>The record of a review; <paramref name="rulesRepository"/> is the rule repository's remote URL (or
    /// <see cref="LocalPrefix"/> and the rule folder). <paramref name="status"/> gives the status of a rule at run time;
    /// a <see cref="CostOnlyKind"/> record keeps models, tokens and cost but no outcome or findings.</summary>
    public static UsageRecord From(ReviewResult review, string rulesRepository, bool pipeline, string version, DateTimeOffset time,
        string kind = ReviewKind, Func<string, string?>? status = null, GroupingRun? grouping = null)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentException.ThrowIfNullOrWhiteSpace(rulesRepository);
        var costOnly = kind == CostOnlyKind;
        var entries = (review.Runs ?? [])
            .Select(r => new UsageEntry(r.RuleId,
                costOnly && r.Outcome != RuleOutcome.NotApplicable ? RuleOutcome.Checked : r.Outcome,
                costOnly ? 0 : r.Findings, r.Model, r.InputTokens, r.OutputTokens, r.CostUsd, status?.Invoke(r.RuleId), r.Seconds))
            .ToList();
        return new UsageRecord(Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture), time.ToUniversalTime(),
            pipeline ? "pipeline" : "local", version, rulesRepository, review.RulesCommit, review.RepositoryUrl, review.PullRequest,
            review.SourceCommit, entries, kind)
        {
            Seconds = review.Seconds,
            // Status released: the cost belongs to every review, not to the rules in observe.
            Grouping = grouping is { Calls: > 0 }
                ? new UsageEntry(GroupingId, RuleOutcome.Checked, 0, grouping.Model, grouping.InputTokens, grouping.OutputTokens, grouping.CostUsd, "released")
                : null,
        };
    }

    /// <summary>Path of the record on the branch <c>yaar-stats</c>: <c>records/yyyy/MM/&lt;time&gt;-&lt;id&gt;.json</c>
    /// (design D3).</summary>
    public string BranchPath => string.Create(CultureInfo.InvariantCulture,
        $"records/{Time.UtcDateTime:yyyy}/{Time.UtcDateTime:MM}/{Time.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}-{Id}.json");

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>Reads a record; throws <see cref="InvalidOperationException"/> for a file that is not a record.</summary>
    public static UsageRecord Parse(string json, string source)
    {
        try
        {
            var record = JsonSerializer.Deserialize<UsageRecord>(json, Options);
            return record is { Id.Length: > 0, Rules: not null, RulesRepository.Length: > 0 }
                ? record
                : throw new JsonException("missing id, rulesRepository or rules");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"{source}: not a usage record ({ex.Message})", ex);
        }
    }
}

/// <summary>The local outbox of usage records, below the YAAR data folder (design D2).</summary>
public sealed class UsageOutbox(string folder)
{
    public const string EnvironmentVariable = "YAAR_STATS";

    /// <summary>Option, else <c>YAAR_STATS</c>, else <c>&lt;LocalApplicationData&gt;/yaar/stats</c>.</summary>
    public static string ResolveFolder(string? option, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return !string.IsNullOrWhiteSpace(option) ? option
            : environment(EnvironmentVariable) is { Length: > 0 } fromEnvironment ? fromEnvironment
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yaar", "stats");
    }

    /// <summary>The folder of the YAAR statistics (outbox and the clones of the rule repositories).</summary>
    public string Folder => folder;

    private string Outbox => Path.Join(folder, "outbox");

    /// <summary>Writes the record; returns its file.</summary>
    public string Write(UsageRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        Directory.CreateDirectory(Outbox);
        var file = Path.Join(Outbox, record.Id + ".json");
        var temporary = file + ".tmp";
        File.WriteAllText(temporary, record.ToJson());
        File.Move(temporary, file, overwrite: true);
        return file;
    }

    /// <summary>Records waiting to be collected, oldest first; unreadable files are reported in
    /// <paramref name="problems"/> and left alone.</summary>
    public IReadOnlyList<(string File, UsageRecord Record)> Pending(ICollection<string>? problems = null)
    {
        if (!Directory.Exists(Outbox))
        {
            return [];
        }

        var pending = new List<(string File, UsageRecord Record)>();
        foreach (var file in Directory.EnumerateFiles(Outbox, "*.json").Order(StringComparer.Ordinal))
        {
            try
            {
                pending.Add((file, UsageRecord.Parse(File.ReadAllText(file), file)));
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                problems?.Add(ex.Message);
            }
        }

        return pending.OrderBy(p => p.Record.Time).ThenBy(p => p.Record.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Removes a collected record from the outbox.</summary>
    public static void Remove(string file) => File.Delete(file);
}
