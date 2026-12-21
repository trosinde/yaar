using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Core.Transfer;

namespace Yaar.Application.Tests;

/// <summary>Export and import of the settings between two computers (change add-settings-transfer, decision 88).
/// Synthetic data only.</summary>
public sealed class SettingsTransferTests : IDisposable
{
    private const string Password = "synthetic password 1";
    private const string Key = "synthetic-api-key-1";
    private const string Code = "https://devops.example.local/tfs/Coll/Demo/_git/app";
    private const string Endpoint = "https://llm.example.local/v1";

    private readonly string _root = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly Clock _clock = new();
    private readonly Computer _a;
    private readonly Computer _b;

    public SettingsTransferTests()
    {
        _a = new Computer(Path.Join(_root, "a"), _clock);
        _b = new Computer(Path.Join(_root, "b"), _clock);
    }

    private string File => Path.Join(_root, "export.yaar-settings");

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            System.IO.File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    /// <summary>Computer A as somebody uses it: endpoint with key and Copilot, two projects, automation on, posting.</summary>
    private void FillA()
    {
        SetupService.SetEndpoint(_a.Models, Endpoint);
        SetupService.SetModelSource(_a.Models, 1);
        _a.Store(Key);
        var json = JsonNode.Parse(System.IO.File.ReadAllText(_a.Models))!.AsObject();
        json["prices"] = JsonNode.Parse("""{"model-a":{"inputPerMillion":1,"outputPerMillion":4,"source":"own"}}""");
        System.IO.File.WriteAllText(_a.Models, json.ToJsonString());
        ProjectSettings.Save(_a.Projects, new Project("demo", Code, Path.Join(_root, "somewhere", "rules"), "main", RulesRepository(), "main"));
        ProjectSettings.Save(_a.Projects, new Project("local", Code, Path.Join(_root, "somewhere", "local"), "main"));
        System.IO.File.WriteAllText(_a.Manager, """
            {"LastProject":"demo","LastModelCheck":"4 of 4","CopilotSignedIn":true,"OpenCodePath":"C:\\tools\\opencode.exe",
             "ReviewFilters":{"demo":{"Category":"code","Status":"observe + released"}},"CoverageGroups":{"demo":"Architects"},
             "Automation":{"Scheduled":true,"Times":"07:10, 13:10","Budget":0.5,"Polling":true,"PollMinutes":15,"Paused":true,"Parallel":4,"SkipUnchanged":true}}
            """);
        PostingStore.Save(_a.Posting, new PostingPolicy(PostingRule.Allow).With("Demo Author", PostingRule.Allow).With("Other Author", PostingRule.Block)
            .Posted("Demo Author", 42, _clock.GetUtcNow()));
    }

    /// <summary>A bare rule repository with one commit on main.</summary>
    private string RulesRepository()
    {
        var work = Path.Join(_root, "rules-work");
        if (!Directory.Exists(work))
        {
            Directory.CreateDirectory(work);
            System.IO.File.WriteAllText(Path.Join(work, "yaar.json"), "{}");
            var git = new Yaar.Core.Cache.GitRunner();
            git.Check(work, "init", "--quiet", "-b", "main");
            git.Check(work, "add", "-A");
            git.Check(work, "-c", "user.email=test@example.local", "-c", "user.name=test", "-c", "commit.gpgsign=false", "commit", "--quiet", "-m", "start");
        }

        return new Uri(work).AbsoluteUri;
    }

    private static string[] All(SettingsImportPlan plan) => [.. plan.Entries.Select(e => e.Key)];

    private static string[] First(SettingsImportPlan plan) => [.. plan.Entries.Where(e => e.ChosenAtFirst).Select(e => e.Key)];

