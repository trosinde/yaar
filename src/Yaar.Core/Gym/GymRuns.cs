using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yaar.Core.Gym;

/// <summary>One finished model call of a measurement.</summary>
/// <param name="Unavailable">The model could not be asked (network, time-out, endpoint error); not a miss of the rule.</param>
public sealed record GymRunDone(string Model, string Case, int Run, int Runs, bool Hit, string? Error, TimeSpan Duration, bool Unavailable = false);

/// <summary>State of one measurement as written to its status file.</summary>
public sealed record GymRunStatus(
    string Rule, string Root, int ProcessId, DateTimeOffset Started, DateTimeOffset Updated, int Done, int Total,
    string State, string? Proposal)
{
    /// <summary>Running and its process still alive.</summary>
    public bool IsActive => State == GymRuns.Running && GymRuns.ProcessAlive(ProcessId);

    /// <summary>running, finished, failed, or stopped when the process ended without finishing.</summary>
    public string Shown => State == GymRuns.Running && !GymRuns.ProcessAlive(ProcessId) ? "stopped" : State;

    /// <summary>Remaining time from the average time per call so far; null before the first call.</summary>
    public TimeSpan? Remaining =>
        Done == 0 || Done >= Total ? null : TimeSpan.FromTicks((Updated - Started).Ticks / Done * (Total - Done));
}

/// <summary>Status files of running and recent measurements (one JSON file per rule folder and rule), so
/// <c>yaar gym status</c> can show several measurements at once and new ones can be limited.</summary>
public sealed class GymRuns(string folder)
{
    public const string EnvironmentVariable = "YAAR_GYM_RUNS";
    public const string Running = "running";
    public const string Finished = "finished";
    public const string Failed = "failed";

    /// <summary>At most this many measurements run at the same time on one computer.</summary>
    public const int DefaultMaxActive = 3;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string Folder { get; } = folder;

    /// <summary><c>--runs-dir</c>, else <c>YAAR_GYM_RUNS</c>, else <c>%LOCALAPPDATA%\yaar\gym-runs</c>.</summary>
    public static string ResolveFolder(string? option, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (!string.IsNullOrWhiteSpace(option))
        {
            return option;
        }

        var variable = environment(EnvironmentVariable);
        return !string.IsNullOrWhiteSpace(variable)
            ? variable
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yaar", "gym-runs");
    }

    public static bool ProcessAlive(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>All status files, newest first; unreadable files are skipped, finished ones older than a day removed.</summary>
    public IReadOnlyList<GymRunStatus> List()
    {
        if (!Directory.Exists(Folder))
        {
            return [];
        }

        var list = new List<GymRunStatus>();
        foreach (var file in Directory.EnumerateFiles(Folder, "*.json"))
        {
            GymRunStatus? status;
            try
            {
                status = Read(file);
            }
            catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException or FormatException)
            {
                continue;
            }

            if (status is null)
            {
                continue;
            }

            if (!status.IsActive && status.Updated < DateTimeOffset.UtcNow.AddDays(-1))
            {
                TryDelete(file);
                continue;
            }

            list.Add(status);
        }

        return list.OrderByDescending(s => s.Started).ToList();
    }

    /// <summary>Path of the status file of one rule in one rule folder.</summary>
    public string FileFor(string root, string rule)
    {
        var full = Path.GetFullPath(root);
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(full)))[..8];
        var safe = string.Concat(rule.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        return Path.Join(Folder, $"{safe}-{hash}.json");
    }

    /// <summary>Writes the status; atomic replace so a reader never sees half a file.</summary>
    public void Write(GymRunStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        Directory.CreateDirectory(Folder);
        var file = FileFor(status.Root, status.Rule);
        var json = new JsonObject
        {
            ["rule"] = status.Rule,
            ["root"] = Path.GetFullPath(status.Root),
            ["processId"] = status.ProcessId,
            ["started"] = status.Started.ToString("O", CultureInfo.InvariantCulture),
            ["updated"] = status.Updated.ToString("O", CultureInfo.InvariantCulture),
            ["done"] = status.Done,
            ["total"] = status.Total,
            ["state"] = status.State,
            ["proposal"] = status.Proposal,
        };
        var temp = file + "." + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + ".tmp";
        File.WriteAllText(temp, json.ToJsonString(JsonOptions));
        File.Move(temp, file, overwrite: true);
    }

    private static GymRunStatus? Read(string file)
    {
        var json = JsonNode.Parse(File.ReadAllText(file))?.AsObject();
        if (json is null)
        {
            return null;
        }

        string Text(string key) => json[key]?.GetValue<string>() ?? throw new FormatException(key);
        int Number(string key) => json[key]?.GetValue<int>() ?? throw new FormatException(key);
        return new GymRunStatus(
            Text("rule"), Text("root"), Number("processId"),
            DateTimeOffset.Parse(Text("started"), CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(Text("updated"), CultureInfo.InvariantCulture),
            Number("done"), Number("total"), Text("state"), json["proposal"]?.GetValue<string>());
    }

    /// <summary>Old status files are housekeeping only: a file that cannot be removed now is tried again next time.</summary>
    private static bool TryDelete(string file)
    {
        try
        {
            File.Delete(file);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
