using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Core.Review;
using Yaar.Core.Transfer;

namespace Yaar.Application;

/// <summary>Options of an export (change change-settings-export-without-key, design D1): the API key decides. With it the
/// file needs a password and expires after 24 hours; without it the file has neither.</summary>
/// <param name="Password">Required with the API key, refused without it.</param>
/// <param name="IncludeApiKey">The API key travels too.</param>
public sealed record SettingsExportOptions(string? Password = null, bool IncludeApiKey = false);

/// <summary>What was exported. <paramref name="LeftOut"/> names projects that stayed behind, with the reason.</summary>
public sealed record SettingsExported(string File, DateTimeOffset? Expires, int Entries, bool WithApiKey, IReadOnlyList<string> LeftOut);

/// <summary>An opened file: the entries compared with this computer. Nothing is written yet.</summary>
public sealed class SettingsImportPlan
{
    internal SettingsImportPlan(string file, SettingsFileHeader header, TransferContent content, IReadOnlyList<TransferEntry> entries)
    {
        File = file;
        Header = header;
        Content = content;
        Entries = entries;
    }

    public string File { get; }

    public SettingsFileHeader Header { get; }

    public IReadOnlyList<TransferEntry> Entries { get; }

    /// <summary>The file holds the API key; it should not stay behind after the import.</summary>
    public bool WithApiKey => Content.HasKeys;

    internal TransferContent Content { get; }
}

/// <summary>What an import did.</summary>
/// <param name="Imported">Keys of the entries that were written.</param>
/// <param name="Open">What the user still has to do, for example sign in to GitHub Copilot.</param>
/// <param name="FileDeleted">The settings file was deleted after the import.</param>
public sealed record SettingsImported(IReadOnlyList<string> Imported, IReadOnlyList<string> Open, bool FileDeleted);

