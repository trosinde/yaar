using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yade.Core;

/// <summary>A project of the user: the repository to review and its rule repository.</summary>
/// <param name="Repository">Azure DevOps repository URL of the code.</param>
/// <param name="Rules">Local folder of the rule repository.</param>
/// <param name="Folder">Optional local clone of the repository to review.</param>
/// <param name="Branch">Optional branch to review.</param>
public sealed record Project(string Name, string Repository, string Rules, string? Folder = null, string? Branch = null);

/// <summary>The user's projects, file <c>projects.json</c> on the local machine, never in a repository.</summary>
public static class ProjectSettings
{
    public const string FileName = "projects.json";
    public const string EnvironmentVariable = "YADE_PROJECTS";

    /// <summary>Option, else <c>YADE_PROJECTS</c>, else <c>projects.json</c> in the local application data folder.</summary>
    public static string ResolvePath(string? option, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return !string.IsNullOrWhiteSpace(option) ? option
            : environment(EnvironmentVariable) is { Length: > 0 } fromEnvironment ? fromEnvironment
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yade", FileName);
    }

    public static IReadOnlyList<Project> Load(string file)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        if (!File.Exists(file))
        {
            return [];
        }

        try
        {
            var json = JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
            return json?["projects"]?.AsArray()
                .Select(p => new Project(
                    p!["name"]!.GetValue<string>(),
                    p["repository"]!.GetValue<string>(),
                    p["rules"]!.GetValue<string>(),
                    p["folder"]?.GetValue<string>(),
                    p["branch"]?.GetValue<string>()))
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList() ?? [];
        }
        catch (Exception ex) when (ex is JsonException or NullReferenceException or InvalidOperationException)
        {
            throw new InvalidOperationException(
                $"{file}: expected {{ \"projects\": [ {{ \"name\", \"repository\", \"rules\" }} ] }}", ex);
        }
    }

    public static Project Find(string file, string name)
    {
        var projects = Load(file);
        return projects.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException(projects.Count == 0
                ? $"no projects in {file}; add one with yade projects add"
                : $"unknown project '{name}'; known: {string.Join(", ", projects.Select(p => p.Name))}");
    }

    /// <summary>Adds or replaces a project by name.</summary>
    public static void Save(string file, Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var projects = Load(file).Where(p => !p.Name.Equals(project.Name, StringComparison.OrdinalIgnoreCase)).Append(project);
        Write(file, projects);
    }

    public static bool Remove(string file, string name)
    {
        var projects = Load(file);
        var rest = projects.Where(p => !p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (rest.Count == projects.Count)
        {
            return false;
        }

        Write(file, rest);
        return true;
    }

    private static void Write(string file, IEnumerable<Project> projects)
    {
        var array = new JsonArray();
        foreach (var project in projects.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            var item = new JsonObject { ["name"] = project.Name, ["repository"] = project.Repository, ["rules"] = project.Rules };
            if (project.Folder is not null)
            {
                item["folder"] = project.Folder;
            }

            if (project.Branch is not null)
            {
                item["branch"] = project.Branch;
            }

            array.Add(item);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file, new JsonObject { ["projects"] = array }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}
