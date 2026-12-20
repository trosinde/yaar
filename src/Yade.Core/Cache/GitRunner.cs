using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Yade.Core.Cache;

/// <summary>Result of one git command.</summary>
public sealed record GitResult(int ExitCode, string Output, string Error)
{
    public bool Succeeded => ExitCode == 0;
}

/// <summary>Runs the <c>git</c> command line as a process with an argument list, never through a shell (design D1).</summary>
/// <param name="onCommand">Called with the arguments of every command (without <c>-C</c>); used by tests.</param>
public sealed class GitRunner(Action<IReadOnlyList<string>>? onCommand = null)
{
    /// <summary>Extra environment for every git process, e.g. the access header of one project in YADE Web (change
    /// add-web-review); empty for the command line and the manager, which use the credential helper.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    /// <summary>Runs <c>git [-C directory] args</c> and returns exit code and output.</summary>
    public GitResult Run(string? directory, params string[] args) => Execute(directory, args, trim: true);

    /// <summary>Like <see cref="Run"/> but keeps the output exactly, e.g. file contents whose leading or trailing lines
    /// matter for line numbers.</summary>
    public GitResult RunUntrimmed(string? directory, params string[] args) => Execute(directory, args, trim: false);

    private GitResult Execute(string? directory, string[] args, bool trim)
    {
        ArgumentNullException.ThrowIfNull(args);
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

            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return new GitResult(process.ExitCode, trim ? output.Trim() : output, error.GetAwaiter().GetResult().Trim());
        }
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
