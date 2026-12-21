using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Yaar.Application;

/// <summary>What an entry of the settings export is about.</summary>
public enum TransferKind
{
    Project,
    ModelSource,
    ApiKey,
    Prices,
    Automation,
    ReviewFilters,
    ReviewerGroups,
    Posting,
    SharedResults,
}

/// <summary>An entry of the file compared with this computer.</summary>
public enum TransferState
{
    New,
    Changed,
    Same,
}

/// <summary>One line of the preview before an import. <paramref name="Blocked"/> says why the entry cannot be imported
/// here; <paramref name="NeedsFolder"/>: the project has no rule repository, so the user names the folder.</summary>
public sealed record TransferEntry(
    TransferKind Kind, string Name, TransferState State, string Old, string New, string? Blocked = null, bool NeedsFolder = false)
{
    /// <summary>Identifies the entry in the choice of the user.</summary>
    public string Key => Kind == TransferKind.Project ? "Project " + Name : Name;

    /// <summary>New entries are chosen at first, changed ones only by the user (design D7).</summary>
    public bool ChosenAtFirst => State == TransferState.New && Blocked is null;
}

/// <summary>A project in the export: without its folder on the exporting computer.</summary>
public sealed record TransferProject(string Name, string Repository, string? Branch, string? RulesRepository, string? RulesBranch);

/// <summary>The model source in the export: address and switches, never the key.</summary>
public sealed record TransferSource(string? BaseUrl, int Choice, string KeyVariable);

/// <summary>The YAAR server of a project (change add-review-results-sync); the results key only with "Include keys".</summary>
public sealed record TransferResultsServer(string Project, string Address, string ServerProject, string? Fingerprint, string? Key);

/// <summary>Posting in the export: without the last posts.</summary>
public sealed record TransferPosting(PostingRule Default, IReadOnlyDictionary<string, PostingRule> Authors);

/// <summary>The content of a settings file: records of its own, so changes to the settings do not break old files
/// (design D2). Only what stands here travels (design D6).</summary>
public sealed record TransferContent
{
    public IReadOnlyList<TransferProject> Projects { get; init; } = [];

    public TransferSource? Source { get; init; }

    public JsonObject? Prices { get; init; }

    public JsonObject? Automation { get; init; }

    public JsonObject? ReviewFilters { get; init; }

    public JsonObject? ReviewerGroups { get; init; }

    public TransferPosting? Posting { get; init; }

    public string? ApiKey { get; init; }

    /// <summary>YAAR servers of the projects; their keys only with "Include keys" (change add-review-results-sync).</summary>
    public IReadOnlyList<TransferResultsServer> ResultsServers { get; init; } = [];

    /// <summary>The file holds a key: the API key or a results key. Then it has a password and expires after 24 hours.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasKeys => ApiKey is not null || ResultsServers.Any(s => s.Key is not null);

    internal static JsonSerializerOptions Json { get; } = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = 16,
    };
}

/// <summary>The settings of the manager (<c>manager.json</c>) that travel, by property name. The file belongs to the
/// manager; here it is read and merged as JSON, so manager and command line export the same (design D9). A test of the
/// manager holds every property of its settings against these lists.</summary>
public static partial class TransferredManagerSettings
{
    public const string FileName = "manager.json";
    public const string Automation = "Automation";
    public const string ReviewFilters = "ReviewFilters";
    public const string ReviewerGroups = "CoverageGroups";

    /// <summary>Properties of <c>manager.json</c> in the export.</summary>
    public static readonly IReadOnlyList<string> Travelling = [Automation, ReviewFilters, ReviewerGroups];

    /// <summary>Properties of <c>manager.json</c> that stay on the computer: pages, checks, sign-in, OpenCode.</summary>
    public static readonly IReadOnlyList<string> Staying =
    [
        "LastProject", "LastWorkPage", "LastReportingPage", "LastReviewPage", "LastTrainPage", "LastModelCheck", "CopilotSignedIn",
        "OpenCodePath", "OpenCodeWay", "OpenCodeVariables",
    ];

    /// <summary>Switches that start reviews by themselves; they arrive off (design D7).</summary>
    public static readonly IReadOnlyList<string> ArrivingOff = ["Scheduled", "Polling"];

