using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;


namespace Yaar.Application;

/// <summary>A version by SemVer 2.0 (change add-web-update-notice, D2): <c>major.minor.patch</c>, an optional prerelease part
/// after "-", build metadata after "+" ignored. Precedence: numbers first; a version with a prerelease part comes before the
/// same version without; prerelease identifiers compare one by one, numeric ones as numbers and before alphanumeric ones.</summary>
public sealed class SemanticVersion
{
    private readonly string[] _pre;

    private SemanticVersion(long major, long minor, long patch, string[] pre)
    {
        Major = major;
        Minor = minor;
        Patch = patch;
        _pre = pre;
    }

    public long Major { get; }

    public long Minor { get; }

    public long Patch { get; }

    public bool IsPrerelease => _pre.Length > 0;

    public static SemanticVersion? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V'))
        {
            value = value[1..];
        }

        value = value.Split('+')[0];
        var dash = value.IndexOf('-', StringComparison.Ordinal);
        var core = dash < 0 ? value : value[..dash];
        var pre = dash < 0 ? [] : value[(dash + 1)..].Split('.');
        var parts = core.Split('.');
        if (parts.Length != 3 || pre.Any(p => p.Length == 0)
            || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor)
            || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var patch))
        {
            return null;
        }

        return new SemanticVersion(major, minor, patch, pre);
    }

    public int ComparePrecedence(SemanticVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        var core = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        if (core != 0)
        {
            return core;
        }

        if (_pre.Length == 0 || other._pre.Length == 0)
        {
            return other._pre.Length.CompareTo(_pre.Length);
        }

        for (var i = 0; i < Math.Min(_pre.Length, other._pre.Length); i++)
        {
            var result = CompareIdentifier(_pre[i], other._pre[i]);
            if (result != 0)
            {
                return result;
            }
        }

        return _pre.Length.CompareTo(other._pre.Length);
    }

    /// <summary>One prerelease identifier. "rc13" is alphanumeric for SemVer and would come before "rc9"; YAAR tags its candidates
    /// so, so a trailing number after the same letters is compared as a number (<c>rc9</c> &lt; <c>rc13</c>).</summary>
    private static int CompareIdentifier(string a, string b)
    {
        var aNumber = long.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out var x);
        var bNumber = long.TryParse(b, NumberStyles.None, CultureInfo.InvariantCulture, out var y);
        if (aNumber && bNumber)
        {
            return x.CompareTo(y);
        }

        if (aNumber != bNumber)
        {
            return aNumber ? -1 : 1;
        }

        var (aText, aTail) = Split(a);
        var (bText, bTail) = Split(b);
        if (aTail is not null && bTail is not null && string.Equals(aText, bText, StringComparison.Ordinal))
        {
            return aTail.Value.CompareTo(bTail.Value);
        }

        return string.CompareOrdinal(a, b);
    }

    private static (string Text, long? Number) Split(string identifier)
    {
        var end = identifier.Length;
        while (end > 0 && char.IsAsciiDigit(identifier[end - 1]))
        {
            end--;
        }

        return end < identifier.Length && end > 0
            && long.TryParse(identifier[end..], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? (identifier[..end], number)
            : (identifier, null);
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}") + (_pre.Length == 0 ? "" : "-" + string.Join('.', _pre));
}

/// <summary>A release of YAAR that carries YAAR Web.</summary>
public sealed record ReleaseInfo(string Version, string Tag, DateTimeOffset? Published, string Notes);

/// <summary>What the last check found (change add-web-update-notice, D1): kept in memory and in <c>/data/update.json</c>.</summary>
public sealed record UpdateState(DateTimeOffset? Checked, bool Failed, ReleaseInfo? Newest);

/// <summary>Which release counts (D2): the newest that is not a draft, carries <c>yaar-web-&lt;version&gt;-compose.yml</c> and is a
/// prerelease only when the running version is one.</summary>
public static class UpdateCheck
{
    /// <summary>The page with all releases, for "see the releases".</summary>
    public const string ReleasesPage = "https://github.com/trosinde/yaar/releases";

    /// <summary>Address of the repository in the GitHub REST API; <c>YAAR_UPDATE_REPOSITORY</c> overrides it for tests.</summary>
    public const string Repository = "https://api.github.com/repos/trosinde/yaar";

    public const string RepositoryVariable = "YAAR_UPDATE_REPOSITORY";

