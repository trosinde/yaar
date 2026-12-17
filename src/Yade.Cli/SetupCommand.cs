using System.Reflection;
using System.Text.Json.Nodes;
using Yade.Core;
using Yade.Core.Models;
using Yade.Core.Review;

namespace Yade.Cli;

/// <summary><c>yade setup</c>: skills for OpenCode and Copilot CLI, model settings, first project, PATH
/// (change add-release, decision 26). A first step; later the tray manager does this.</summary>
internal static class SetupCommand
{
    private static readonly string[] Options = ["--skills-dir", "--models-file", "--projects-file", "--skills-source"];

    /// <summary>Folder both OpenCode and Copilot CLI read personal skills from.</summary>
    public static string DefaultSkillsFolder =>
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agents", "skills");

    /// <summary>Runs <c>yade setup</c>; returns the exit code, or null for unknown options.</summary>
    public static int? Run(string[] args, TextWriter output, TextReader input, Func<string, string?> environment)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        var addToPath = true;
        for (var i = 0; i < args.Length; i++)
        {
            if (Array.IndexOf(Options, args[i]) >= 0 && i + 1 < args.Length)
            {
                options[args[i]] = args[++i];
            }
            else if (args[i] == "--no-path")
            {
                addToPath = false;
            }
            else
            {
                return null;
            }
        }

        try
        {
            output.WriteLine($"YADE {Version} setup");
            InstallSkills(options.GetValueOrDefault("--skills-source") ?? Path.Join(AppContext.BaseDirectory, "skills"),
                options.GetValueOrDefault("--skills-dir") ?? DefaultSkillsFolder, output);
            ModelSettingsFile(ModelSettings.ResolvePath(options.GetValueOrDefault("--models-file"), environment), output, input);
            FirstProject(ProjectSettings.ResolvePath(options.GetValueOrDefault("--projects-file"), environment), output, input);
            if (addToPath)
            {
                AddToPath(output, input);
            }

            output.WriteLine("Done. Open OpenCode or Copilot CLI and ask: \"show my YADE projects\". Step by step: docs/try-it.md.");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    public static string Version =>
        typeof(SetupCommand).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";

    internal static void InstallSkills(string source, string target, TextWriter output)
    {
        if (!Directory.Exists(source))
        {
            throw new InvalidOperationException($"skills not found next to yade: {source}");
        }

        foreach (var skill in Directory.EnumerateDirectories(source).Where(d => File.Exists(Path.Join(d, "SKILL.md"))).Order(StringComparer.Ordinal))
        {
            var folder = Path.Join(target, Path.GetFileName(skill));
            Directory.CreateDirectory(folder);
            File.Copy(Path.Join(skill, "SKILL.md"), Path.Join(folder, "SKILL.md"), overwrite: true);
            output.WriteLine($"Skill {Path.GetFileName(skill)} -> {folder}");
        }
    }

    private static void ModelSettingsFile(string file, TextWriter output, TextReader input)
    {
        if (File.Exists(file))
        {
            output.WriteLine($"Model settings: {file} (kept)");
            return;
        }

        output.Write("Model endpoint URL in the OpenAI format (e.g. https://llm.example.local/v1), empty to skip: ");
        var url = input.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(url))
        {
            output.WriteLine();
            output.WriteLine($"Model settings skipped; create {file} later (docs/model-access.md).");
            return;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0)
        {
            throw new ArgumentException("model endpoint: expected an http or https URL without credentials");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        var json = new JsonObject
        {
            ["baseUrl"] = url,
            ["apiKeyEnv"] = ModelSettings.DefaultKeyVariable,
            ["prices"] = new JsonObject(),
        };
        File.WriteAllText(file, json.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        output.WriteLine($"Model settings written: {file}. Add prices per model there; store the key with: yade models key set");
    }

    private static void FirstProject(string file, TextWriter output, TextReader input)
    {
        if (ProjectSettings.Load(file).Count > 0)
        {
            output.WriteLine($"Projects: {file} (kept; yade projects lists them)");
            return;
        }

        output.Write("First project name, empty to skip: ");
        var name = input.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            output.WriteLine();
            output.WriteLine("Project skipped; add one later with: yade projects add <name> --repo <url> --rules <folder>");
            return;
        }

        output.Write("Azure DevOps repository URL (https://<server>/<collection>/<project>/_git/<repo>): ");
        var repo = input.ReadLine()?.Trim() ?? "";
        _ = AzureDevOpsRepo.Parse(repo);
        output.Write("Rule repository folder: ");
        var rules = Path.GetFullPath(input.ReadLine()?.Trim() ?? "");
        if (!Directory.Exists(rules))
        {
            throw new InvalidOperationException($"rule repository folder not found: {rules}");
        }

        ProjectSettings.Save(file, new Project(name, repo, rules));
        output.WriteLine($"Project '{name}' saved in {file}.");
    }

    private static void AddToPath(TextWriter output, TextReader input)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var folder = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var path = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "";
        if (path.Split(';').Any(p => p.TrimEnd(Path.DirectorySeparatorChar).Equals(folder, StringComparison.OrdinalIgnoreCase)))
        {
            output.WriteLine($"PATH already contains {folder}");
            return;
        }

        output.Write($"Add {folder} to your PATH so the skills can run yade? [y/N] ");
        if (input.ReadLine()?.Trim().ToUpperInvariant() is "Y" or "YES")
        {
            Environment.SetEnvironmentVariable("PATH", path.Length == 0 ? folder : path.TrimEnd(';') + ";" + folder, EnvironmentVariableTarget.User);
            output.WriteLine("PATH updated; open a new terminal.");
        }
        else
        {
            output.WriteLine();
        }
    }
}
