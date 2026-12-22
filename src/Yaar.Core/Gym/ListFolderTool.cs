using System.Globalization;
using System.Text;
using System.Text.Json;
using Yaar.Core.Models;

namespace Yaar.Core.Gym;

/// <summary>Read tool <c>list_folder(path)</c>: the names directly in one folder (change add-list-folder). Only a rule that names the tool
/// gets it, so prompt, cost and measurements of all other rules stay as they are.</summary>
/// <param name="list">Names in a folder, folders with a trailing <c>/</c>; null when there is no such folder.</param>
public sealed class ListFolderTool(Func<string, IReadOnlyList<string>?> list) : IReadTool
{
    public const int MaxEntries = 200;

    /// <summary>Name of the tool, and the word a rule uses to ask for it.</summary>
    public const string ToolName = "list_folder";

    public string Name => ToolName;

    public string Description => "List the names of the files and folders directly in one folder. Folders end with /.";

    public string ParametersSchema => """
        {
          "type": "object",
          "properties": {
            "path": { "type": "string", "description": "Folder relative to the repository root; . is the root" }
          },
          "required": ["path"]
        }
        """;

    /// <summary>One name per line, folders first, at most <see cref="MaxEntries"/>; a last line says how many are missing.</summary>
    public string Execute(JsonElement arguments)
    {
        var path = arguments.TryGetProperty("path", out var p) && p.ValueKind == JsonValueKind.String
            ? p.GetString()!
            : throw new ArgumentException("path is required");
        var names = list(path) ?? throw new ArgumentException($"folder not found: {path}");
        var result = new StringBuilder();
        foreach (var name in names.OrderBy(n => n.EndsWith('/') ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).Take(MaxEntries))
        {
            // A name may hold a line break; one entry stays one line.
            result.Append(string.Concat(name.Select(c => char.IsControl(c) ? '?' : c))).Append('\n');
        }

        if (names.Count > MaxEntries)
        {
            result.Append(string.Create(CultureInfo.InvariantCulture, $"… {names.Count - MaxEntries} more, not shown\n"));
        }

        return result.ToString();
    }

    /// <summary>Folder path without <c>./</c> and slashes at the ends; empty for the root.</summary>
    internal static string NormalizeFolder(string folder)
    {
        var normalized = CaseInput.Normalize(folder).TrimEnd('/');
        return normalized == "." ? "" : normalized;
    }

    /// <summary>Names directly in <paramref name="folder"/> among <paramref name="files"/>; null when no file lies below it.</summary>
    internal static IReadOnlyList<string>? Of(IEnumerable<string> files, string folder)
    {
        var normalized = NormalizeFolder(folder);
        var prefix = normalized.Length == 0 ? "" : normalized + "/";
        var names = files.Where(f => f.StartsWith(prefix, StringComparison.Ordinal))
            .Select(f => f[prefix.Length..])
            .Select(f => f.IndexOf('/', StringComparison.Ordinal) is var slash and >= 0 ? f[..(slash + 1)] : f)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return names.Count == 0 ? null : names;
    }
}