    public const string SwitchVariable = "YAAR_UPDATE_CHECK";

    /// <summary>The newest release newer than <paramref name="running"/>, or null.</summary>
    public static ReleaseInfo? Newest(IEnumerable<GitHubRelease> releases, string running)
    {
        ArgumentNullException.ThrowIfNull(releases);
        var current = SemanticVersion.Parse(running);
        if (current is null)
        {
            return null;
        }

        return releases
            .Where(r => !r.Draft)
            .Select(r => (Release: r, Version: SemanticVersion.Parse(r.Tag)))
            .Where(r => r.Version is not null && (current.IsPrerelease || !r.Version.IsPrerelease))
            .Where(r => r.Release.Assets.Any(a => a.Name == $"yaar-web-{r.Version}-compose.yml"))
            .Where(r => r.Version!.ComparePrecedence(current) > 0)
            .OrderByDescending(r => r.Version, Comparer<SemanticVersion?>.Create((a, b) => a!.ComparePrecedence(b)))
            .Select(r => new ReleaseInfo(r.Version!.ToString(), r.Release.Tag, r.Release.Published, r.Release.Notes ?? ReleasesPage))
            .FirstOrDefault();
    }

    /// <summary>Whether <paramref name="release"/> is still newer than the running version; after an update it is not.</summary>
    public static bool IsNewer(ReleaseInfo? release, string running) =>
        release is not null && SemanticVersion.Parse(release.Version) is { } version && SemanticVersion.Parse(running) is { } current
        && version.ComparePrecedence(current) > 0;

    public static IReadOnlyList<GitHubRelease> ParseReleases(string json) =>
        JsonSerializer.Deserialize<List<GitHubRelease>>(json) ?? [];
}

/// <summary>The part of a release in the GitHub REST API that the check reads.</summary>
public sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")]
    public string Tag { get; set; } = "";

    [JsonPropertyName("draft")]
    public bool Draft { get; set; }

    [JsonPropertyName("published_at")]
    public DateTimeOffset? Published { get; set; }

    [JsonPropertyName("html_url")]
    public string? Notes { get; set; }

    [JsonPropertyName("assets")]
    public List<GitHubAsset> Assets { get; set; } = [];
}

public sealed class GitHubAsset
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";
}

/// <summary>Asks the GitHub REST API for the releases of YAAR and keeps what it found in a file (change add-web-update-notice, D1):
/// unauthenticated, 10 seconds at most. A failed check keeps the last result and only marks "could not check".</summary>
public sealed class ReleaseCheckService : IDisposable
{
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };
    private readonly HttpClient _http;
    private readonly string _file;
    private readonly Uri _releases;
    private readonly TimeProvider _time;
    private readonly object _gate = new();

    /// <summary>Asks the releases of the repository and keeps the last result in a file.</summary>
    /// <param name="repository">Address of the repository in the REST API, <see cref="UpdateCheck.Repository"/> or a fake.</param>
    /// <param name="stateFile">Where the last result is kept, so it survives a restart.</param>
    public ReleaseCheckService(string repository, string stateFile, TimeProvider time, HttpMessageHandler? handler = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateFile);
        _releases = new Uri(repository.TrimEnd('/') + "/releases?per_page=100");
        _file = stateFile;
        _time = time;
        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _http.Timeout = TimeSpan.FromSeconds(10);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("YAAR-Web");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        State = Load(_file);
    }

    public UpdateState State { get; private set; }

    /// <summary>One check now for a server that runs <paramref name="running"/>; returns the new state.</summary>
    public async Task<UpdateState> CheckAsync(string running, CancellationToken cancel)
    {
        UpdateState state;
        try
        {
            var json = await _http.GetStringAsync(_releases, cancel).ConfigureAwait(false);
            state = new UpdateState(_time.GetUtcNow(), false, UpdateCheck.Newest(UpdateCheck.ParseReleases(json), running));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !cancel.IsCancellationRequested)
        {
            state = State with { Failed = true };
        }

        lock (_gate)
        {
            State = state;
            try
            {
                File.WriteAllText(_file, JsonSerializer.Serialize(state, _json));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The result stays in memory; the next check writes it again.
            }
        }

        return state;
    }

    private static UpdateState Load(string file)
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<UpdateState>(File.ReadAllText(file)) ?? Empty : Empty;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return Empty;
        }
    }

    private static UpdateState Empty => new(null, false, null);

    public void Dispose() => _http.Dispose();
}
