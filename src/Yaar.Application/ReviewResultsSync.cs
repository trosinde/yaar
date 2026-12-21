using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>The YAAR server of a project on this computer (change add-review-results-sync): address of YAAR Web, the project's
/// name there and the confirmed certificate fingerprint of a self-signed certificate. The results key is in the credential
/// store, never here.</summary>
public sealed record ResultsServer(string Address, string Project, string? Fingerprint = null);

/// <summary>What "Test connection" found.</summary>
/// <param name="Fingerprint">SHA-256 of the server's certificate, "AB:CD:…".</param>
/// <param name="NeedsConfirmation">The certificate is not trusted by the system and not the confirmed one: show the fingerprint
/// and ask.</param>
public sealed record ResultsProbe(bool Ok, int PullRequests, string? Fingerprint, bool NeedsConfirmation, string? Problem);

/// <summary>What a sync did; also kept as "Last sync".</summary>
public sealed record ResultsSyncResult(DateTimeOffset At, int Sent, int Fetched, int Waiting, string? Problem)
{
    /// <summary>"Last sync 14:02 · 1 sent · 3 fetched · 1 waiting", or the reason it failed.</summary>
    public string Text => Problem is { } problem
        ? string.Create(CultureInfo.InvariantCulture, $"Last sync {At.ToLocalTime():yyyy-MM-dd HH:mm} failed: {problem}")
        : string.Create(CultureInfo.InvariantCulture, $"Last sync {At.ToLocalTime():yyyy-MM-dd HH:mm} · {Sent} sent · {Fetched} fetched · {Waiting} waiting");
}

/// <summary>One pull request as the server answered an upload: new, newer (replaced), same, older or not possible.</summary>
public sealed record ShareAnswer(string Repository, int PullRequest, string State)
{
    /// <summary>"Shared." / "Replaced the review on the server." / "The server has a newer commit."</summary>
    public string Text => State switch
    {
        "new" => "Shared.",
        "newer" => "Replaced the review on the server.",
        "same" => "The server has this review already.",
        "older" => "The server has a newer commit; kept there as history.",
        _ => "The server did not take it: " + State,
    };
}

/// <summary>Where the review of a pull request is: only here (no server), waiting to be sent, on the server, or fetched from
/// a colleague.</summary>
public enum SharedState
{
    OnlyHere,
    Waiting,
    Shared,
    FromColleague,
}

/// <summary>Review results shared through YAAR Web (change add-review-results-sync, decision 125). The server is only the shared
/// store: the manager sends its own reviews and fetches new and newer ones of others; posting stays in the manager under the
/// person's own sign-in and decisions stay on <c>yaar-stats</c>. HTTPS only, the results key in the header; a certificate the
/// system does not trust is accepted only when its fingerprint was confirmed.</summary>
public sealed class ReviewResultsSync
{
    public const string FileName = "results-servers.json";

    /// <summary>Header of the key; the value is "Bearer &lt;key&gt;".</summary>
    public const string KeyPrefix = "yaar_rk_";

    private const int UploadBatch = 50;