/// <summary>Export and import of the settings of this user (change add-settings-transfer, decision 88): projects, model
/// source, prices, automation, review filters, reviewer groups and posting in one encrypted file; the API key only on
/// request, and only then with a password and an expiry of 24 hours (change change-settings-export-without-key); never the
/// GitHub Copilot sign-in, tokens or folders. Manager and command line use the same service.</summary>
public sealed partial class SettingsTransferService
{
    private static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };
    private static readonly JsonDocumentOptions _lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    private readonly YaarEnvironment _environment;
    private readonly TimeProvider _time;
    private readonly string _rulesRoot;
    private readonly string _projects;
    private readonly string _models;
    private readonly string _manager;
    private readonly string _posting;

    /// <summary>The service on the settings files of the environment.</summary>
    /// <param name="rulesRoot">Where rule repositories are cloned to; null: the default folder.</param>
    public SettingsTransferService(YaarEnvironment environment, TimeProvider? time = null, string? rulesRoot = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        _environment = environment;
        _time = time ?? TimeProvider.System;
        _rulesRoot = rulesRoot ?? ProjectService.DefaultRulesRoot;
        _projects = new ProjectService(environment).ProjectsFile(null);
        _models = environment.ModelSettingsPath(null);
        var folder = Path.GetDirectoryName(Path.GetFullPath(_projects)) ?? ".";
        _manager = Path.Join(folder, TransferredManagerSettings.FileName);
        _posting = Path.Join(folder, PostingStore.FileName);
    }

    /// <summary>The system can encrypt; without it neither export nor import is offered.</summary>
    public static bool IsAvailable => SettingsFile.IsSupported;

    /// <summary>There is an API key that could be exported.</summary>
    public bool HasApiKey => SetupService.LoadSettings(_models) is { } settings && SetupService.CurrentEndpoint(_models) is not null && _environment.HasKey(settings);

    /// <summary>There is a key for "Include keys": the API key or a results key of a project (change add-review-results-sync).</summary>
    public bool HasKeys => HasApiKey || Results.All().Keys.Any(Results.HasKey);

    private ReviewResultsSync Results => new(_environment, _projects, ReviewStore.ResolveFolder(null, _environment.Variables), _time);

    /// <summary>"yaar-2026-12-20.yaar-settings": no name of a computer, person or project.</summary>
    public string SuggestedName =>
        "yaar-" + _time.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + SettingsFile.Extension;

    /// <summary>Writes the settings encrypted to <paramref name="file"/>; an existing file is replaced.</summary>
    public SettingsExported Export(string file, SettingsExportOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        ArgumentNullException.ThrowIfNull(options);
        if (options.IncludeApiKey)
        {
            SettingsFile.CheckPassword(options.Password ?? "");
        }
        else if (options.Password is not null)
        {
            throw new ArgumentException("A file without the API key has no password.", nameof(options));
        }

        var leftOut = new List<string>();
        var content = Current(leftOut, options.IncludeApiKey) with { ApiKey = options.IncludeApiKey ? CurrentKey() : null };
        if (options.IncludeApiKey && !content.HasKeys)
        {
            throw new InvalidOperationException("No API key and no results key stored: there is none to export.");
        }

        var now = _time.GetUtcNow();
        DateTimeOffset? expires = options.IncludeApiKey ? now + SettingsFile.Validity : null;
        var plain = JsonSerializer.SerializeToUtf8Bytes(content, TransferContent.Json);
        try
        {
            WriteFile(file, SettingsFile.Write(plain, options.Password, now, expires));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }

        return new SettingsExported(file, expires, Compare(content, new TransferContent()).Count, options.IncludeApiKey, leftOut);
    }

    /// <summary>Checks a file before the password is asked for. An expired one is deleted (design D5) unless
    /// <paramref name="deleteExpired"/> is false. Throws <see cref="SettingsFileException"/> with a message for the user.</summary>
    public SettingsFileHeader Check(string file, bool deleteExpired = true)
    {
        var bytes = ReadFile(file);
        return Checked(file, bytes, deleteExpired);
    }

    /// <summary>Decrypts a file and compares it with this computer. Writes nothing; deletes an expired file as
    /// <see cref="Check"/> does. <paramref name="password"/> is needed only when <see cref="SettingsFileHeader.HasPassword"/>;
    /// for a file without password it is ignored.</summary>
    public SettingsImportPlan Open(string file, string? password = null, bool deleteExpired = true)
    {
        var bytes = ReadFile(file);
        var header = Checked(file, bytes, deleteExpired);
        var plain = SettingsFile.Read(bytes, header.HasPassword ? password ?? "" : null, _time.GetUtcNow());
        TransferContent content;
        try
        {
            content = Clean(JsonSerializer.Deserialize<TransferContent>(plain, TransferContent.Json) ?? new TransferContent());
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            throw new SettingsFileException("The content of this file cannot be read. Export the settings again.", ex);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }

        if (content.HasKeys && (!header.HasPassword || header.Expires is null || header.Expires > header.Created + SettingsFile.Validity))
        {
            throw new SettingsFileException(SettingsFileProblem.NotAllowed, "This file holds a key without the protection YAAR requires; YAAR does not import it.");
        }

        return new SettingsImportPlan(file, header, content, Compare(content, Current([])));
    }

    /// <summary>Writes the chosen entries, all or none; then clones the rule repositories of the new projects and, with
    /// <paramref name="deleteFile"/>, deletes the file.</summary>
    /// <param name="chosen">Keys of the entries to import (<see cref="TransferEntry.Key"/>).</param>
    /// <param name="folders">Rule folders of projects without a rule repository, by project name.</param>
    /// <param name="written">Called once the settings are written, before the rule repositories are cloned: the manager
    /// reads its settings again, so it does not write the old ones back.</param>
    public SettingsImported Import(
        SettingsImportPlan plan, IReadOnlyCollection<string> chosen, IReadOnlyDictionary<string, string>? folders = null,
        bool deleteFile = false, Action<string>? step = null, Action? written = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(chosen);
        if (plan.Header.Expires is { } expires && expires <= _time.GetUtcNow())
        {
            throw Expired(plan.File, expires, delete: true);
        }

        var open = new List<string>();
        var imported = new List<string>();
        var entries = plan.Entries.Where(e => chosen.Contains(e.Key) && e.Blocked is null && e.State != TransferState.Same).ToList();
        if (entries.Any(e => e.Kind == TransferKind.ApiKey)
            && plan.Entries.Any(e => e is { Kind: TransferKind.ModelSource, State: not TransferState.Same }) && !entries.Any(e => e.Kind == TransferKind.ModelSource))
        {
            // The key belongs to the endpoint of the file, not to the one of this computer (design D8).
            entries.RemoveAll(e => e.Kind == TransferKind.ApiKey);
            open.Add("The API key was left out: it belongs to the model source of the file. Import both together.");
        }

        var clones = new List<Project>();
        var servers = Path.Join(Path.GetDirectoryName(Path.GetFullPath(_projects)) ?? ".", ReviewResultsSync.FileName);
        var before = new[] { _projects, _models, _manager, _posting, servers }.ToDictionary(f => f, f => File.Exists(f) ? File.ReadAllBytes(f) : null);
        var keys = KeysBefore(plan.Content);
        try
        {
            foreach (var entry in entries)
            {
                step?.Invoke(entry.Key + " …");
                if (Apply(entry, plan.Content, entries, folders, clones, open))
                {
                    imported.Add(entry.Key);
                }
            }
        }
        catch
        {
            Restore(before, keys);
            throw;
        }

        written?.Invoke();
        foreach (var project in clones)
        {
            step?.Invoke("Cloning the rules of " + project.Name + " …");
            Clone(project, open);
        }

        if (imported.Contains("Automation"))
        {
            open.Add("The scheduled run and looking for new pull requests are switched off. Switch them on under Settings › Automation and posting when this computer should review by itself.");
        }

        var deleted = false;
        if (deleteFile)
        {
            deleted = TryDelete(plan.File);
            if (!deleted)
            {
                open.Add($"The settings file could not be deleted. Delete it yourself: {plan.File}");
            }
        }

        return new SettingsImported(imported, open, deleted);
    }

    private TransferContent Current(List<string> leftOut, bool withKeys = false)
    {
        var servers = Results.All()
            .Select(s => new TransferResultsServer(s.Key, s.Value.Address, s.Value.Project, s.Value.Fingerprint,
                withKeys ? _environment.KeyStore?.Read(ReviewResultsSync.KeyTarget(s.Key)) : null))
            .ToList();
        var projects = new List<TransferProject>();
        foreach (var project in ProjectSettings.Load(_projects))
        {
            if (TransferChecks.HasCredentials(project.Repository) || TransferChecks.HasCredentials(project.RulesRepository))
            {
                leftOut.Add($"Project {project.Name}: its address holds a password or token");
                continue;
            }

            projects.Add(new TransferProject(project.Name, project.Repository, project.Branch, project.RulesRepository, project.RulesBranch));
        }

        var settings = SetupService.LoadSettings(_models);
        var manager = ReadObject(_manager);
        var policy = File.Exists(_posting) ? PostingStore.Load(_posting) : null;
        return new TransferContent
        {
            Projects = projects,
            Source = settings is null ? null : new TransferSource(SetupService.CurrentEndpoint(_models), SetupService.CurrentModelSource(_models).Choice, settings.ApiKeyEnvironmentVariable),
            Prices = NotEmpty(CleanPrices(ReadObject(_models)["prices"] as JsonObject)),
            Automation = CleanAutomation(manager[TransferredManagerSettings.Automation] as JsonObject),
            ReviewFilters = NotEmpty(CleanFilters(manager[TransferredManagerSettings.ReviewFilters] as JsonObject)),
            ReviewerGroups = NotEmpty(CleanGroups(manager[TransferredManagerSettings.ReviewerGroups] as JsonObject)),
            Posting = policy is null || (policy.Default == PostingRule.Ask && policy.Authors is not { Count: > 0 })
                ? null
                : new TransferPosting(policy.Default, policy.Authors ?? new Dictionary<string, PostingRule>()),
            ResultsServers = servers,
        };
    }

    /// <summary>The effective key: the environment variable before the store, as a review uses it.</summary>
    private string? CurrentKey() =>
        HasApiKey ? ApiKey.Read(SetupService.KeyVariable(_models), _environment.Variables, _environment.KeyStore) : null;

    /// <summary>Values of a file made by somebody else: only what may travel, in the allowed range; automation off and
    /// "Allow" as "Ask" (design D7).</summary>
    private static TransferContent Clean(TransferContent content)
    {
        var source = content.Source;
        if (source is not null)
        {
            source = new TransferSource(TransferChecks.Endpoint(source.BaseUrl), source.Choice is >= 1 and <= SetupService.NoSource ? source.Choice : SetupService.NoSource,
                TransferChecks.IsVariable(source.KeyVariable) ? source.KeyVariable : ModelSettings.DefaultKeyVariable);
            if (source.BaseUrl is null && source.Choice is 1 or 3)
            {
                source = source with { Choice = source.Choice == 3 ? 2 : SetupService.NoSource };
            }
        }

        return content with
        {
            Projects = [.. (content.Projects ?? []).Where(p => p is not null).DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase)],
            Source = source,
            Prices = NotEmpty(CleanPrices(content.Prices)),
            Automation = CleanAutomation(content.Automation),
            ReviewFilters = NotEmpty(CleanFilters(content.ReviewFilters)),
            ReviewerGroups = NotEmpty(CleanGroups(content.ReviewerGroups)),
            Posting = content.Posting is not { } posting ? null : new TransferPosting(Ask(posting.Default),
                (posting.Authors ?? new Dictionary<string, PostingRule>()).Where(a => !string.IsNullOrWhiteSpace(a.Key)).ToDictionary(a => a.Key.Trim(), a => Ask(a.Value), StringComparer.Ordinal)),
            ApiKey = string.IsNullOrWhiteSpace(content.ApiKey) ? null : content.ApiKey.Trim(),
            ResultsServers = [.. (content.ResultsServers ?? []).Where(s => s is not null && !string.IsNullOrWhiteSpace(s.Project))
                .DistinctBy(s => s.Project, StringComparer.OrdinalIgnoreCase)
                .Select(s => s with
                {
                    Address = (s.Address ?? "").Trim(),
                    ServerProject = (s.ServerProject ?? "").Trim(),
                    Fingerprint = s.Fingerprint is { } f && FingerprintPattern().IsMatch(f) ? f : null,
                    Key = string.IsNullOrWhiteSpace(s.Key) ? null : s.Key.Trim(),
                })],
        };
    }

    private static PostingRule Ask(PostingRule rule) => rule == PostingRule.Block ? PostingRule.Block : PostingRule.Ask;

    private static JsonObject? CleanAutomation(JsonObject? values)
    {
        if (values is null)
        {
            return null;
        }

        var clean = new JsonObject();
        foreach (var (name, value) in values)
        {
            if (TransferredManagerSettings.AutomationValue(name, value) is { } kept)
            {
                clean[name] = kept;
            }
        }

        return clean;
    }

    private static JsonObject CleanPrices(JsonObject? values) => Map(values, value =>
    {
        if (value is not JsonObject price || Amount(price["inputPerMillion"]) is not { } input || Amount(price["outputPerMillion"]) is not { } output)
        {
            return null;
        }

        var clean = new JsonObject { ["inputPerMillion"] = input, ["outputPerMillion"] = output };
        if (Text(price["source"]) is { } source)
        {
            clean["source"] = source;
        }

        return clean;
    });

    private static JsonObject CleanFilters(JsonObject? values) => Map(values, value =>
        value is JsonObject filter && Text(filter["Status"]) is { } status ? new JsonObject { ["Category"] = Text(filter["Category"]), ["Status"] = status } : null);

    private static JsonObject CleanGroups(JsonObject? values) => Map(values, value => Text(value) is { } group ? JsonValue.Create(group) : null);

    private static JsonObject Map(JsonObject? values, Func<JsonNode?, JsonNode?> clean)
    {
        var result = new JsonObject();
        foreach (var (name, value) in values ?? [])
        {
            if (clean(value) is { } kept)
            {
                result[name] = kept;
            }
        }

        return result;
    }

    private static decimal? Amount(JsonNode? value) => value is JsonValue v && v.TryGetValue<decimal>(out var amount) && amount >= 0 ? amount : null;

    private static string? Text(JsonNode? value) => value is JsonValue v && v.TryGetValue<string>(out var text) && text.Length is > 0 and <= 500 ? text : null;

    private static JsonObject? NotEmpty(JsonObject value) => value.Count == 0 ? null : value;

    /// <summary>The entries of <paramref name="file"/> against <paramref name="here"/>, in the order of the import.</summary>
    private List<TransferEntry> Compare(TransferContent file, TransferContent here)
    {
        var entries = new List<TransferEntry>();
        if (file.Source is { } source)
        {
            entries.Add(Entry(TransferKind.ModelSource, "Model source", here.Source is { } old ? Describe(old) : null, Describe(source)));
        }

        if (file.ApiKey is { } key)
        {
            var variable = file.Source?.KeyVariable ?? SetupService.KeyVariable(_models);
            var stored = _environment.KeyStore?.Read(ProtectedKeyStore.Target(variable));
            entries.Add(new TransferEntry(TransferKind.ApiKey, "API key",
                string.IsNullOrEmpty(stored) ? TransferState.New : stored == key ? TransferState.Same : TransferState.Changed,
                string.IsNullOrEmpty(stored) ? "" : "stored", "in the file",
                _environment.KeyStore is null ? $"this system has no key store; set the environment variable {variable} instead" : null));
        }

        foreach (var project in file.Projects)
        {
            var old = here.Projects.FirstOrDefault(p => p.Name.Equals(project.Name, StringComparison.OrdinalIgnoreCase));
            entries.Add(Entry(TransferKind.Project, project.Name ?? "", old is null ? null : Describe(old), Describe(project)) with
            {
                Blocked = TransferChecks.Problem(project),
                NeedsFolder = project.RulesRepository is null && old is null,
            });
        }

        Add(TransferKind.Prices, "Prices", here.Prices, file.Prices, n => Count(n, "model", "models"));
        Add(TransferKind.Automation, "Automation", here.Automation, file.Automation, Describe);
        Add(TransferKind.ReviewFilters, "Review filters", here.ReviewFilters, file.ReviewFilters, n => Count(n, "project", "projects"));
        Add(TransferKind.ReviewerGroups, "Reviewer groups", here.ReviewerGroups, file.ReviewerGroups, n => Count(n, "project", "projects"));
        if (file.Posting is { } posting)
        {
            entries.Add(Entry(TransferKind.Posting, "Posting per author", here.Posting is { } old ? Describe(old) : null, Describe(posting)));
        }

        foreach (var server in file.ResultsServers)
        {
            var old = here.ResultsServers.FirstOrDefault(s => s.Project.Equals(server.Project, StringComparison.OrdinalIgnoreCase));
            var storedKey = _environment.KeyStore?.Read(ReviewResultsSync.KeyTarget(server.Project));
            var keyText = server.Key is null ? "" : server.Key == storedKey ? " · same results key" : " · results key in the file";
            entries.Add(Entry(TransferKind.SharedResults, "Shared results " + server.Project, old is null ? null : Describe(old) + (server.Key == storedKey ? keyText : ""),
                Describe(server) + keyText) with
            {
                Blocked = ReviewResultsSync.CheckAddress(server.Address)
                    ?? (server.ServerProject.Length == 0 ? "no project name of the server" : null)
                    ?? (server.Key is not null && _environment.KeyStore is null ? "this system has no key store for the results key" : null),
            });
        }

        return entries;

        void Add(TransferKind kind, string name, JsonObject? old, JsonObject? now, Func<JsonObject, string> describe)
        {
            if (now is null)
            {
                return;
            }

            // Values that are here already, next to others of this computer, are the same: an import only adds and replaces.
            var same = old is not null && now.All(v => JsonNode.DeepEquals(v.Value, old[v.Key]));
            entries.Add(new TransferEntry(kind, name, old is null ? TransferState.New : same ? TransferState.Same : TransferState.Changed,
                old is null ? "" : describe(old), describe(now)));
        }

        static TransferEntry Entry(TransferKind kind, string name, string? old, string now) =>
            new(kind, name, old is null ? TransferState.New : old == now ? TransferState.Same : TransferState.Changed, old ?? "", now);

        static string Count(JsonObject value, string one, string many) =>
            string.Create(CultureInfo.InvariantCulture, $"{value.Count} {(value.Count == 1 ? one : many)}: {string.Join(", ", value.Select(v => v.Key).Take(5))}{(value.Count > 5 ? " …" : "")}");
    }

    private static string Describe(TransferSource source) => source.Choice switch
    {
        1 => $"{source.BaseUrl} · key {source.KeyVariable}",
        2 => "GitHub Copilot",
        3 => $"{source.BaseUrl} · key {source.KeyVariable} · GitHub Copilot",
        _ => "none for now",
    };

    private static string Describe(TransferProject project) => string.Join(" · ", new[]
    {
        project.Repository, "into " + (project.Branch ?? "the default branch"),
        project.RulesRepository is null ? "rules in a local folder" : "rules " + project.RulesRepository + (project.RulesBranch is null ? "" : " (" + project.RulesBranch + ")"),
    });

    private static string Describe(TransferResultsServer server) =>
        server.Address + " · project " + server.ServerProject + (server.Fingerprint is null ? "" : " · confirmed certificate");

    private static string Describe(TransferPosting posting) =>
        string.Join(" · ", posting.Authors.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => $"{a.Key}: {a.Value}").Prepend("everyone else: " + posting.Default));

    private static string Describe(JsonObject automation) =>
        string.Join(" · ", automation.Where(v => !TransferredManagerSettings.ArrivingOff.Contains(v.Key)).Select(v => $"{v.Key} {v.Value}"));

    private bool Apply(TransferEntry entry, TransferContent content, List<TransferEntry> entries, IReadOnlyDictionary<string, string>? folders, List<Project> clones, List<string> open)
    {
        switch (entry.Kind)
        {
            case TransferKind.ModelSource:
                ApplySource(content, entries.Any(e => e.Kind == TransferKind.ApiKey), open);
                return true;
            case TransferKind.ApiKey:
                var variable = content.Source?.KeyVariable ?? SetupService.KeyVariable(_models);
                _environment.KeyStore!.Write(ProtectedKeyStore.Target(variable), content.ApiKey!);
                if (_environment.Variables(variable) is { } set && !string.IsNullOrWhiteSpace(set) && set.Trim() != content.ApiKey)
                {
                    open.Add($"The environment variable {variable} holds another API key and goes before the imported one. Remove the variable to use the imported key.");
                }

                return true;
            case TransferKind.Project:
                return ApplyProject(content.Projects.First(p => p.Name == entry.Name), folders, clones, open);
            case TransferKind.Prices:
                if (!File.Exists(_models))
                {
                    SetupService.SetModelSource(_models, SetupService.NoSource); // prices alone are no valid model settings
                }

                Merge(_models, "prices", content.Prices!);
                return true;
            case TransferKind.Automation:
                Merge(_manager, TransferredManagerSettings.Automation, content.Automation!);
                return true;
            case TransferKind.ReviewFilters:
                Merge(_manager, TransferredManagerSettings.ReviewFilters, content.ReviewFilters!);
                return true;
            case TransferKind.ReviewerGroups:
                Merge(_manager, TransferredManagerSettings.ReviewerGroups, content.ReviewerGroups!);
                return true;
            case TransferKind.SharedResults:
                var server = content.ResultsServers.First(s => "Shared results " + s.Project == entry.Name);
                Results.Configure(server.Project, new ResultsServer(server.Address, server.ServerProject, server.Fingerprint), server.Key);
                if (server.Key is null && !Results.HasKey(server.Project))
                {
                    open.Add($"Paste the results key of {server.Project} under Settings › Shared results; the file had none.");
                }

                return true;
            case TransferKind.Posting:
                var policy = PostingStore.Load(_posting) with { Default = content.Posting!.Default };
                PostingStore.Save(_posting, content.Posting.Authors.Aggregate(policy, (p, author) => p.With(author.Key, author.Value)));
                return true;
            default:
                return false;
        }
    }

    /// <summary>Writes the model source. A key of this computer is never used for another endpoint before the user saw it:
    /// then the endpoint arrives switched off (design D8).</summary>
    private void ApplySource(TransferContent content, bool withKey, List<string> open)
    {
        var source = content.Source!;
        var moved = SetupService.CurrentEndpoint(_models) != source.BaseUrl || SetupService.KeyVariable(_models) != source.KeyVariable;
        if (source.BaseUrl is { } url)
        {
            SetupService.SetEndpoint(_models, url);
        }

        var choice = source.Choice;
        SetupService.SetModelSource(_models, choice);
        SetupService.SetKeyVariable(_models, source.KeyVariable);
        var fromEnvironment = _environment.Variables(source.KeyVariable);
        var inUse = !string.IsNullOrWhiteSpace(fromEnvironment) ? fromEnvironment.Trim()
            : withKey ? content.ApiKey
            : _environment.KeyStore?.Read(ProtectedKeyStore.Target(source.KeyVariable));
        if (choice is 1 or 3 && moved && !string.IsNullOrWhiteSpace(inUse) && !(withKey && inUse == content.ApiKey))
        {
            SetupService.SetModelSource(_models, choice == 3 ? 2 : SetupService.NoSource);
            open.Add($"The endpoint {source.BaseUrl} is new here and switched off, so that your key does not go there unseen. Check the address under Settings › Model source, choose the API key and endpoint again and save.");
        }
        else if (choice is 1 or 3 && string.IsNullOrWhiteSpace(inUse))
        {
            open.Add("Enter the API key under Settings › Model source.");
        }

        if (choice is 2 or 3)
        {
            open.Add("Sign in to GitHub Copilot under Settings › Models; the sign-in does not travel.");
        }
    }

    private bool ApplyProject(TransferProject project, IReadOnlyDictionary<string, string>? folders, List<Project> clones, List<string> open)
    {
        var existing = ProjectSettings.Load(_projects).FirstOrDefault(p => p.Name.Equals(project.Name, StringComparison.OrdinalIgnoreCase));
        string? folder;
        if (project.RulesRepository is not null)
        {
            folder = existing is not null && existing.RulesRepository == project.RulesRepository ? existing.Rules : Path.Join(_rulesRoot, project.Name);
        }
        else
        {
            folder = folders?.GetValueOrDefault(project.Name) is { Length: > 0 } named ? Path.GetFullPath(named) : existing?.Rules;
            if (folder is null || !Directory.Exists(folder))
            {
                open.Add($"Project {project.Name} was left out: it has no rule repository, and no rule folder was chosen.");
                return false;
            }
        }

        var imported = new Project(project.Name, project.Repository, folder, project.Branch, project.RulesRepository, project.RulesBranch);
        ProjectSettings.Save(_projects, imported);
        if (project.RulesRepository is not null)
        {
            clones.Add(imported);
        }

        return true;
    }

    private void Clone(Project project, List<string> open)
    {
        try
        {
            var service = new ProjectService(_environment);
            var branch = project.RulesBranch ?? service.CheckRulesRepository(project.RulesRepository!).DefaultBranch ?? "main";
            service.PrepareRulesFolder(project.RulesRepository!, branch, project.Rules);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            open.Add($"The rules of {project.Name} could not be fetched: {ex.Message} The project is there; open it under Settings › Project and save it to try again.");
        }
    }

    /// <summary>Adds and replaces values below <paramref name="property"/> of a JSON file; everything else stays.</summary>
    private static void Merge(string file, string property, JsonObject values)
    {
        var json = ReadObject(file);
        if (json[property] is not JsonObject target)
        {
            target = [];
            json[property] = target;
        }

        foreach (var (name, value) in values)
        {
            target[name] = value?.DeepClone();
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file, json.ToJsonString(_indented));
    }

    private static JsonObject ReadObject(string file)
    {
        try
        {
            return File.Exists(file) && JsonNode.Parse(File.ReadAllText(file), documentOptions: _lenient) is JsonObject json ? json : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private Dictionary<string, string?> KeysBefore(TransferContent content)
    {
        if (_environment.KeyStore is not { } store)
        {
            return [];
        }

        var keys = new Dictionary<string, string?>();
        if (content.ApiKey is not null)
        {
            var target = ProtectedKeyStore.Target(content.Source?.KeyVariable ?? SetupService.KeyVariable(_models));
            keys[target] = store.Read(target);
        }

        foreach (var server in content.ResultsServers.Where(s => s.Key is not null))
        {
            keys[ReviewResultsSync.KeyTarget(server.Project)] = store.Read(ReviewResultsSync.KeyTarget(server.Project));
        }

        return keys;
    }

    private void Restore(Dictionary<string, byte[]?> files, Dictionary<string, string?> keys)
    {
        foreach (var (file, bytes) in files)
        {
            if (bytes is not null)
            {
                File.WriteAllBytes(file, bytes);
            }
            else if (File.Exists(file))
            {
                File.Delete(file);
            }
        }

        foreach (var (target, secret) in keys)
        {
            if (secret is null)
            {
                _environment.KeyStore!.Delete(target);
            }
            else
            {
                _environment.KeyStore!.Write(target, secret);
            }
        }
    }

    private SettingsFileHeader Checked(string file, byte[] bytes, bool deleteExpired)
    {
        try
        {
            return SettingsFile.Check(bytes, _time.GetUtcNow());
        }
        catch (SettingsFileException ex) when (ex.Problem == SettingsFileProblem.Expired)
        {
            throw Expired(file, SettingsFile.Header(bytes).Expires!.Value, deleteExpired);
        }
    }

    private SettingsFileException Expired(string file, DateTimeOffset at, bool delete)
    {
        var when = TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        return new SettingsFileException(SettingsFileProblem.Expired,
            !delete ? $"This file expired on {when}. Export the settings again."
            : TryDelete(file) ? $"This file expired on {when} and was deleted. Export the settings again."
            : $"This file expired on {when} and could not be deleted. Delete it yourself and export the settings again.");
    }

    private static bool TryDelete(string file)
    {
        try
        {
            if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)
            {
                return false;
            }

            File.Delete(file);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static byte[] ReadFile(string file)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        if (!File.Exists(file))
        {
            throw new InvalidOperationException($"File not found: {file}");
        }

        // Read a little more than allowed at most, so a huge file is refused and not loaded.
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        var buffer = new byte[(int)Math.Min(stream.Length, SettingsFile.MaxFileSize + 1L)];
        stream.ReadExactly(buffer);
        return buffer;
    }

    /// <summary>Writes next to the target first, so a failure leaves no half file.</summary>
    private static void WriteFile(string file, byte[] bytes)
    {
        var full = Path.GetFullPath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var temporary = full + ".tmp";
        File.WriteAllBytes(temporary, bytes);
        File.Move(temporary, full, overwrite: true);
    }

    [System.Text.RegularExpressions.GeneratedRegex("^([0-9A-Fa-f]{2}:){31}[0-9A-Fa-f]{2}$")]
    private static partial System.Text.RegularExpressions.Regex FingerprintPattern();
}