    [Fact]
    public void A_new_computer_gets_everything_with_the_key()
    {
        FillA();
        var exported = _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        Assert.Equal((_clock.GetUtcNow().AddHours(24), true), (exported.Expires, exported.WithApiKey));
        Assert.Empty(exported.LeftOut);

        var plan = _b.Service.Open(File, Password);
        Assert.All(plan.Entries, e => Assert.Equal(TransferState.New, e.State));
        Assert.Equal(new[] { "Model source", "API key", "Project demo", "Project local", "Prices", "Automation", "Review filters", "Reviewer groups", "Posting per author" }, All(plan));
        Assert.DoesNotContain(plan.Entries, e => (e.Old + e.New).Contains(Key, StringComparison.Ordinal));
        var local = Directory.CreateDirectory(Path.Join(_root, "local-rules-of-b")).FullName;
        var result = _b.Service.Import(plan, First(plan), new Dictionary<string, string> { ["local"] = local }, deleteFile: true);

        Assert.Equal(9, result.Imported.Count);
        Assert.True(result.FileDeleted);
        Assert.False(System.IO.File.Exists(File));
        Assert.Equal((Endpoint, 1), (SetupService.CurrentEndpoint(_b.Models), SetupService.CurrentModelSource(_b.Models).Choice));
        Assert.Equal(ModelAccessState.Available, new SetupService(_b.Environment).Access(_b.Models, copilotSignedIn: false));
        Assert.Equal(new ModelPrice(1, 4), ModelSettings.Load(_b.Models).Prices["model-a"]);
        var demo = ProjectSettings.Find(_b.Projects, "demo");
        Assert.Equal((Code, "main", "main"), (demo.Repository, demo.Branch, demo.RulesBranch));
        Assert.Equal(Path.Join(_b.Rules, "demo"), demo.Rules);
        Assert.True(System.IO.File.Exists(Path.Join(demo.Rules, "yaar.json")));
        Assert.Equal(local, ProjectSettings.Find(_b.Projects, "local").Rules);
        var again = _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        Assert.Equal(9, again.Entries);
        Assert.All(_b.Service.Open(File, Password).Entries, e => Assert.Equal(TransferState.Same, e.State));
    }

    [Fact]
    public void Yaar_server_travels_and_its_key_only_with_include_keys()
    {
        FillA();
        var servers = new ReviewResultsSync(_a.Environment, _a.Projects, Path.Join(_root, "a-reviews"), _clock);
        servers.Configure("demo", new ResultsServer("https://yaar.example.local:8443", "demo-web"), "yaar_rk_synthetic-results-key");

        _a.Service.Export(File, new SettingsExportOptions());
        var withoutKeys = _b.Service.Open(File);
        var entry = Assert.Single(withoutKeys.Entries, e => e.Kind == TransferKind.SharedResults);
        Assert.Equal("Shared results demo", entry.Name);
        Assert.False(_b.Service.Check(File).HasPassword);
        Assert.DoesNotContain("synthetic-results-key", Encoding.UTF8.GetString(SettingsFile.Read(System.IO.File.ReadAllBytes(File), null, _clock.GetUtcNow())), StringComparison.Ordinal);
        System.IO.File.Delete(File);

        _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        var plan = _b.Service.Open(File, Password);
        var result = _b.Service.Import(plan, ["Shared results demo"]);

        Assert.Contains("Shared results demo", result.Imported);
        var there = new ReviewResultsSync(_b.Environment, _b.Projects, Path.Join(_root, "b-reviews"), _clock);
        Assert.Equal(("https://yaar.example.local:8443", "demo-web"), (there.Server("demo")!.Address, there.Server("demo")!.Project));
        Assert.Equal("yaar_rk_synthetic-results-key", _b.Keys.Read(ReviewResultsSync.KeyTarget("demo")));
    }