    private static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };

    private readonly YaarEnvironment _environment;
    private readonly string _file;
    private readonly string _reviews;
    private readonly TimeProvider _time;

    /// <param name="projectsFile"><c>projects.json</c>; the server settings are kept next to it.</param>
    /// <param name="reviewsFolder">The saved reviews; the state of the last sync is kept below it.</param>
    public ReviewResultsSync(YaarEnvironment environment, string projectsFile, string reviewsFolder, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectsFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(reviewsFolder);
        _environment = environment;
        _file = Path.Join(Path.GetDirectoryName(Path.GetFullPath(projectsFile)) ?? ".", FileName);
        _reviews = reviewsFolder;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>The service of this user: <c>projects.json</c> and the reviews folder of the environment.</summary>
    public static ReviewResultsSync ForUser(YaarEnvironment environment, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return new ReviewResultsSync(environment, new ProjectService(environment).ProjectsFile(null),
            ReviewStore.ResolveFolder(null, environment.Variables), time);
    }

    /// <summary>Target of the results key of a project in the credential store.</summary>
    public static string KeyTarget(string project) => ProtectedKeyStore.Target("results/" + project);

    /// <summary>Why an address cannot be used; null when it can. Only https, no user or key in it.</summary>
    public static string? CheckAddress(string address)
    {
        if (!Uri.TryCreate(address?.Trim(), UriKind.Absolute, out var uri))
        {
            return "Type the address of YAAR Web, for example https://yaar.example.local:8443";
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return "Only https:// is allowed: the results hold code quotes.";
        }

        return uri.UserInfo.Length > 0 || uri.Query.Length > 0 ? "The address must not hold a user, a key or a query." : null;
    }

    /// <summary>The server set for <paramref name="project"/>; null when there is none.</summary>
    public ResultsServer? Server(string project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(project);
        return All().GetValueOrDefault(project);
    }

    /// <summary>Every project with a server, for the settings export.</summary>
    public IReadOnlyDictionary<string, ResultsServer> All()
    {
        if (!File.Exists(_file))
        {
            return new Dictionary<string, ResultsServer>(StringComparer.Ordinal);
        }

        try
        {
            var node = JsonNode.Parse(SharedFile.ReadText(_file))?["projects"] as JsonObject;
            var all = new Dictionary<string, ResultsServer>(StringComparer.Ordinal);
            foreach (var (name, value) in node ?? new JsonObject())
            {
                if (value is JsonObject entry && entry["address"]?.GetValue<string>() is { Length: > 0 } address
                    && entry["project"]?.GetValue<string>() is { Length: > 0 } there)
                {
                    all[name] = new ResultsServer(address, there, entry["fingerprint"]?.GetValue<string>());
                }
            }

            return all;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return new Dictionary<string, ResultsServer>(StringComparer.Ordinal);
        }
    }

    /// <summary>The results key is stored for the project.</summary>
    public bool HasKey(string project) => ReadKey(project) is { Length: > 0 };

    /// <summary>Saves the server of a project; null removes it and its key. <paramref name="key"/>: null keeps the stored key,
    /// a value replaces it.</summary>
    public void Configure(string project, ResultsServer? server, string? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(project);
        if (server is not null && CheckAddress(server.Address) is { } problem)
        {
            throw new ArgumentException(problem, nameof(server));
        }

        var all = new Dictionary<string, ResultsServer>(All(), StringComparer.Ordinal);
        if (server is null)
        {
            all.Remove(project);
            _environment.KeyStore?.Delete(KeyTarget(project));
        }
        else
        {
            all[project] = server with { Address = server.Address.Trim().TrimEnd('/'), Project = server.Project.Trim() };
            if (key is { Length: > 0 })
            {
                var store = _environment.KeyStore ?? throw new InvalidOperationException("This system has no credential store for the results key.");
                store.Write(KeyTarget(project), key.Trim());
            }
        }

        Write(all);
    }

    /// <summary>Remembers a fingerprint the person confirmed; from then on exactly this certificate is accepted.</summary>
    public void ConfirmFingerprint(string project, string fingerprint)
    {
        var server = Server(project) ?? throw new InvalidOperationException("No YAAR server is set for " + project + ".");
        Configure(project, server with { Fingerprint = fingerprint });
    }

    /// <summary>Asks the server for its list with the given values, without saving them ("Test connection"). Without
    /// <paramref name="key"/> the stored key of <paramref name="project"/> is used.</summary>
    public async Task<ResultsProbe> ProbeAsync(ResultsServer server, string? key, string? project = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (CheckAddress(server.Address) is { } problem)
        {
            return new ResultsProbe(false, 0, null, false, problem);
        }

        if (string.IsNullOrWhiteSpace(key) && project is not null)
        {
            key = ReadKey(project);
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            return new ResultsProbe(false, 0, null, false, "Paste the results key the project admin made on Admin › Settings of YAAR Web.");
        }

        var seen = new CertificateSeen(server.Fingerprint);
        try
        {
            using var http = _environment.CreateHttp(seen.Accept, TimeSpan.FromSeconds(30));
            var list = await ListAsync(http, server, key.Trim(), cancel).ConfigureAwait(false);
            return new ResultsProbe(true, list.Count, seen.Fingerprint, false, null);
        }
        catch (HttpRequestException) when (seen.Refused)
        {
            return new ResultsProbe(false, 0, seen.Fingerprint, true,
                "The certificate of the server is not trusted by Windows. Compare its fingerprint with the one on Admin › Certificate of YAAR Web and confirm it.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or JsonException)
        {
            return new ResultsProbe(false, 0, seen.Fingerprint, false, ex.Message);
        }
    }

    /// <summary>Where the latest review of a pull request is, from the state of the last sync.</summary>
    public SharedState StateOf(string project, ReviewResult review)
    {
        ArgumentNullException.ThrowIfNull(review);
        if (Server(project) is null)
        {
            return review.Imported is null ? SharedState.OnlyHere : SharedState.FromColleague;
        }

        if (review.Imported is not null)
        {
            return SharedState.FromColleague;
        }

        return State(project).Entries.Any(e => ReviewTransferService.SameRepository(e.Repository, review.RepositoryUrl)
            && e.PullRequest == review.PullRequest && e.SourceCommit.Equals(review.SourceCommit, StringComparison.OrdinalIgnoreCase))
            ? SharedState.Shared
            : SharedState.Waiting;
    }

    /// <summary>The last sync of the project; null before the first.</summary>
    public ResultsSyncResult? LastSync(string project) => State(project).Last;

    /// <summary>Sends the own reviews the server does not have and fetches new and newer ones of others, with the rules of the import
    /// (design D4). The result is kept as "Last sync"; a problem is part of it, never thrown.</summary>
    public async Task<ResultsSyncResult> SyncAsync(string project, IReadOnlyList<string> repositories, IProgress<string>? progress = null,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(repositories);
        var transfer = new ReviewTransferService(_reviews, _time);
        var sent = 0;
        var fetched = 0;
        var state = State(project);
        ResultsSyncResult result;
        try
        {
            var (server, key) = Connection(project);
            var seen = new CertificateSeen(server.Fingerprint);
            using var http = _environment.CreateHttp(seen.Accept, TimeSpan.FromMinutes(5));
            progress?.Report("Asking the YAAR server what it has …");
            var list = await Guard(seen, ListAsync(http, server, key, cancel)).ConfigureAwait(false);

            // Fetch: new and newer reviews of others.
            var local = transfer.Summary(repositories);
            var missing = list.Where(e => repositories.Any(r => ReviewTransferService.SameRepository(r, e.Repository))
                && local.FirstOrDefault(l => ReviewTransferService.SameRepository(l.Repository, e.Repository) && l.PullRequest == e.PullRequest) is var here
                && (here is null || (!here.SourceCommit.Equals(e.SourceCommit, StringComparison.OrdinalIgnoreCase) && e.Saved > here.Saved))).ToList();
            var folder = Path.Join(_reviews, "sync", "incoming");
            Directory.CreateDirectory(folder);
            for (var i = 0; i < missing.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                var entry = missing[i];
                progress?.Report(string.Create(CultureInfo.InvariantCulture, $"Fetching {i + 1} of {missing.Count} reviews …"));
                var file = Path.Join(folder, Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ReviewTransferService.Extension);
                try
                {
                    var bytes = await Guard(seen, DownloadAsync(http, server, key, entry, cancel)).ConfigureAwait(false);
                    await File.WriteAllBytesAsync(file, bytes, cancel).ConfigureAwait(false);
                    var plan = transfer.Open(file, repositories);
                    fetched += transfer.Import(plan, [.. plan.Rows.Where(r => r.ChosenAtFirst).Select(r => r.Key)]).PullRequests;
                }
                finally
                {
                    File.Delete(file);
                }
            }

            // Send: own reviews whose commit the server does not have.
            var own = transfer.Summary(repositories).Where(l => !l.Imported && !list.Any(e => Same(e, l))).ToList();
            foreach (var group in own.GroupBy(o => o.Repository, StringComparer.Ordinal))
            {
                foreach (var batch in group.Chunk(UploadBatch))
                {
                    cancel.ThrowIfCancellationRequested();
                    progress?.Report(string.Create(CultureInfo.InvariantCulture, $"Sending {sent + batch.Length} of {own.Count} reviews …"));
                    var bytes = transfer.ExportBytes(project, [group.Key], new ReviewExportOptions(PullRequests: [.. batch.Select(b => b.PullRequest)], OwnOnly: true));
                    var answers = await Guard(seen, UploadAsync(http, server, key, bytes, cancel)).ConfigureAwait(false);
                    sent += answers.Count(a => a.State is "new" or "newer");
                }
            }

            // The list again: what the server has now is what the column "Shared" shows.
            var after = own.Count == 0 ? list : await Guard(seen, ListAsync(http, server, key, cancel)).ConfigureAwait(false);
            var waiting = transfer.Summary(repositories).Count(n => !n.Imported && !after.Any(e => Same(e, n)));
            result = new ResultsSyncResult(_time.GetUtcNow(), sent, fetched, waiting, null);
            state = new SyncState(result, after);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or InvalidOperationException
            or JsonException or IOException or UnauthorizedAccessException)
        {
            var waiting = transfer.Summary(repositories).Count(n => !n.Imported && !state.Entries.Any(e => Same(e, n)));
            result = new ResultsSyncResult(_time.GetUtcNow(), sent, fetched, waiting, Message(ex));
            state = state with { Last = result };
        }

        SaveState(project, state);
        return result;
    }

    /// <summary>Sends one review now ("Share now") and says what the server did with it.</summary>
    public async Task<ShareAnswer> ShareAsync(string project, ReviewResult review, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(review);
        var (server, key) = Connection(project);
        var seen = new CertificateSeen(server.Fingerprint);
        using var http = _environment.CreateHttp(seen.Accept, TimeSpan.FromMinutes(2));
        var transfer = new ReviewTransferService(_reviews, _time);
        var bytes = transfer.ExportBytes(project, [review.RepositoryUrl], new ReviewExportOptions(PullRequests: [review.PullRequest]));
        var answers = await Guard(seen, UploadAsync(http, server, key, bytes, cancel)).ConfigureAwait(false);
        var answer = answers.FirstOrDefault(a => a.PullRequest == review.PullRequest) ?? new ShareAnswer(review.RepositoryUrl, review.PullRequest, "no answer");
        if (answer.State is "new" or "newer" or "same")
        {
            var state = State(project);
            var entries = state.Entries.Where(e => !(ReviewTransferService.SameRepository(e.Repository, review.RepositoryUrl) && e.PullRequest == review.PullRequest))
                .Append(new ReviewSummary(review.RepositoryUrl, review.PullRequest, review.SourceCommit, _time.GetUtcNow(), false)).ToList();
            SaveState(project, state with { Entries = entries });
        }

        return answer;
    }

    /// <summary>Whether a certificate is accepted: trusted by the system, or exactly the confirmed one. The fingerprint is the
    /// SHA-256 of the certificate as "AB:CD:…".</summary>
    public static bool Accepts(X509Certificate2? certificate, SslPolicyErrors errors, string? confirmed) =>
        certificate is not null && (errors == SslPolicyErrors.None
            || (confirmed is { Length: > 0 } && string.Equals(FingerprintOf(certificate), confirmed, StringComparison.OrdinalIgnoreCase)));

    /// <summary>"AB:CD:…", the SHA-256 of the certificate, as YAAR Web shows it.</summary>
    public static string FingerprintOf(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        return string.Join(':', SHA256.HashData(certificate.RawData).Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
    }

    private static bool Same(ReviewSummary a, ReviewSummary b) =>
        SameRepositoryAndPr(a, b) && a.SourceCommit.Equals(b.SourceCommit, StringComparison.OrdinalIgnoreCase);

    private static bool SameRepositoryAndPr(ReviewSummary a, ReviewSummary b) =>
        a.PullRequest == b.PullRequest && ReviewTransferService.SameRepository(a.Repository, b.Repository);

    private sealed record SyncState(ResultsSyncResult? Last, IReadOnlyList<ReviewSummary> Entries);

    private (ResultsServer Server, string Key) Connection(string project)
    {
        var server = Server(project) ?? throw new InvalidOperationException("No YAAR server is set for this project (Settings › Shared results).");
        var key = ReadKey(project) ?? throw new InvalidOperationException("No results key is stored for this project (Settings › Shared results).");
        return (server, key);
    }

    private string? ReadKey(string project) => _environment.KeyStore?.Read(KeyTarget(project));

    /// <summary>A refused certificate becomes a message that says what to do.</summary>
    private static async Task<T> Guard<T>(CertificateSeen seen, Task<T> call)
    {
        try
        {
            return await call.ConfigureAwait(false);
        }
        catch (HttpRequestException ex) when (seen.Refused)
        {
            throw new InvalidOperationException(
                "The server shows a certificate that is not confirmed (fingerprint " + seen.Fingerprint + "). Confirm it under Settings › Shared results.", ex);
        }
    }

    private static Uri Api(ResultsServer server, string rest) =>
        new(server.Address.TrimEnd('/') + "/api/projects/" + Uri.EscapeDataString(server.Project) + "/reviews" + rest);

    private static HttpRequestMessage Request(HttpMethod method, Uri uri, string key)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return request;
    }

    private static async Task<IReadOnlyList<ReviewSummary>> ListAsync(HttpClient http, ResultsServer server, string key, CancellationToken cancel)
    {
        using var request = Request(HttpMethod.Get, Api(server, ""), key);
        using var response = await http.SendAsync(request, cancel).ConfigureAwait(false);
        await Check(response).ConfigureAwait(false);
        var node = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false));
        var list = new List<ReviewSummary>();
        foreach (var item in node?["reviews"] as JsonArray ?? new JsonArray())
        {
            if (item is JsonObject entry && entry["repository"]?.GetValue<string>() is { } repository && entry["pullRequest"]?.GetValue<int>() is { } pr
                && entry["sourceCommit"]?.GetValue<string>() is { } commit
                && DateTimeOffset.TryParse(entry["saved"]?.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var saved))
            {
                list.Add(new ReviewSummary(repository, pr, commit, saved, false));
            }
        }

        return list;
    }

    private static async Task<byte[]> DownloadAsync(HttpClient http, ResultsServer server, string key, ReviewSummary entry, CancellationToken cancel)
    {
        using var request = Request(HttpMethod.Get, Api(server, "/" + entry.PullRequest.ToString(CultureInfo.InvariantCulture)
            + "?repository=" + Uri.EscapeDataString(entry.Repository)), key);
        using var response = await http.SendAsync(request, cancel).ConfigureAwait(false);
        await Check(response).ConfigureAwait(false);
        return await response.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<ShareAnswer>> UploadAsync(HttpClient http, ResultsServer server, string key, byte[] file, CancellationToken cancel)
    {
        using var request = Request(HttpMethod.Put, Api(server, ""), key);
        request.Content = new ByteArrayContent(file);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using var response = await http.SendAsync(request, cancel).ConfigureAwait(false);
        await Check(response).ConfigureAwait(false);
        var node = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false));
        return [.. (node?["pullRequests"] as JsonArray ?? new JsonArray()).Select(a => new ShareAnswer(
            a?["repository"]?.GetValue<string>() ?? "", a?["pullRequest"]?.GetValue<int>() ?? 0, a?["state"]?.GetValue<string>() ?? "?"))];
    }

    private static async Task Check(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        throw new InvalidOperationException(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "The server refused the results key. Ask the project admin for the current one.",
            HttpStatusCode.NotFound => "The server has no such project, or the key belongs to another project.",
            HttpStatusCode.RequestEntityTooLarge => "The server refused the upload: too large.",
            _ => string.Create(CultureInfo.InvariantCulture, $"The server answered {(int)response.StatusCode}: {(body.Length > 300 ? body[..300] : body)}"),
        });
    }

    private static string Message(Exception ex) => ex switch
    {
        TaskCanceledException or OperationCanceledException => "stopped or timed out",
        HttpRequestException http when http.InnerException is { } inner => inner.Message,
        _ => ex.Message,
    };

    private void Write(Dictionary<string, ResultsServer> all)
    {
        var projects = new JsonObject();
        foreach (var (name, server) in all.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            projects[name] = new JsonObject
            {
                ["address"] = server.Address,
                ["project"] = server.Project,
                ["fingerprint"] = server.Fingerprint,
            };
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        SharedFile.WriteText(_file, new JsonObject { ["projects"] = projects }.ToJsonString(_indented));
    }

    private string StateFile(string project) =>
        Path.Join(_reviews, "sync", new string(project.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray()) + ".json");

    private SyncState State(string project)
    {
        var file = StateFile(project);
        if (!File.Exists(file))
        {
            return new SyncState(null, []);
        }

        try
        {
            return JsonSerializer.Deserialize<SyncState>(SharedFile.ReadText(file)) ?? new SyncState(null, []);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return new SyncState(null, []);
        }
    }

    private void SaveState(string project, SyncState state)
    {
        var file = StateFile(project);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        SharedFile.WriteText(file, JsonSerializer.Serialize(state, _indented));
    }

    /// <summary>Checks the server's certificate and remembers what it saw, so a refusal can name the fingerprint.</summary>
    private sealed class CertificateSeen(string? confirmed)
    {
        public string? Fingerprint { get; private set; }

        public bool Refused { get; private set; }

        public bool Accept(X509Certificate2? certificate, SslPolicyErrors errors)
        {
            Fingerprint = certificate is null ? null : FingerprintOf(certificate);
            var accepted = Accepts(certificate, errors, confirmed);
            Refused = !accepted;
            return accepted;
        }
    }
}
