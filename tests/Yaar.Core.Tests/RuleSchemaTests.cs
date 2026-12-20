using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Yaar.Core.Tests;

public class RuleSchemaTests
{
    private static readonly JsonSchema Schema = JsonSchema.FromFile(Path.Join(Repo.Root, "schemas", "rule.schema.json"));

    public static TheoryData<string> DemoRules() => Files("demo/rules");

    [Theory]
    [MemberData(nameof(DemoRules))]
    public void Demo_rule_front_matter_matches_the_schema(string file)
    {
        var result = Schema.Evaluate(FrontMatter(file), new EvaluationOptions { OutputFormat = OutputFormat.List });

        Assert.True(result.IsValid, $"{file} does not match the schema");
    }

    [Theory]
    [InlineData("unknown-severity.md")]
    [InlineData("unknown-status.md")]
    [InlineData("disabled-but-released.md")]
    public void Invalid_demo_rule_front_matter_is_rejected(string name)
    {
        var file = Repo.Demo("invalid", "rules", "bad", name);

        Assert.False(Schema.Evaluate(FrontMatter(file)).IsValid);
    }

    private static TheoryData<string> Files(string folder)
    {
        var data = new TheoryData<string>();
        foreach (var f in Directory.EnumerateFiles(Path.Join(Repo.Root, folder), "*.md", SearchOption.AllDirectories))
        {
            data.Add(f);
        }

        return data;
    }

    private static JsonElement FrontMatter(string file)
    {
        var lines = File.ReadAllLines(file);
        Assert.Equal("---", lines[0]);
        var end = Array.IndexOf(lines, "---", 1);
        var yaml = string.Join('\n', lines[1..end]);
        var stream = new YamlStream();
        using var reader = new StringReader(yaml);
        stream.Load(reader);
        var json = ToJson(stream.Documents[0].RootNode)!.ToJsonString();
        return JsonDocument.Parse(json).RootElement;
    }

    private static JsonNode? ToJson(YamlNode node) => node switch
    {
        YamlMappingNode map => new JsonObject(map.Children.Select(
            c => KeyValuePair.Create(((YamlScalarNode)c.Key).Value!, ToJson(c.Value)))),
        YamlSequenceNode seq => new JsonArray(seq.Children.Select(ToJson).ToArray()),
        YamlScalarNode { Style: ScalarStyle.Plain, Value: "true" } => JsonValue.Create(true),
        YamlScalarNode { Style: ScalarStyle.Plain, Value: "false" } => JsonValue.Create(false),
        YamlScalarNode scalar => JsonValue.Create(scalar.Value),
        _ => throw new NotSupportedException(),
    };
}
