namespace Yade.Application;

/// <summary>What the installer does on a workstation besides copying files (change add-manager-shell, requirement "One
/// installer for manager and command line"): the installation folder on the user's PATH and the YADE skills where
/// OpenCode and GitHub Copilot CLI find them; both undone on uninstall. The data folder is never touched.</summary>
/// <param name="readUserPath">Reads the user's PATH.</param>
/// <param name="writeUserPath">Writes the user's PATH.</param>
public sealed class InstallService(Func<string?> readUserPath, Action<string> writeUserPath)
{
    /// <summary>The user's PATH in the Windows environment of the current user.</summary>
    public static InstallService ForCurrentUser() => new(
        () => Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User),
        path => Environment.SetEnvironmentVariable("PATH", path, EnvironmentVariableTarget.User));

    /// <summary>True when the user's PATH contains <paramref name="folder"/>.</summary>
    public bool PathContains(string folder) => Entries().Any(e => Same(e, folder));

    /// <summary>Appends <paramref name="folder"/> once; false when it was there already.</summary>
    public bool AddToPath(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        if (PathContains(folder))
        {
            return false;
        }

        var path = readUserPath() ?? "";
        writeUserPath(path.Length == 0 ? folder : path.TrimEnd(';') + ";" + folder);
        return true;
    }

    /// <summary>Removes every entry equal to <paramref name="folder"/>; false when there was none.</summary>
    public bool RemoveFromPath(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var entries = Entries().ToList();
        var kept = entries.Where(e => !Same(e, folder)).ToList();
        if (kept.Count == entries.Count)
        {
            return false;
        }

        writeUserPath(string.Join(';', kept));
        return true;
    }

    /// <summary>Copies the skills of the package into the skills folder (retired YADE skills are removed).</summary>
    public static int InstallSkills(string source, string target)
    {
        var count = 0;
        SetupService.InstallSkills(source, target, skill =>
        {
            if (!skill.Removed)
            {
                count++;
            }
        });
        return count;
    }

    /// <summary>Removes the YADE skills (folders <c>yade-*</c>) from <paramref name="target"/>; other skills stay.</summary>
    public static int RemoveSkills(string target)
    {
        if (!Directory.Exists(target))
        {
            return 0;
        }

        var removed = 0;
        foreach (var dir in Directory.EnumerateDirectories(target, "yade-*"))
        {
            Directory.Delete(dir, recursive: true);
            removed++;
        }

        return removed;
    }

    private IEnumerable<string> Entries() =>
        (readUserPath() ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool Same(string entry, string folder) =>
        entry.TrimEnd('\\', '/').Equals(folder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
}
