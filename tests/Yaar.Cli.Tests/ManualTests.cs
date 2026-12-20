using System.Text.RegularExpressions;

namespace Yaar.Cli.Tests;

/// <summary>The user manual (docs/manual) stays consistent with itself and with the command line (change add-user-manual).</summary>
public partial class ManualTests
{
    private static readonly string Root = FindRoot();
    private static readonly string ManualFolder = Path.Join(Root, "docs", "manual");

    public static TheoryData<string> Documents()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.EnumerateFiles(ManualFolder, "*.md").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetRelativePath(Root, file));
        }

        data.Add("README.md");
        data.Add(Path.Join("docs", "README.md"));
        data.Add(Path.Join("docs", "development.md"));
        return data;
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Every_relative_link_points_to_an_existing_file(string document)
    {
        var path = Path.Join(Root, document);
        var folder = Path.GetDirectoryName(path)!;
        var broken = Link().Matches(File.ReadAllText(path))
            .Select(m => m.Groups["target"].Value)
            .Where(t => !t.Contains("://", StringComparison.Ordinal) && !t.StartsWith('#') && !t.StartsWith("mailto:", StringComparison.Ordinal))
            .Select(t => t.Split('#')[0])
            .Where(t => !File.Exists(Path.Join(folder, t)) && !Directory.Exists(Path.Join(folder, t)))
            .ToList();

        Assert.Empty(broken);
    }

    [Fact]
    public void Index_lists_every_chapter()
    {
        var index = File.ReadAllText(Path.Join(ManualFolder, "index.md"));
        var chapters = Directory.EnumerateFiles(ManualFolder, "*.md")
            .Select(Path.GetFileName)
            .Where(name => name is not null && Chapter().IsMatch(name))
            .ToList();

        Assert.NotEmpty(chapters);
        Assert.All(chapters, name => Assert.Contains($"]({name})", index, StringComparison.Ordinal));
    }

    [Fact]
    public void Every_screenshot_is_shown_somewhere()
    {
        // The screenshot workflow renders every picture again after a change of the manager (change-docs-automation);
        // a picture that no page shows any more is dead weight and must leave tools/Screenshots too.
        var texts = Directory.EnumerateFiles(ManualFolder, "*.md").Append(Path.Join(Root, "README.md"))
            .Select(File.ReadAllText)
            .ToList();
        var pictures = Directory.EnumerateFiles(Path.Join(ManualFolder, "images"), "*.png")
            .Concat(Directory.EnumerateFiles(Path.Join(Root, "docs", "assets"), "*.png"))
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToList();

        Assert.NotEmpty(pictures);
        Assert.All(pictures, name => Assert.Contains(texts, text => text.Contains(name, StringComparison.Ordinal)));
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Every_yaar_command_exists(string document)
    {
        var usage = CommandLine.Usage.Split('\n').Select(l => l.Replace("Usage:", "", StringComparison.Ordinal).Trim()).Where(l => l.StartsWith("yaar ", StringComparison.Ordinal)).ToList();
        var unknown = new List<string>();
        foreach (Match match in Command().Matches(File.ReadAllText(Path.Join(Root, document))))
        {
            var command = match.Groups["command"].Value;
            var lines = usage.Where(l => l.StartsWith($"yaar {command} ", StringComparison.Ordinal) || l == $"yaar {command}").ToList();
            var sub = match.Groups["sub"];
            if (lines.Count == 0
                || (sub.Success && lines.Any(l => SubCommand().IsMatch(l)) && !lines.Any(l => Regex.IsMatch(l, $@"(?<![\w-]){Regex.Escape(sub.Value)}(?![\w-])"))))
            {
                unknown.Add(match.Value);
            }
        }

        Assert.Empty(unknown);
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }

    [GeneratedRegex(@"\]\((?<target>[^)\s]+)\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"^\d{2}-[a-z0-9-]+\.md$")]
    private static partial Regex Chapter();

    /// <summary>"yaar gym measure", "yaar setup"; not "Programs\yaar to", "trosinde/yaar", "yaar.exe" or "yaar 0.1.0".</summary>
    [GeneratedRegex(@"(?<![\w/\\.-])yaar (?<command>[a-z][a-z-]*)(?: (?<sub>[a-z][a-z-]*))?")]
    private static partial Regex Command();

    /// <summary>A usage line that names a sub-command after the command ("yaar gym measure", "yaar projects [show").</summary>
    [GeneratedRegex(@"^yaar [a-z-]+ \[?[a-z]")]
    private static partial Regex SubCommand();
}
