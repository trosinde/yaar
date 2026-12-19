using System.Runtime.Versioning;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace Yade.Application;

/// <summary>What the assistant check found: OpenCode Desktop among the installed programs, <c>opencode</c> on the PATH,
/// and the YADE skills in the skills folder (change add-manager-shell, requirement "OpenCode check").</summary>
public sealed record AssistantInfo(bool OpenCodeDesktop, string? OpenCodeOnPath, int YadeSkills, string SkillsFolder)
{
    public bool OpenCodeFound => OpenCodeDesktop || OpenCodeOnPath is not null;
}

/// <summary>How the user wants OpenCode to be opened (change add-opencode-settings).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OpenCodeWay>))]
public enum OpenCodeWay
{
    /// <summary>The own path when there is one, else Desktop, else <c>opencode</c> from the PATH.</summary>
    Automatic,

    /// <summary>OpenCode Desktop with the link for a new session, which takes the prompt along.</summary>
    Desktop,

    /// <summary>OpenCode Desktop with the older link that only opens the folder.</summary>
    DesktopFolder,

    /// <summary>The program at the own path, or <c>opencode</c> from the PATH.</summary>
    Program,
}

/// <summary>How to open OpenCode in a folder: a link for OpenCode Desktop, or a program to start in its own console
/// window (change add-manager-train, design D5). Neither when OpenCode is missing.</summary>
/// <param name="HasPrompt">The link carries the prompt.</param>
public sealed record OpenCodeStart(string Folder, string? Url, string? Program, bool HasPrompt = false)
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

    /// <summary>The program the user named in Settings › OpenCode when the search finds nothing (owner test 19.12.2026);
    /// it is started in the rule folder like <c>opencode</c> from the PATH.</summary>
    public string? OwnPath { get; set; }

    /// <summary>How to open OpenCode; chosen in the setup assistant or Settings › OpenCode.</summary>
    public OpenCodeWay Way { get; set; }

    public AssistantInfo Detect()
    {
        if (OwnPath is { Length: > 0 } own && File.Exists(own))
        {
            return new AssistantInfo(false, own, CountYadeSkills(skillsFolder), skillsFolder);
        }

        var desktop = installedPrograms().Any(IsOpenCode);
        return new AssistantInfo(desktop, FindOnPath(), CountYadeSkills(skillsFolder), skillsFolder);
    }

    /// <summary>True for every name that contains "opencode" in any case: installers name the program "OpenCode",
    /// "opencode" or "@opencode-ai/desktop", depending on version and on whether it was installed without admin rights
    /// (owner test 19.12.2026).</summary>
    public static bool IsOpenCode(string name) =>
        name is not null && name.Contains("opencode", StringComparison.OrdinalIgnoreCase);

    /// <summary>Where <see cref="Detect"/> looks; shown when nothing is found.</summary>
    public const string SearchedPlaces =
        "the opencode:// link, the installed programs (per user and per machine), %LOCALAPPDATA%\\Programs and the PATH";

    /// <summary>Longest link with a prompt: Windows cuts or refuses links of more than about 2000 characters.</summary>
    private const int LongestLink = 2000;

    /// <summary>OpenCode Desktop by its link, else the own path or <c>opencode</c> from the PATH started in
    /// <paramref name="folder"/>, else nothing; or exactly the way the user chose (<see cref="Way"/>).</summary>
    public OpenCodeStart StartIn(string folder, string? prompt = null)
    {
        var info = Detect();
        var way = Way != OpenCodeWay.Automatic ? Way : info.OpenCodeDesktop ? OpenCodeWay.Desktop : OpenCodeWay.Program;
        if (way == OpenCodeWay.Program)
        {
            return new OpenCodeStart(folder, null, info.OpenCodeOnPath);
        }

        var directory = "directory=" + Uri.EscapeDataString(folder);
        if (way == OpenCodeWay.DesktopFolder)
        {
            return new OpenCodeStart(folder, "opencode://open-project?" + directory, null);
        }

        var link = "opencode://new-session?" + directory;
        var full = prompt is null ? link : link + "&prompt=" + Uri.EscapeDataString(prompt);
        return prompt is not null && full.Length <= LongestLink
            ? new OpenCodeStart(folder, full, null, HasPrompt: true)
            : new OpenCodeStart(folder, link, null);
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

    /// <summary>Display names under the uninstall keys of the current user and the machine (64- and 32-bit view), the
    /// registered <c>opencode://</c> link and program folders under <c>%LOCALAPPDATA%\Programs</c> (Windows only). The
    /// link is what the manager uses to open OpenCode Desktop, so it is the surest sign.</summary>
    private static List<string> InstalledProgramNames() =>
        OperatingSystem.IsWindows() ? WindowsProgramNames() : [];

    [SupportedOSPlatform("windows")]
    private static List<string> WindowsProgramNames()
    {
        string[] uninstall =
        [
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
            @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
        ];
        var names = new List<string>();
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            foreach (var path in uninstall)
            {
                using var key = root.OpenSubKey(path);
                if (key is not null)
                {
                    names.AddRange(key.GetSubKeyNames().Select(sub => DisplayName(key, sub)).OfType<string>());
                }
            }

            using var link = root.OpenSubKey(@"Software\Classes\opencode");
            if (link is not null)
            {
                names.Add("opencode:// link");
            }
        }

        var programs = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        if (Directory.Exists(programs))
        {
            names.AddRange(Directory.EnumerateDirectories(programs).Select(Path.GetFileName).OfType<string>());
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