    [Fact]
    public void Automation_arrives_off_and_allow_becomes_ask()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions());
        var plan = _b.Service.Open(File, Password);
        var result = _b.Service.Import(plan, ["Automation", "Posting per author"]);

        var automation = JsonNode.Parse(System.IO.File.ReadAllText(_b.Manager))!["Automation"]!.AsObject();
        Assert.False((bool)automation["Scheduled"]!);
        Assert.False((bool)automation["Polling"]!);
        Assert.Equal("07:10, 13:10", (string)automation["Times"]!);
        Assert.Equal(15, (int)automation["PollMinutes"]!);
        Assert.False(automation.ContainsKey("Paused"));
        Assert.Contains(result.Open, o => o.Contains("switched off", StringComparison.Ordinal));
        var policy = PostingStore.Load(_b.Posting);
        Assert.Equal((PostingRule.Ask, PostingRule.Ask, PostingRule.Block), (policy.Default, policy.For("Demo Author"), policy.For("Other Author")));
        Assert.Null(policy.LastPosts);
    }

    [Fact]
    public void Only_what_may_travel_is_in_the_file()
    {
        FillA();
        _a.Variables["YAAR_AZDO_TOKEN"] = "synthetic-azdo-token";
        _a.Variables["YAAR_COPILOT_TOKEN"] = "synthetic-copilot-token";
        _a.Service.Export(File, new SettingsExportOptions());
        var text = Encoding.UTF8.GetString(SettingsFile.Read(System.IO.File.ReadAllBytes(File), null, _clock.GetUtcNow()));

        Assert.Contains("demo", text, StringComparison.Ordinal);
        foreach (var secret in new[] { Key, "synthetic-azdo-token", "synthetic-copilot-token", "opencode", "LastProject", "CopilotSignedIn", "LastPosts", "somewhere", "Paused" })
        {
            Assert.DoesNotContain(secret, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void With_the_key_a_password_is_required_and_the_file_expires_after_24_hours()
    {
        FillA();
        Assert.Throws<ArgumentException>(() => _a.Service.Export(File, new SettingsExportOptions(IncludeApiKey: true)));
        Assert.Throws<ArgumentException>(() => _a.Service.Export(File, new SettingsExportOptions("short", IncludeApiKey: true)));
        Assert.False(_b.Service.HasApiKey);
        Assert.Throws<InvalidOperationException>(() => _b.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true)));
        Assert.False(System.IO.File.Exists(File));

        var exported = _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        Assert.Equal(_clock.GetUtcNow() + SettingsFile.Validity, exported.Expires);
        Assert.True(_b.Service.Check(File).HasPassword);
    }

    [Fact]
    public void Without_the_key_there_is_no_password_and_no_expiry()
    {
        FillA();
        var exported = _a.Service.Export(File, new SettingsExportOptions());

        Assert.Null(exported.Expires);
        Assert.False(exported.WithApiKey);
        Assert.False(_b.Service.Check(File).HasPassword);
    }

    [Fact]
    public void A_password_without_the_key_is_refused()
    {
        FillA();
        Assert.Throws<ArgumentException>(() => _a.Service.Export(File, new SettingsExportOptions(Password)));
        Assert.False(System.IO.File.Exists(File));
    }

    [Fact]
    public void A_file_without_password_is_imported_without_one()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions());
        var plan = _b.Service.Open(File);

        Assert.False(plan.Header.HasPassword);
        Assert.False(plan.WithApiKey);
        _b.Service.Import(plan, All(plan));
        Assert.True(System.IO.File.Exists(_b.Projects));
    }

    [Fact]
    public void A_crafted_key_file_without_password_is_refused()
    {
        // Files made by another program: the import holds the rule of the export.
        System.IO.File.WriteAllBytes(File, SettingsFile.Write("""{"ApiKey":"synthetic"}"""u8, null, _clock.GetUtcNow(), _clock.GetUtcNow().AddHours(1)));
        Assert.Contains("without the protection", Assert.Throws<SettingsFileException>(() => _b.Service.Open(File)).Message, StringComparison.Ordinal);

        System.IO.File.WriteAllBytes(File, SettingsFile.Write("""{"ApiKey":"synthetic"}"""u8, Password, _clock.GetUtcNow(), null));
        Assert.Contains("without the protection", Assert.Throws<SettingsFileException>(() => _b.Service.Open(File, Password)).Message, StringComparison.Ordinal);

        System.IO.File.WriteAllBytes(File, SettingsFile.Write("""{"ApiKey":"synthetic"}"""u8, Password, _clock.GetUtcNow(), _clock.GetUtcNow().AddDays(2)));
        Assert.Throws<SettingsFileException>(() => _b.Service.Open(File, Password));
    }

    [Fact]
    public void Addresses_with_credentials_stay_behind()
    {
        FillA();
        ProjectSettings.Save(_a.Projects, new Project("secret", Code, "rules", "main", "https://user:token@git.example.local/rules.git", "main"));

        var exported = _a.Service.Export(File, new SettingsExportOptions());

        Assert.Contains("secret", Assert.Single(exported.LeftOut), StringComparison.Ordinal);
        Assert.DoesNotContain("Project secret", All(_b.Service.Open(File, Password)));
    }

    [Fact]
    public void Changed_entries_are_not_chosen_and_nothing_is_removed()
    {
        FillA();
        ProjectSettings.Save(_b.Projects, new Project("demo", Code, Path.Join(_root, "b-rules"), "develop", "https://git.example.local/rules.git", "main"));
        ProjectSettings.Save(_b.Projects, new Project("only-here", Code, Path.Join(_root, "b-rules"), "main"));
        _a.Service.Export(File, new SettingsExportOptions());

        var plan = _b.Service.Open(File, Password);
        var demo = plan.Entries.Single(e => e.Key == "Project demo");
        Assert.Equal(TransferState.Changed, demo.State);
        Assert.Contains("into develop", demo.Old, StringComparison.Ordinal);
        Assert.Contains("into main", demo.New, StringComparison.Ordinal);
        Assert.DoesNotContain("Project demo", First(plan));
        Assert.True(plan.Entries.Single(e => e.Key == "Project local").NeedsFolder);
        var result = _b.Service.Import(plan, First(plan));

        Assert.Equal("develop", ProjectSettings.Find(_b.Projects, "demo").Branch);
        Assert.NotNull(ProjectSettings.Find(_b.Projects, "only-here"));
        Assert.DoesNotContain("Project local", result.Imported);
        Assert.Contains(result.Open, o => o.StartsWith("Project local was left out", StringComparison.Ordinal));
    }

    [Fact]
    public void Stored_key_is_not_sent_to_an_imported_endpoint()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions());
        SetupService.SetEndpoint(_b.Models, "https://mine.example.local/v1");
        _b.Store("synthetic-key-of-b");

        var result = _b.Service.Import(_b.Service.Open(File, Password), ["Model source"]);

        Assert.Equal((Endpoint, SetupService.NoSource), (SetupService.CurrentEndpoint(_b.Models), SetupService.CurrentModelSource(_b.Models).Choice));
        Assert.Contains(result.Open, o => o.Contains("is new here and switched off", StringComparison.Ordinal));
        Assert.Throws<InvalidOperationException>(() => _b.Environment.OpenModels(_b.Models));
    }

    [Fact]
    public void A_key_of_the_environment_is_not_sent_either()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        _b.Variables["YAAR_API_KEY"] = "synthetic-key-of-b"; // goes before the imported one

        var result = _b.Service.Import(_b.Service.Open(File, Password), ["Model source", "API key"]);

        Assert.Equal(SetupService.NoSource, SetupService.CurrentModelSource(_b.Models).Choice);
        Assert.Contains(result.Open, o => o.StartsWith("The environment variable YAAR_API_KEY holds another API key", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Open, o => o.Contains("synthetic-key-of-b", StringComparison.Ordinal));
    }

    [Fact]
    public void The_key_comes_only_with_its_model_source()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));

        var result = _b.Service.Import(_b.Service.Open(File, Password), ["API key"]);

        Assert.Empty(result.Imported);
        Assert.Contains("Import both together", Assert.Single(result.Open), StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_key_store_the_rest_can_be_imported()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        var linux = new SettingsTransferService(new YaarEnvironment(name => _b.Variables.GetValueOrDefault(name)), _clock, _b.Rules);

        var plan = linux.Open(File, Password);
        Assert.Contains("no key store", plan.Entries.Single(e => e.Kind == TransferKind.ApiKey).Blocked, StringComparison.Ordinal);
        var result = linux.Import(plan, All(plan));

        Assert.DoesNotContain("API key", result.Imported);
        Assert.Contains("Model source", result.Imported);
    }

    [Fact]
    public void Error_while_writing_restores_the_old_files()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        SetupService.SetModelSource(_b.Models, 2);
        _b.Store("synthetic-key-of-b");
        var before = System.IO.File.ReadAllText(_b.Models);
        var plan = _b.Service.Open(File, Password);
        Directory.CreateDirectory(_b.Posting); // a folder in the place of posting.json: writing fails at the last entry

        Assert.ThrowsAny<Exception>(() => _b.Service.Import(plan, All(plan), deleteFile: true));

        Assert.Equal(before, System.IO.File.ReadAllText(_b.Models));
        Assert.False(System.IO.File.Exists(_b.Projects));
        Assert.False(System.IO.File.Exists(_b.Manager));
        Assert.Equal("synthetic-key-of-b", _b.Keys.Read(ProtectedKeyStore.Target("YAAR_API_KEY")));
        Assert.True(System.IO.File.Exists(File));
    }

    [Fact]
    public void Expired_file_is_deleted_without_the_password()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        _clock.Now = _clock.Now.AddHours(25);

        Assert.Throws<SettingsFileException>(() => _b.Service.Check(File, deleteExpired: false));
        Assert.True(System.IO.File.Exists(File));
        var problem = Assert.Throws<SettingsFileException>(() => _b.Service.Check(File));

        Assert.Equal("This file expired on 2026-12-21 12:00 and was deleted. Export the settings again.", problem.Message);
        Assert.False(System.IO.File.Exists(File));
    }

    [Fact]
    public void A_file_that_expires_in_the_preview_is_not_imported()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        var plan = _b.Service.Open(File, Password);
        _clock.Now = _clock.Now.AddHours(24);

        Assert.Throws<SettingsFileException>(() => _b.Service.Import(plan, All(plan)));

        Assert.False(System.IO.File.Exists(File));
        Assert.False(System.IO.File.Exists(_b.Projects));
    }

    [Fact]
    public void A_backup_without_key_stays_valid()
    {
        FillA();
        Assert.Null(_a.Service.Export(File, new SettingsExportOptions()).Expires);
        _clock.Now = _clock.Now.AddDays(30);

        Assert.NotEmpty(_b.Service.Open(File).Entries);
    }

    [Fact]
    public void An_old_file_without_key_still_expires()
    {
        // Written as before this change: a password and 24 hours although there is no key.
        System.IO.File.WriteAllBytes(File, SettingsFile.Write("""{}"""u8, Password, _clock.GetUtcNow(), _clock.GetUtcNow() + SettingsFile.Validity));
        _clock.Now = _clock.Now.AddDays(2);

        Assert.Equal(SettingsFileProblem.Expired, Assert.Throws<SettingsFileException>(() => _b.Service.Check(File)).Problem);
        Assert.False(System.IO.File.Exists(File));
    }

    [Fact]
    public void Wrong_password_wrong_clock_and_foreign_files_delete_nothing()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        Assert.Equal("Wrong password or damaged file.", Assert.Throws<SettingsFileException>(() => _b.Service.Open(File, "another password 2")).Message);
        Assert.True(System.IO.File.Exists(File));

        _clock.Now = _clock.Now.AddDays(-1);
        Assert.Equal(SettingsFileProblem.Clock, Assert.Throws<SettingsFileException>(() => _b.Service.Check(File)).Problem);
        Assert.True(System.IO.File.Exists(File));

        var other = Path.Join(_root, "notes.txt");
        System.IO.File.WriteAllText(other, new string('x', 500));
        Assert.Equal(SettingsFileProblem.NotASettingsFile, Assert.Throws<SettingsFileException>(() => _b.Service.Check(other)).Problem);
        Assert.True(System.IO.File.Exists(other));
    }

    [Fact]
    public void Read_only_expired_file_gives_a_message()
    {
        FillA();
        _a.Service.Export(File, new SettingsExportOptions(Password, IncludeApiKey: true));
        System.IO.File.SetAttributes(File, FileAttributes.ReadOnly);
        _clock.Now = _clock.Now.AddDays(2);

        Assert.Contains("could not be deleted", Assert.Throws<SettingsFileException>(() => _b.Service.Check(File)).Message, StringComparison.Ordinal);
        Assert.True(System.IO.File.Exists(File));
    }

    [Theory]
    [InlineData("../evil", "https://git.example.local/rules.git", "main")]
    [InlineData("a\\b", "https://git.example.local/rules.git", "main")]
    [InlineData("CON", "https://git.example.local/rules.git", "main")]
    [InlineData("ok", "ext::sh -c id", "main")]
    [InlineData("ok", "--upload-pack=id", "main")]
    [InlineData("ok", "file://server/share/rules", "main")]
    [InlineData("ok", "https://user:token@git.example.local/rules.git", "main")]
    [InlineData("ok", "https://git.example.local/rules.git", "--orphan")]
    public void Projects_of_a_crafted_file_are_blocked(string name, string rules, string branch)
    {
        var content = new JsonObject
        {
            ["Projects"] = new JsonArray(new JsonObject { ["Name"] = name, ["Repository"] = Code, ["RulesRepository"] = rules, ["RulesBranch"] = branch }),
        };
        System.IO.File.WriteAllBytes(File, SettingsFile.Write(Encoding.UTF8.GetBytes(content.ToJsonString()), Password, _clock.GetUtcNow(), null));

        var plan = _b.Service.Open(File, Password);
        Assert.NotNull(Assert.Single(plan.Entries).Blocked);
        Assert.Empty(_b.Service.Import(plan, All(plan)).Imported);
        Assert.False(System.IO.File.Exists(_b.Projects));
    }

    [Fact]
    public void Values_of_a_crafted_file_are_held_to_their_range()
    {
        System.IO.File.WriteAllBytes(File, SettingsFile.Write("""
            {"Source":{"BaseUrl":"https://user:pw@llm.example.local","Choice":9,"KeyVariable":"1 bad"},
             "Automation":{"Scheduled":true,"Parallel":100000,"PollMinutes":0,"Times":"rm -rf","Unknown":1,"SkipUnchanged":false},
             "Prices":{"model-a":{"inputPerMillion":-1,"outputPerMillion":1},"model-b":{"inputPerMillion":1,"outputPerMillion":2}}}
            """u8, Password, _clock.GetUtcNow(), null));

        var plan = _b.Service.Open(File, Password);
        _b.Service.Import(plan, All(plan));

        Assert.Equal((null, SetupService.NoSource, "YAAR_API_KEY"),
            (SetupService.CurrentEndpoint(_b.Models), SetupService.CurrentModelSource(_b.Models).Choice, SetupService.KeyVariable(_b.Models)));
        Assert.Equal("model-b", Assert.Single(ModelSettings.Load(_b.Models).Prices).Key);
        Assert.Equal("""{"Scheduled":false,"SkipUnchanged":false}""", JsonNode.Parse(System.IO.File.ReadAllText(_b.Manager))!["Automation"]!.ToJsonString());
    }

    [Fact]
    public void Content_that_is_no_json_gives_a_message()
    {
        System.IO.File.WriteAllBytes(File, SettingsFile.Write("not json"u8, Password, _clock.GetUtcNow(), null));
        Assert.Contains("cannot be read", Assert.Throws<SettingsFileException>(() => _b.Service.Open(File, Password)).Message, StringComparison.Ordinal);
    }

    private sealed class Computer
    {
        public Computer(string folder, TimeProvider clock)
        {
            Directory.CreateDirectory(folder);
            Variables[ProjectSettings.EnvironmentVariable] = Projects = Path.Join(folder, "projects.json");
            Variables["YAAR_MODELS"] = Models = Path.Join(folder, "models.json");
            Manager = Path.Join(folder, "manager.json");
            Posting = Path.Join(folder, "posting.json");
            Rules = Path.Join(folder, "rules");
            Environment = new YaarEnvironment(name => Variables.GetValueOrDefault(name), Keys);
            Service = new SettingsTransferService(Environment, clock, Rules);
        }

        public Dictionary<string, string?> Variables { get; } = [];

        public MemoryKeys Keys { get; } = new();

        public string Projects { get; }

        public string Models { get; }

        public string Manager { get; }

        public string Posting { get; }

        public string Rules { get; }

        public YaarEnvironment Environment { get; }

        public SettingsTransferService Service { get; }

        public void Store(string key) => Keys.Write(ProtectedKeyStore.Target("YAAR_API_KEY"), key);
    }

    private sealed class MemoryKeys : IKeyStore
    {
        private readonly Dictionary<string, string> _entries = [];

        public string? Read(string target) => _entries.GetValueOrDefault(target);

        public void Write(string target, string secret) => _entries[target] = secret;

        public bool Delete(string target) => _entries.Remove(target);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
