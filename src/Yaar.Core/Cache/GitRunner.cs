using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Yaar.Core.Cache;

/// <summary>Result of one git command.</summary>
public sealed record GitResult(int ExitCode, string Output, string Error)
{
    public bool Succeeded => ExitCode == 0;
}

/// <summary>Runs the <c>git</c> command line as a process with an argument list, never through a shell (design D1).</summary>
/// <param name="onCommand">Called with the arguments of every command (without <c>-C</c>); used by tests.</param>
public sealed class GitRunner(Action<IReadOnlyList<string>>? onCommand = null)
{
    /// <summary>Extra environment for every git process, e.g. the access header of one project in YAAR Web (change
    /// add-web-review); empty for the command line and the manager, which use the credential helper.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    /// <summary>Environment variable with the time limit of one git command in minutes.</summary>
    public const string TimeoutVariable = "YAAR_GIT_TIMEOUT";

    /// <summary>Commands that only talk to the server; these end at once when <see cref="Cancel"/> fires. A command that changes a
    /// folder runs to its end, so it leaves no lock behind.</summary>
    private static readonly HashSet<string> NetworkCommands = new(StringComparer.Ordinal) { "clone", "fetch", "ls-remote", "push" };

    /// <summary>A command that runs longer is ended (change add-git-timeout); a first clone has to fit in.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>Stops the work: no further command starts, and a running one that talks to the server ends.</summary>
    public CancellationToken Cancel { get; init; }

    /// <summary>The time limit from <see cref="TimeoutVariable"/>; 30 minutes when it is not set.</summary>
    /// <exception cref="InvalidOperationException">The value is no number of minutes from 1 to 1440.</exception>
    public static TimeSpan ReadTimeout(string? minutes)
    {
        if (string.IsNullOrWhiteSpace(minutes))
        {
            return TimeSpan.FromMinutes(30);
        }

        return int.TryParse(minutes, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value is >= 1 and <= 1440
            ? TimeSpan.FromMinutes(value)
            : throw new InvalidOperationException($"{TimeoutVariable} must be a number of minutes from 1 to 1440, not '{minutes}'");
    }

    /// <summary>Runs <c>git [-C directory] args</c> and returns exit code and output.</summary>
    public GitResult Run(string? directory, params string[] args) => Execute(directory, args, trim: true);

    /// <summary>Like <see cref="Run"/> but keeps the output exactly, e.g. file contents whose leading or trailing lines
    /// matter for line numbers.</summary>
    public GitResult RunUntrimmed(string? directory, params string[] args) => Execute(directory, args, trim: false);

    /// <summary>The bytes of a file in a commit, or null when the commit has none. A file larger than <paramref name="limit"/> comes
    /// back empty; its size is asked first.</summary>
    public byte[]? ReadBlob(string? directory, string commit, string path, int limit)
    {
        var name = commit + ":" + path;
        var size = Run(directory, "cat-file", "-s", name);
        if (!size.Succeeded)
        {
            return null;
        }

        if (!long.TryParse(size.Output, NumberStyles.None, CultureInfo.InvariantCulture, out var length) || length > limit)
        {
            return [];
        }

        using var bytes = new MemoryStream();
        return Execute(directory, ["cat-file", "blob", name], trim: false, bytes).Succeeded ? bytes.ToArray() : null;
    }

    private GitResult Execute(string? directory, string[] args, bool trim, Stream? binary = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        Cancel.ThrowIfCancellationRequested();
        onCommand?.Invoke(args);

        var start = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        if (directory is not null)
        {
            start.ArgumentList.Add("-C");
            start.ArgumentList.Add(directory);
        }

        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("core.longpaths=true");
        // A server that answers but sends nothing for five minutes is given up by git itself.
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("http.lowSpeedLimit=1");
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("http.lowSpeedTime=300");
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        // Never wait for a password on the terminal; the credential helper still works.
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        foreach (var (name, value) in Environment)
        {
            start.Environment[name] = value;
        }

        Process? process;
        try
        {
            process = Process.Start(start);
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException("git not found; install git 2.44 or newer", ex);
        }

        using (process)
        {
            if (process is null)
            {
                throw new InvalidOperationException("git could not be started");
            }

            using var limit = new CancellationTokenSource(Timeout);
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(limit.Token,
                NetworkCommands.Contains(CommandOf(args)) ? Cancel : CancellationToken.None);
            var ended = false;
            using var onStop = stop.Token.Register(() =>
            {
                ended = true;
                End(process);
            });

            // The output is read on this thread: many commands at once would otherwise wait for free threads of the pool. A command
            // that is ended closes its output, so the read returns.
            var error = process.StandardError.ReadToEndAsync();
            var output = "";
            if (binary is null)
            {
                output = process.StandardOutput.ReadToEnd();
            }
            else
            {
                process.StandardOutput.BaseStream.CopyTo(binary);
            }

            process.WaitForExit();
            if (ended && process.ExitCode != 0)
            {
                Cancel.ThrowIfCancellationRequested();
                throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                    $"git {string.Join(' ', args)} was ended after {Timeout.TotalMinutes:0.##} minutes; {TimeoutVariable} sets another limit"));
            }

            return new GitResult(process.ExitCode, trim ? output.Trim() : output, error.GetAwaiter().GetResult().Trim());
        }
    }

    /// <summary>Ends the command and its child processes, which wait for the server.</summary>
    private static void End(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It, or one of its children, ended by itself at this moment.
        }
    }

    /// <summary>The git command behind the options, e.g. <c>fetch</c> of <c>-c name=value fetch --quiet</c>.</summary>
    private static string CommandOf(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "-c")
            {
                i++;
            }
            else if (!args[i].StartsWith('-'))
            {
                return args[i];
            }
        }

        return "";
    }

    /// <summary>Like <see cref="Run"/>; throws when git fails. Returns the output.</summary>
    /// <exception cref="InvalidOperationException">git failed; the message names the command and git's error.</exception>
    public string Check(string? directory, params string[] args)
    {
        var result = Run(directory, args);
        if (result.Succeeded)
        {
            return result.Output;
        }

        throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
            $"git {string.Join(' ', args)} failed with exit code {result.ExitCode}: {result.Error}"));
    }
}