    /// <summary>The value of an automation property when it may travel, else null: unknown names and values out of range
    /// are dropped.</summary>
    public static JsonNode? AutomationValue(string name, JsonNode? value) => name switch
    {
        "Scheduled" or "Polling" => JsonValue.Create(false),
        "ReleasedOnly" or "SkipUnchanged" or "CollectStats" or "NotifySevere" or "NotifyWaiting" =>
            value is JsonValue b && b.TryGetValue<bool>(out var on) ? JsonValue.Create(on) : null,
        "PollMinutes" => Number(value, 1, 1440),
        "Parallel" => Number(value, 1, 16),
        "Budget" => value is JsonValue d && d.TryGetValue<decimal>(out var budget) && budget is >= 0 and <= 10_000 ? JsonValue.Create(budget) : null,
        "Times" or "StatsTime" => value is JsonValue s && s.TryGetValue<string>(out var text) && TimeList().IsMatch(text) ? JsonValue.Create(text) : null,
        _ => null,
    };

    private static JsonValue? Number(JsonNode? value, int min, int max) =>
        value is JsonValue v && v.TryGetValue<int>(out var number) && number >= min && number <= max ? JsonValue.Create(number) : null;

    [GeneratedRegex(@"^[0-9:,; ]{0,200}$")]
    private static partial Regex TimeList();
}

/// <summary>Checks of values from a file that somebody else may have made.</summary>
internal static partial class TransferChecks
{
    private static readonly string[] _reserved =
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(1, 9).SelectMany(i => new[] { "COM" + i.ToString(CultureInfo.InvariantCulture), "LPT" + i.ToString(CultureInfo.InvariantCulture) })];

    /// <summary>The name of a project becomes a folder name: one path segment, valid on Windows too.</summary>
    public static bool IsFolderName(string name) =>
        name.Length is > 0 and <= 100 && name.Trim() == name && !name.EndsWith('.') && name is not ("." or "..")
        && !name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c, StringComparison.Ordinal))
        && !_reserved.Contains(name.Split('.')[0], StringComparer.OrdinalIgnoreCase);

    /// <summary>A URL with a password or token in it; a user name alone is normal for ssh.</summary>
    public static bool HasCredentials(string? url) =>
        url is not null && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.UserInfo.Length > 0
        && !(uri.Scheme == Uri.UriSchemeSsh && !uri.UserInfo.Contains(':', StringComparison.Ordinal));

    /// <summary>An address git may clone: http, https, ssh or a folder of this computer, never another program or a
    /// network share.</summary>
    public static bool IsGitUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
            ? uri.Scheme is "http" or "https" or "ssh" || (uri.IsFile && !uri.IsUnc && url.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            : ScpAddress().IsMatch(url);

    /// <summary>The endpoint in its stored form, or null when it is no web address or holds credentials.</summary>
    public static string? Endpoint(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0
            ? Yaar.Core.Models.ModelSettings.Normalize(uri)
            : null;

    /// <summary>A name of an environment variable, as <see cref="SetupService.SetKeyVariable"/> accepts it.</summary>
    public static bool IsVariable(string? name) =>
        name is { Length: > 0 and <= 100 } && !char.IsAsciiDigit(name[0]) && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    public static bool IsBranch(string? branch) => branch is null || (branch.Length is > 0 and <= 250 && !branch.StartsWith('-') && !branch.Any(char.IsWhiteSpace));

    /// <summary>The first problem of a project from a file, or null.</summary>
    public static string? Problem(TransferProject project)
    {
        if (!IsFolderName(project.Name ?? ""))
        {
            return "the name cannot be used as a folder name";
        }

        try
        {
            _ = Yaar.Core.Review.AzureDevOpsRepo.Parse(project.Repository ?? "");
        }
        catch (ArgumentException)
        {
            return "the code repository is no Azure DevOps address";
        }

        if (project.RulesRepository is { } rules && (HasCredentials(rules) || !IsGitUrl(rules)))
        {
            return "the rule repository is no address YAAR clones from";
        }

        return IsBranch(project.Branch) && IsBranch(project.RulesBranch) ? null : "a branch name is not valid";
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]+@[A-Za-z0-9.-]+:[A-Za-z0-9._~/-]+$")]
    private static partial Regex ScpAddress();
}
