using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Yade.Application;

/// <summary>Severity of a log line.</summary>
public enum LogLevel
{
    Info,
    Warning,
    Error,
}

/// <summary>The diagnostic log of the manager and the command line (change add-manager-shell, requirement "Diagnostic
/// log"): one text file per day under <c>%LOCALAPPDATA%\yade\logs</c> (or <c>YADE_LOGS</c>), shared by all YADE
/// processes, kept 30 days. Lines hold what happened, where, how long and the full exception; secrets are masked before
/// anything is written. Logging never throws.</summary>
public sealed partial class DiagnosticLog
{
    public const string EnvironmentVariable = "YADE_LOGS";

    /// <summary>How long log files are kept.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    private const string Prefix = "yade-";
    private const string Suffix = ".log";
    private static readonly object Gate = new();

    private readonly string _component;
    private readonly TimeProvider _time;

    /// <summary>Creates a log that writes daily files into <paramref name="folder"/>.</summary>
    /// <param name="folder">The log folder.</param>
    /// <param name="component">"manager", "cli" or "install": who writes.</param>
    public DiagnosticLog(string folder, string component, TimeProvider? time = null)
    {
        Folder = folder;
        _component = component;
        _time = time ?? TimeProvider.System;
    }

    public string Folder { get; }

    /// <summary>The log folder for a component of the current user.</summary>
    public static DiagnosticLog ForCurrentUser(string component) =>
        new(ResolveFolder(Environment.GetEnvironmentVariable), component);

    /// <summary><c>YADE_LOGS</c>, else <c>logs</c> in the YADE data folder.</summary>
    public static string ResolveFolder(Func<string, string?> variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        return variables(EnvironmentVariable) is { Length: > 0 } folder
            ? folder
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yade", "logs");
    }

    /// <summary>The file of a day.</summary>
    public string FileFor(DateOnly day) =>
        Path.Join(Folder, Prefix + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + Suffix);

    public void Info(string source, string message) => Write(LogLevel.Info, source, message, null);

    public void Warning(string source, string message, Exception? exception = null) => Write(LogLevel.Warning, source, message, exception);

    public void Error(string source, string message, Exception? exception = null) => Write(LogLevel.Error, source, message, exception);

    /// <summary>Writes one entry: time, level, component and process, source, message, then the detail lines and the
    /// exception with its inner exceptions and stack traces, indented.</summary>
    public void Write(LogLevel level, string source, string message, Exception? exception, IEnumerable<string>? details = null)
    {
        try
        {
            var now = _time.GetLocalNow();
            var text = new StringBuilder()
                .Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture))
                .Append(' ').Append(level.ToString().ToUpperInvariant().PadRight(7))
                .Append(' ').Append(_component).Append('[').Append(Environment.ProcessId.ToString(CultureInfo.InvariantCulture)).Append(']')
                .Append(' ').Append(source).Append(": ").Append(Mask(message.ReplaceLineEndings(" ")))
                .AppendLine();
            foreach (var line in details ?? [])
            {
                text.Append("    | ").AppendLine(Mask(line.ReplaceLineEndings(" ")));
            }

            if (exception is not null)
            {
                foreach (var line in Mask(exception.ToString()).ReplaceLineEndings("\n").Split('\n'))
                {
                    text.Append("    ").AppendLine(line);
                }
            }

            Append(FileFor(DateOnly.FromDateTime(now.DateTime)), text.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A log must never break the work it describes.
        }
    }

    /// <summary>Runs <paramref name="work"/> and logs start, duration and result, or the exception (rethrown).</summary>
    public T Measure<T>(string source, string what, Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        var watch = Stopwatch.StartNew();
        Info(source, what + " started");
        try
        {
            var result = work();
            Info(source, string.Create(CultureInfo.InvariantCulture, $"{what} done in {watch.Elapsed.TotalSeconds:0.0} s"));
            return result;
        }
        catch (Exception ex)
        {
            Write(ex is OperationCanceledException ? LogLevel.Warning : LogLevel.Error, source,
                string.Create(CultureInfo.InvariantCulture, $"{what} failed after {watch.Elapsed.TotalSeconds:0.0} s"), ex);
            throw;
        }
    }

    /// <summary>Deletes log files older than <see cref="Retention"/>; returns how many.</summary>
    public int Prune()
    {
        try
        {
            if (!Directory.Exists(Folder))
            {
                return 0;
            }

            var oldest = DateOnly.FromDateTime(_time.GetLocalNow().DateTime - Retention);
            var removed = 0;
            foreach (var file in Directory.EnumerateFiles(Folder, Prefix + "*" + Suffix))
            {
                var name = Path.GetFileName(file)[Prefix.Length..^Suffix.Length];
                if (DateOnly.TryParseExact(name, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) && day < oldest)
                {
                    File.Delete(file);
                    removed++;
                }
            }

            return removed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <summary>Masks secrets: bearer and basic tokens, key/token/password/secret assignments, credentials in URLs and
    /// long token-like strings (hex hashes such as commit ids stay readable).</summary>
    public static string Mask(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = AuthorizationHeader().Replace(text, "$1***");
        text = SecretAssignment().Replace(text, "$1***");
        text = UrlCredentials().Replace(text, "$1***@");
        return TokenLike().Replace(text, "***");
    }

    /// <summary>Appends across processes: retries while another YADE process holds the file.</summary>
    private static void Append(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (Gate)
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    using var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                    stream.Write(bytes);
                    return;
                }
                catch (IOException) when (attempt < 20)
                {
                    Thread.Sleep(25);
                }
            }
        }
    }

    [GeneratedRegex(@"(?i)\b((?:bearer|basic)\s+)[A-Za-z0-9\-._~+/=]+")]
    private static partial Regex AuthorizationHeader();

    [GeneratedRegex(@"(?i)\b((?:api[-_]?key|token|password|passwd|secret|pat)\s*[=:]\s*""?)[^\s"",;&]+")]
    private static partial Regex SecretAssignment();

    [GeneratedRegex(@"(?i)(\b[a-z][a-z0-9+.-]*://)[^/\s:@]+:[^/\s@]+@")]
    private static partial Regex UrlCredentials();

    [GeneratedRegex(@"\b(?:gh[opusr]_[A-Za-z0-9]{20,}|sk-[A-Za-z0-9\-_]{16,}|(?=[A-Za-z0-9]*[g-zG-Z])[A-Za-z0-9]{40,})\b")]
    private static partial Regex TokenLike();
}
