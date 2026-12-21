using System.Globalization;
using System.IO.Compression;

namespace Yaar.Application;

/// <summary>One side of an assistant card: where the YAAR skills go and whether they are there.</summary>
/// <param name="Folder">The skills folder this side reads; null for Claude Desktop, which takes skills as zip files.</param>
/// <param name="Installed">YAAR skills (<c>yaar-*</c> with a <c>SKILL.md</c>) in the folder.</param>
/// <param name="Shipped">YAAR skills of this installation.</param>
/// <param name="UpToDate">Every shipped skill is there with the same text.</param>
/// <param name="Note">What else to know, e.g. that another side shares the folder.</param>
public sealed record AssistantSide(string Name, string? Folder, int Installed, int Shipped, bool UpToDate, string? Note)
{
    /// <summary>"set up", "update", "not set up" or "zip".</summary>
    public string State => Folder is null ? "zip" : Installed == 0 ? "not set up" : UpToDate ? "set up" : "update";
}

/// <summary>One AI assistant with its command-line and desktop side (change add-assistant-setup).</summary>
public sealed record AssistantCard(string Tool, AssistantSide Cli, AssistantSide Desktop);

/// <summary>The page "AI assistants" (change add-assistant-setup, decision 121): sets up the YAAR skills where Claude, GitHub
/// Copilot and OpenCode read personal skills. Changes only folders <c>yaar-*</c>; never a configuration file of a tool.
/// Folders from the tools' documentation: OpenCode <c>~/.agents/skills</c>, Claude Code <c>~/.claude/skills</c>, GitHub
/// Copilot CLI and VS Code <c>~/.copilot/skills</c>; Claude Desktop takes a skill as a zip file.</summary>
/// <param name="home">The user's home folder.</param>
/// <param name="shipped">The skills of this installation (next to <c>yaar</c>).</param>
public sealed class AssistantSetupService(string home, string shipped)
{
    public const string TestQuestion = "Which YAAR skills do you know? List their names.";

    /// <summary>The service for the current user and the skills next to the program.</summary>
    public static AssistantSetupService ForCurrentUser() =>
        new(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Path.Join(AppContext.BaseDirectory, "skills"));

    public string OpenCodeFolder => Path.Join(home, ".agents", "skills");

    public string ClaudeFolder => Path.Join(home, ".claude", "skills");

    public string CopilotFolder => Path.Join(home, ".copilot", "skills");

    /// <summary>The three cards with the state of every side.</summary>
    public IReadOnlyList<AssistantCard> Cards() =>
    [
        new("Claude",
            Side("Claude Code", ClaudeFolder, "OpenCode reads this folder too."),
            new AssistantSide("Claude Desktop", null, 0, Skills().Count, false, "Claude Desktop has no skills folder: save the skills as zip files and add each one as a skill in Claude.")),
        new("GitHub Copilot",
            Side("Copilot CLI", CopilotFolder, "The Copilot CLI also reads the OpenCode folder."),
            Side("VS Code", CopilotFolder, "Same folder as the Copilot CLI; agent mode of GitHub Copilot.")),
        new("OpenCode",
            Side("OpenCode", OpenCodeFolder, null),
            Side("OpenCode Desktop", OpenCodeFolder, "Same folder as the command line.")),
    ];

    /// <summary>Copies the shipped skills into <paramref name="folder"/>; only <c>yaar-*</c> folders change, retired YAAR
    /// skills are removed. Returns the number of skills.</summary>
    public int SetUp(string folder)
    {
        RequireKnown(folder);
        return InstallService.InstallSkills(shipped, folder);
    }

    /// <summary>After an update: brings the shipped skills to every folder that has YAAR skills already, and always to the
    /// OpenCode folder (the setup's default). Returns the folders written.</summary>
    public IReadOnlyList<string> UpdateWhereSetUp()
    {
        var written = new List<string>();
        foreach (var folder in new[] { OpenCodeFolder, ClaudeFolder, CopilotFolder })
        {
            if (folder == OpenCodeFolder || AssistantService.CountYaarSkills(folder) > 0)
            {
                InstallService.InstallSkills(shipped, folder);
                written.Add(folder);
            }
        }

        return written;
    }

    /// <summary>Removes the YAAR skills from every assistant folder (uninstall); other skills stay.</summary>
    public int RemoveEverywhere() => InstallService.RemoveSkills(OpenCodeFolder) + InstallService.RemoveSkills(ClaudeFolder) + InstallService.RemoveSkills(CopilotFolder);

    /// <summary>Removes the YAAR skills from <paramref name="folder"/>; other skills stay.</summary>
    public int Remove(string folder)
    {
        RequireKnown(folder);
        return InstallService.RemoveSkills(folder);
    }

    /// <summary>Writes one zip file per shipped skill into <paramref name="target"/> (for Claude Desktop); returns the files.</summary>
    public IReadOnlyList<string> SaveZips(string target)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        Directory.CreateDirectory(target);
        var files = new List<string>();
        foreach (var skill in Skills())
        {
            var zip = Path.Join(target, Path.GetFileName(skill) + ".zip");
            if (File.Exists(zip))
            {
                File.Delete(zip);
            }

            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                foreach (var file in Directory.EnumerateFiles(skill, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                {
                    archive.CreateEntryFromFile(file, Path.GetFileName(skill) + "/" + Path.GetRelativePath(skill, file).Replace('\\', '/'));
                }
            }

            files.Add(zip);
        }

        return files;
    }

    /// <summary>A PowerShell command that copies the skills into <paramref name="folder"/>; no key, token or project name.</summary>
    public string Command(string folder) =>
        string.Create(CultureInfo.InvariantCulture,
            $"New-Item -ItemType Directory -Force \"{folder}\" | Out-Null; Copy-Item -Recurse -Force \"{Path.Join(shipped, "yaar-*")}\" \"{folder}\"");

    /// <summary>The prompt to paste into the assistant: copy the skills, then answer the test question.</summary>
    public string SetupPrompt(string folder) =>
        string.Create(CultureInfo.InvariantCulture,
            $"Copy every folder whose name starts with yaar- from \"{shipped}\" into \"{folder}\", replacing older copies and leaving all other folders alone. Then reload your skills and answer: {TestQuestion}");

    private AssistantSide Side(string name, string folder, string? note)
    {
        var skills = Skills();
        var installed = AssistantService.CountYaarSkills(folder);
        var upToDate = skills.Count > 0 && skills.All(s =>
        {
            var copy = Path.Join(folder, Path.GetFileName(s), "SKILL.md");
            return File.Exists(copy) && File.ReadAllText(copy) == File.ReadAllText(Path.Join(s, "SKILL.md"));
        });
        return new AssistantSide(name, folder, installed, skills.Count, upToDate, note);
    }

    private List<string> Skills() =>
        Directory.Exists(shipped)
            ? [.. Directory.EnumerateDirectories(shipped, "yaar-*").Where(d => File.Exists(Path.Join(d, "SKILL.md"))).Order(StringComparer.Ordinal)]
            : [];

    /// <summary>Only the folders of the cards; never a path from elsewhere.</summary>
    private void RequireKnown(string folder)
    {
        if (!new[] { OpenCodeFolder, ClaudeFolder, CopilotFolder }.Contains(folder, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"{folder} is not a skills folder of an assistant", nameof(folder));
        }
    }
}
