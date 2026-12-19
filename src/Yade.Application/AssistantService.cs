using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Yade.Application;

/// <summary>What the assistant check found: OpenCode Desktop among the installed programs, <c>opencode</c> on the PATH,
/// and the YADE skills in the skills folder (change add-manager-shell, requirement "OpenCode check").</summary>
public sealed record AssistantInfo(bool OpenCodeDesktop, string? OpenCodeOnPath, int YadeSkills, string SkillsFolder)
{
    public bool OpenCodeFound => OpenCodeDesktop || OpenCodeOnPath is not null;
}

/// <summary>How to open OpenCode in a folder: a link for OpenCode Desktop, or a program to start in its own console
/// window (change add-manager-train, design D5). Neither when OpenCode is missing.</summary>
public sealed record OpenCodeStart(string Folder, string? Url, string? Program)
{
    public bool Possible => Url is not null || Program is not null;
}

/// <summary>Detects OpenCode and the YADE skills. Never downloads or installs anything: the manager only opens
/// <see cref="DownloadUrl"/> in the browser.</summary>
/// <param name="installedPrograms">Display names of the installed programs.</param>
/// <param name="variables">Reads an environment variable (<c>PATH</c>).</param>
/// <param name="skillsFolder">Folder where OpenCode and GitHub Copilot CLI find skills.</param>
public sealed class AssistantService(Func<IEnumerable<string>> installedPrograms, Func<string, string?> variables, string skillsFolder)
{
    /// <summary>The official download page of OpenCode Desktop.</summary>
    public const string DownloadUrl = "https://opencode.ai/download";

    private static readonly string[] OpenCodeFiles = ["opencode.exe", "opencode.cmd", "opencode"];

    /// <summary>The check for the current user: Windows uninstall entries, the process PATH and the default skills
    /// folder.</summary>
    public static AssistantService ForCurrentUser() =>
        new(InstalledProgramNames, Environment.GetEnvironmentVariable, SetupService.DefaultSkillsFolder);

    public AssistantInfo Detect()
    {
        var desktop = installedPrograms().Any(name => name.StartsWith("OpenCode", StringComparison.OrdinalIgnoreCase));
        return new AssistantInfo(desktop, FindOnPath(), CountYadeSkills(skillsFolder), skillsFolder);
    }

    /// <summary>OpenCode Desktop by its project link, else <c>opencode</c> from the PATH started in
    /// <paramref name="folder"/>, else nothing.</summary>
    public OpenCodeStart StartIn(string folder)
    {
        var info = Detect();
        return info.OpenCodeDesktop
            ? new OpenCodeStart(folder, "opencode://open-project?directory=" + Uri.EscapeDataString(folder), null)
            : new OpenCodeStart(folder, null, info.OpenCodeOnPath);
    }

    /// <summary>The prompt for improving a rule with the skill <c>yade-gym-improve</c>.</summary>
    public static string ImprovePrompt(string ruleId, string project) =>
        $"Use the skill yade-gym-improve for rule {ruleId} in project {project}.";

    /// <summary>The prompt for adding the missing test cases of a rule.</summary>
    public static string AddCasesPrompt(string ruleId, string project) =>
        $"Add a synthetic bad and a good test case for rule {ruleId} in project {project} with yade gym add-case.";

    /// <summary>Number of YADE skills (folders <c>yade-*</c> with a <c>SKILL.md</c>) in <paramref name="folder"/>.</summary>
    public static int CountYadeSkills(string folder) =>
        Directory.Exists(folder)
            ? Directory.EnumerateDirectories(folder, "yade-*").Count(d => File.Exists(Path.Join(d, "SKILL.md")))
            : 0;

    private string? FindOnPath()
    {
        var path = variables("PATH") ?? "";
        return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(dir => OpenCodeFiles.Select(name => Path.Join(dir, name)))
            .FirstOrDefault(File.Exists);
    }

    /// <summary>Display names under the uninstall keys of the current user and the machine (Windows only).</summary>
    private static List<string> InstalledProgramNames() =>
        OperatingSystem.IsWindows() ? WindowsProgramNames() : [];

    [SupportedOSPlatform("windows")]
    private static List<string> WindowsProgramNames()
    {
        const string Uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        var names = new List<string>();
        foreach (var key in new[] { Registry.CurrentUser, Registry.LocalMachine }.Select(root => root.OpenSubKey(Uninstall)))
        {
            using (key)
            {
                if (key is not null)
                {
                    names.AddRange(key.GetSubKeyNames().Select(sub => DisplayName(key, sub)).OfType<string>());
                }
            }
        }

        return names;
    }

    [SupportedOSPlatform("windows")]
    private static string? DisplayName(RegistryKey key, string sub)
    {
        using var entry = key.OpenSubKey(sub);
        return entry?.GetValue("DisplayName") as string;
    }
}
