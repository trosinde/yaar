using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Yade.Application;

/// <summary>What the assistant check found: OpenCode Desktop among the installed programs, <c>opencode</c> on the PATH,
/// and the YADE skills in the skills folder (change add-manager-shell, requirement "OpenCode check").</summary>
public sealed record AssistantInfo(bool OpenCodeDesktop, string? OpenCodeOnPath, int YadeSkills, string SkillsFolder)
{
    public bool OpenCodeFound => OpenCodeDesktop || OpenCodeOnPath is not null;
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
