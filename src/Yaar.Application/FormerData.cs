using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Models;

namespace Yaar.Application;

/// <summary>What <see cref="FormerData.Adopt()"/> did: the entries it moved, and what stayed behind and why.</summary>
public sealed record AdoptedData(IReadOnlyList<string> Moved, IReadOnlyList<string> Problems)
{
    /// <summary>"taken over from YADE: projects.json, keys".</summary>
    public string Summary => "taken over from YADE: " + string.Join(", ", Moved);

    /// <summary>What the diagnostic log says; empty when nothing happened.</summary>
    public IReadOnlyList<string> Lines => Moved.Count > 0 ? [Summary, .. Problems] : Problems;
}

/// <summary>Takes over projects, settings, keys, reviews and rule folders of an installed YADE (change rename-to-yaar,
/// decision 94). Every entry is moved once and only when YAAR has none of that name, so it can run at every start; what
/// is in use now is moved at the next start. The repository cache and the logs stay: the cache is downloaded again.</summary>
public static class FormerData
{
    private const string RulesFolder = "rules";
    private static readonly string[] Entries =
        [RulesFolder, ProjectSettings.FileName, ModelSettings.FileName, "manager.json", PostingStore.FileName, "keys", "reviews", "stats", "gym-runs", "discovery"];

    private static readonly JsonDocumentOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    private static string LocalData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    /// <summary>The data folder of YADE exists on this computer.</summary>
    public static bool Exists => Directory.Exists(Path.Join(LocalData, FormerName.DataFolder));

    /// <summary>Takes over the data of the current user.</summary>
    public static AdoptedData Adopt() => Adopt(Path.Join(LocalData, FormerName.DataFolder), Path.Join(LocalData, "yaar"));

    /// <summary>Moves the known entries from <paramref name="former"/> to <paramref name="data"/>.</summary>
    public static AdoptedData Adopt(string former, string data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(former);
        ArgumentException.ThrowIfNullOrWhiteSpace(data);
        var moved = new List<string>();
        var problems = new List<string>();
        if (!Directory.Exists(former))
        {
            return new AdoptedData(moved, problems);
        }

        foreach (var entry in Entries)
        {
            Try(entry, problems, () =>
            {
                if (Move(Path.Join(former, entry), Path.Join(data, entry)))
                {
                    moved.Add(entry);
                }
            });
        }

        if (moved.Count > 0)
        {
            Try(ProjectSettings.FileName, problems, () => PointToMovedRules(former, data));
            Try(ModelSettings.FileName, problems, () => KeepKeyVariable(Path.Join(data, ModelSettings.FileName)));
            Try("keys", problems, () => new ProtectedKeyStore(Path.Join(data, "keys")).AdoptFormer());
        }

        return new AdoptedData(moved, problems);
    }

    private static bool Move(string from, string to)
    {
        if (File.Exists(to) || Directory.Exists(to))
        {
            return false;
        }

        if (File.Exists(from))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Move(from, to);
            return true;
        }

        if (Directory.Exists(from))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            Directory.Move(from, to);
            return true;
        }

        return false;
    }

    /// <summary>Rule folders YADE cloned lie below its data folder; the projects point to where they are now.</summary>
    private static void PointToMovedRules(string former, string data)
    {
        var file = Path.Join(data, ProjectSettings.FileName);
        var old = Path.GetFullPath(Path.Join(former, RulesFolder)) + Path.DirectorySeparatorChar;
        foreach (var project in ProjectSettings.Load(file))
        {
            var rules = Path.GetFullPath(project.Rules);
            if (!rules.StartsWith(old, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var now = Path.Join(data, RulesFolder, rules[old.Length..]);
            if (Directory.Exists(now))
            {
                ProjectSettings.Save(file, project with { Rules = now });
            }
        }
    }

    /// <summary>A settings file without <c>apiKeyEnv</c> meant the variable of YADE; now it says so.</summary>
    private static void KeepKeyVariable(string file)
    {
        if (!File.Exists(file)
            || JsonNode.Parse(File.ReadAllText(file), documentOptions: Lenient) is not JsonObject json
            || json.ContainsKey("apiKeyEnv"))
        {
            return;
        }

        json["apiKeyEnv"] = FormerName.KeyVariable;
        File.WriteAllText(file, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void Try(string entry, List<string> problems, Action step)
    {
        try
        {
            step();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException or CryptographicException)
        {
            problems.Add(entry + ": " + ex.Message);
        }
    }
}
