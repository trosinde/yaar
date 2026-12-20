using System.Globalization;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Docs;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Application.Tests;

/// <summary>An installed YADE becomes YAAR without losing anything (change rename-to-yaar, decision 94).</summary>
public sealed class FormerDataTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _former;
    private readonly string _data;

    public FormerDataTests()
    {
        _former = Directory.CreateDirectory(Path.Join(_temp, "yade")).FullName;
        _data = Path.Join(_temp, "yaar");
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    [Fact]
    public void Projects_settings_and_rule_folders_are_taken_over()
    {
        var rules = Directory.CreateDirectory(Path.Join(_former, "rules", "demo")).FullName;
        var elsewhere = Directory.CreateDirectory(Path.Join(_temp, "own-rules")).FullName;
        File.WriteAllText(Path.Join(rules, "rule.md"), "rule");
        var projects = Path.Join(_former, "projects.json");
        ProjectSettings.Save(projects, new Project("demo", "https://devops.example.local/demo", rules));
        ProjectSettings.Save(projects, new Project("own", "https://devops.example.local/own", elsewhere));
        File.WriteAllText(Path.Join(_former, "manager.json"), "{}");
        Directory.CreateDirectory(Path.Join(_former, "reviews", "demo"));

        var adopted = FormerData.Adopt(_former, _data);

        Assert.Empty(adopted.Problems);
        Assert.Equal(new[] { "rules", "projects.json", "manager.json", "reviews" }, adopted.Moved);
        var file = Path.Join(_data, "projects.json");
        Assert.Equal(Path.Join(_data, "rules", "demo"), ProjectSettings.Find(file, "demo").Rules);
        Assert.Equal(elsewhere, ProjectSettings.Find(file, "own").Rules);
        Assert.True(File.Exists(Path.Join(_data, "rules", "demo", "rule.md")));
        Assert.True(Directory.Exists(Path.Join(_data, "reviews", "demo")));
    }

    [Fact]
    public void Program_files_and_cache_stay_and_a_second_start_changes_nothing()
    {
        Directory.CreateDirectory(Path.Join(_former, "current"));
        Directory.CreateDirectory(Path.Join(_former, "cache"));
        File.WriteAllText(Path.Join(_former, "posting.json"), "{}");

        Assert.Equal(new[] { "posting.json" }, FormerData.Adopt(_former, _data).Moved);
        var again = FormerData.Adopt(_former, _data);

        Assert.Empty(again.Lines);
        Assert.True(Directory.Exists(Path.Join(_former, "current")));
        Assert.True(Directory.Exists(Path.Join(_former, "cache")));
    }

    [Fact]
    public void Existing_data_of_yaar_wins()
    {
        Directory.CreateDirectory(_data);
        File.WriteAllText(Path.Join(_data, "manager.json"), "new");
        File.WriteAllText(Path.Join(_former, "manager.json"), "old");

        Assert.Empty(FormerData.Adopt(_former, _data).Moved);
        Assert.Equal("new", File.ReadAllText(Path.Join(_data, "manager.json")));
    }

    [Fact]
    public void Nothing_happens_without_yade()
    {
        Assert.Empty(FormerData.Adopt(Path.Join(_temp, "missing"), _data).Lines);
        Assert.False(Directory.Exists(_data));
    }

    [Theory]
    [InlineData("""{ "baseUrl": "https://llm.example.local/v1" }""", "YADE_API_KEY")]
    [InlineData("""{ "baseUrl": "https://llm.example.local/v1", "apiKeyEnv": "TEAM_KEY" }""", "TEAM_KEY")]
    public void The_key_variable_stays_the_same(string settings, string expected)
    {
        File.WriteAllText(Path.Join(_former, "models.json"), settings);

        FormerData.Adopt(_former, _data);

        Assert.Equal(expected, ModelSettings.Load(Path.Join(_data, "models.json")).ApiKeyEnvironmentVariable);
    }

    [Fact]
    public void A_stored_key_can_still_be_read()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var keys = Directory.CreateDirectory(Path.Join(_former, "keys")).FullName;
        File.WriteAllBytes(Path.Join(keys, "yade_YADE_API_KEY.key"), System.Security.Cryptography.ProtectedData.Protect(
            "synthetic-key"u8.ToArray(), "yade-api-key"u8.ToArray(), System.Security.Cryptography.DataProtectionScope.CurrentUser));

        Assert.Empty(FormerData.Adopt(_former, _data).Problems);

        var store = new ProtectedKeyStore(Path.Join(_data, "keys"));
        Assert.Equal("synthetic-key", store.Read(ProtectedKeyStore.Target("YADE_API_KEY")));
        Assert.Single(Directory.GetFiles(Path.Join(_data, "keys")));
    }

    [Fact]
    public void A_rule_repository_with_the_former_settings_file_keeps_using_it()
    {
        var root = Directory.CreateDirectory(Path.Join(_temp, "repo")).FullName;
        var former = Path.Join(root, "yade.json");
        File.WriteAllText(former, """{ "defaultModel": "model-a" }""");
        Assert.Equal("model-a", RuleConfigFile.Load(root).DefaultModel);

        RuleConfigFile.WriteDefaultModel(root, "model-b");

        Assert.Equal("model-b", (string?)JsonNode.Parse(File.ReadAllText(former))!["defaultModel"]);
        Assert.False(File.Exists(Path.Join(root, YaarConfig.FileName)));

        File.Move(former, Path.Join(root, YaarConfig.FileName));
        Assert.Equal(YaarConfig.FileName, YaarConfig.NameIn(root));
        Assert.Equal("model-b", RuleConfigFile.Load(root).DefaultModel);
    }

    [Fact]
    public void Comments_and_wiki_pages_of_yade_are_recognised()
    {
        Assert.True(ReviewComments.IsYaar("[major | L2] DEMO-001 Title\n\n_YADE · rule DEMO-001_"));
        Assert.True(ReviewComments.IsYaar("[major | L2] DEMO-001 Title\n\n_YAAR · rule DEMO-001_"));
        Assert.True(RuleWiki.IsGenerated(FormerName.WikiMarker));
        Assert.True(RuleWiki.IsGenerated(RuleWiki.Marker + "\n\n# Page"));
        Assert.False(RuleWiki.IsGenerated("# Own page"));
    }
}
