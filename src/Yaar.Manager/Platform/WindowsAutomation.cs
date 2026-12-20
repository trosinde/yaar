using System.Diagnostics;
using System.Globalization;
using System.Windows.Threading;
using Yaar.Core;
using Yaar.Manager.Core;
using Yaar.Manager.Tray;

namespace Yaar.Manager.Platform;

/// <summary>The scheduled run in the Windows task scheduler (change add-manager-automation, design D3): one task per
/// time, Monday to Friday, for the current user, through <c>schtasks.exe</c> (no admin rights needed).</summary>
public sealed class WindowsScheduledTasks(string managerExe) : IScheduledTasks
{
    public const string Prefix = "YAAR scheduled review";

    public void Replace(IReadOnlyList<TimeOnly> times)
    {
        ArgumentNullException.ThrowIfNull(times);
        Remove();
        foreach (var at in times.Select(time => time.ToString("HH:mm", CultureInfo.InvariantCulture)))
        {
            Run("/Create", "/F", "/SC", "WEEKLY", "/D", "MON,TUE,WED,THU,FRI", "/ST", at,
                "/TN", Prefix + " " + at.Replace(':', '-'), "/TR", $"\"{managerExe}\" --run-scheduled");
        }
    }

    public void Remove()
    {
        foreach (var name in Names(Prefix).Concat(Names(FormerName.ScheduledTaskPrefix)))
        {
            Run("/Delete", "/F", "/TN", name);
        }
    }

    /// <summary>Tasks from the time of YADE are still there (decision 94).</summary>
    public static bool HasFormer() => Names(FormerName.ScheduledTaskPrefix).Count > 0;

    private static List<string> Names(string prefix) =>
    [
        .. Run("/Query", "/FO", "CSV", "/NH")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(',')[0].Trim('"'))
            .Where(name => name.TrimStart('\\').StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
    ];

    private static string Run(params string[] arguments)
    {
        var start = new ProcessStartInfo("schtasks.exe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("schtasks.exe did not start");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0
            ? output
            : throw new InvalidOperationException($"schtasks {arguments[0]} failed: {error.Trim()}");
    }
}

/// <summary>Tray notifications through the balloon of the tray icon; a click runs the action on the UI thread.</summary>
public sealed class TrayNotifier(TrayIcon tray, Dispatcher dispatcher) : INotifier
{
    public void Notify(string title, string text, Action? open) =>
        dispatcher.BeginInvoke(() => tray.ShowBalloon(title, text, open));
}
