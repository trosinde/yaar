using System.Text.Json;
using Yaar.Core.Cache;
using Yaar.Core.Gym;

namespace Yaar.Core.Tests;

public sealed class ChangeDiffTests : IDisposable
{
    private const string Connection = """<mxCell id="bad" edge="1" parent="1" source="worker" target="shop"/>""";

    private readonly TempRoot _temp = new();
    private readonly GitRunner _git = new();

    public ChangeDiffTests()
    {
        _git.Check(_temp.Root, "init", "--quiet", "-b", "main");
        _git.Check(_temp.Root, "config", "user.name", "YAAR Test");
        _git.Check(_temp.Root, "config", "user.email", "test@example.local");
        _git.Check(_temp.Root, "config", "commit.gpgsign", "false");
    }

    public void Dispose() => _temp.Dispose();

    private string Commit(byte[] picture)
    {
        File.WriteAllBytes(Path.Join(_temp.Root, "context.png"), picture);
        _git.Check(_temp.Root, "add", "--all");
        _git.Check(_temp.Root, "commit", "--quiet", "-m", "picture");
        return _git.Check(_temp.Root, "rev-parse", "HEAD");
    }

    [Fact]
    public void A_new_connection_stands_in_the_diff_with_the_whole_diagram_around_it()
    {
        var before = Commit(DiagramPng.Text(DiagramPng.File(DiagramPng.Model())));
        var after = Commit(DiagramPng.Text(DiagramPng.File(DiagramPng.Model(Connection))));

        var diff = new ChangeDiff(_git, _temp.Root, before, after).Of(["context.png"]);

        Assert.Contains("Binary files", diff, StringComparison.Ordinal);
        Assert.EndsWith("--- a/context.png\n+++ b/context.png\n@@ -1,6 +1,7 @@\n " + DrawioPng.Title + "\n page [Context]\n   box [Order Worker] in [Shop]\n"
            + "   cylinder3 [Orders]\n   swimlane [Shop]\n   connection [Order Worker] -> [Orders]: writes\n+  connection [Order Worker] -> [Shop]\n",
            diff, StringComparison.Ordinal);
    }

    [Fact]
    public void A_moved_box_adds_nothing_to_the_diff()
    {
        var before = Commit(DiagramPng.Text(DiagramPng.Model(x: 10)));
        var after = Commit(DiagramPng.Text(DiagramPng.Model(x: 500)));

        Assert.DoesNotContain("@@", new ChangeDiff(_git, _temp.Root, before, after).Of(["context.png"]), StringComparison.Ordinal);
    }

    [Fact]
    public void New_and_deleted_pictures_name_dev_null()
    {
        Assert.StartsWith("--- /dev/null\n+++ b/a.png\n@@ -0,0 +1,1 @@\n+x\n", ChangeDiff.Text("a.png", null, "x\n"), StringComparison.Ordinal);
        Assert.StartsWith("--- a/a.png\n+++ /dev/null\n@@ -1,1 +0,0 @@\n-x\n", ChangeDiff.Text("a.png", "x\n", null), StringComparison.Ordinal);
        Assert.Equal("", ChangeDiff.Text("a.png", null, null));
    }

    [Fact]
    public void The_read_tool_gives_the_diagram_or_says_that_there_is_none()
    {
        var with = Commit(DiagramPng.Text(DiagramPng.Model()));
        var without = Commit(DiagramPng.Png("tEXt", [65, 0, 66]));
        using var arguments = JsonDocument.Parse("""{"path":"context.png"}""");
        string Read(string commit) => new ReadFileTool(new CommitFiles(_git, _temp.Root, commit).Read).Execute(arguments.RootElement);

        Assert.StartsWith("1: " + DrawioPng.Title + "\n2:   box [Order Worker] in [Shop]\n", Read(with), StringComparison.Ordinal);
        Assert.Equal("1: " + DrawioPng.NoDiagram + "\n", Read(without));
        Assert.Null(new CommitFiles(_git, _temp.Root, with).Read("missing.png"));
    }
}
