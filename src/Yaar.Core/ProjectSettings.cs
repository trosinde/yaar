using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yaar.Core;

/// <summary>A project of the user: the repository to review and its rule repository.</summary>
/// <param name="Repository">Azure DevOps repository URL of the code.</param>
/// <param name="Rules">Local folder of the rule repository.</param>
/// <param name="Branch">Target branch: only pull requests into it are reviewed; null means the repository's default.</param>
/// <param name="RulesRepository">Git URL of the rule repository, when it was cloned by YAAR.</param>
/// <param name="RulesBranch">Branch of the rule repository whose rules apply; null means the folder's current branch.</param>
public sealed record Project(
    string Name, string Repository, string Rules, string? Branch = null, string? RulesRepository = null, string? RulesBranch = null);

/// <summary>The user's projects, file <c>projects.json</c> on the local machine, never in a repository.</summary>
public static class ProjectSettings
{
    public const string FileName = "projects.json";
    public const string EnvironmentVariable = "YAAR_PROJECTS";

    /// <summary>Option, else <c>YAAR_PROJECTS</c>, else <c>projects.json</c> in the local application data folder.</summary>
    public static string ResolvePath(string? option, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return !string.IsNullOrWhiteSpace(option) ? option
            : environment(EnvironmentVariable) is { Length: > 0 } fromEnvironment ? fromEnvironment
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yaar", FileName);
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
                    p["branch"]?.GetValue<string>(),
                    p["rulesRepository"]?.GetValue<string>(),
                    p["rulesBranch"]?.GetValue<string>()))
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList() ?? [];
        }
        catch (Exception ex) when (ex is JsonException or NullReferenceException or InvalidOperationException)
        {
            throw new InvalidOperationException(
                $"{file}: expected {{ \"projects\": [ {{ \"name\", \"repository\", \"branch\", \"rules\", \"rulesRepository\", \"rulesBranch\" }} ] }}", ex);
        }
    }

    public static Project Find(string file, string name)
    {
        var projects = Load(file);
        return projects.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException(projects.Count == 0
                ? $"no projects in {file}; add one with yaar projects add"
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
            var item = new JsonObject { ["name"] = project.Name, ["repository"] = project.Repository };
            if (project.Branch is not null)
            {
                item["branch"] = project.Branch;
            }

            item["rules"] = project.Rules;
            if (project.RulesRepository is not null)
            {
                item["rulesRepository"] = project.RulesRepository;
            }

            if (project.RulesBranch is not null)
            {
                item["rulesBranch"] = project.RulesBranch;
            }

            array.Add(item);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        SharedFile.WriteText(file, new JsonObject { ["projects"] = array }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}
