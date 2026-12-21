using System.Globalization;
using System.Text;
using Yaar.Application;

namespace Yaar.Cli;

/// <summary><c>yaar settings export</c> and <c>import</c> (change add-settings-transfer): the same service as Settings ›
/// "Export and import" of the manager. A password only with the API key (change change-settings-export-without-key); it is
/// asked for hidden or read from standard input, never an argument.</summary>
internal static class SettingsCommand
{
    private static readonly string[] _exportFlags = ["--include-keys", "--include-api-key", "--no-expiry"];
    private static readonly string[] _importFlags = ["--dry-run", "--overwrite", "--delete-after"];

    /// <summary>Runs the command; returns the exit code, or null for unknown arguments.</summary>
    /// <param name="password">Asks for a password with the given text; null when there is none.</param>
    /// <param name="confirm">Ask for a new password twice; not when it comes from a script.</param>
    public static int? Run(string[] args, TextWriter output, SettingsTransferService transfer, Func<string, TextWriter, string?> password, bool confirm = true)
    {
        if (args is not [var action and ("export" or "import"), var file, .. var flags] || file.StartsWith('-')
            || flags.Any(f => !(action == "export" ? _exportFlags : _importFlags).Contains(f, StringComparer.Ordinal)))
        {
            return null;
        }

        if (!SettingsTransferService.IsAvailable)
        {
            output.WriteLine("error: this system cannot encrypt (AES-GCM is missing), so settings cannot be exported or imported here");
            return 1;
        }

        try
        {
            return action == "export" ? Export(file, flags, output, transfer, password, confirm) : Import(file, flags, output, transfer, password);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message.Split(" (Parameter", 2)[0]);
            return 1;
        }
    }

    /// <summary>Reads a password without showing it; from redirected standard input one line.</summary>
    public static string? ReadPassword(string prompt, TextWriter output)
    {
        if (Console.IsInputRedirected)
        {
            return Console.In.ReadLine();
        }

        output.Write(prompt);
        var typed = new StringBuilder();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                typed.Length = Math.Max(0, typed.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                typed.Append(key.KeyChar);
            }
        }

        output.WriteLine();
        return typed.ToString();
    }

    private static int Export(string file, string[] flags, TextWriter output, SettingsTransferService transfer, Func<string, TextWriter, string?> password, bool confirm)
    {
        if (File.Exists(file))
        {
            output.WriteLine($"error: {file} exists already; choose another name or delete it");
            return 1;
        }

        if (flags.Contains("--no-expiry"))
        {
            // Kept for scripts of the earlier version (design D5).
            output.WriteLine("--no-expiry is no longer needed: files without the API key never expire.");
        }

        var withKey = flags.Contains("--include-keys") || flags.Contains("--include-api-key"); // the old name still works
        string? secret = null;
        if (withKey)
        {
            secret = password("Password (at least 12 characters): ", output) ?? "";
            if (confirm && password("Repeat the password: ", output) != secret)
            {
                output.WriteLine("error: the two passwords differ");
                return 1;
            }
        }

        var done = transfer.Export(file, new SettingsExportOptions(secret, withKey));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"Saved: {done.File} ({done.Entries} entries, API key {(done.WithApiKey ? "included" : "not included")}, {(done.Expires is { } expires ? "valid until " + Local(expires) : "no expiry")})"));
        foreach (var left in done.LeftOut)
        {
            output.WriteLine("  left out: " + left);
        }

        if (withKey)
        {
            output.WriteLine("YAAR cannot recover the password.");
        }

        return 0;
    }

    private static int Import(string file, string[] flags, TextWriter output, SettingsTransferService transfer, Func<string, TextWriter, string?> password)
    {
        var dryRun = flags.Contains("--dry-run");
        var header = transfer.Check(file, deleteExpired: !dryRun);
        var secret = header.HasPassword ? password("Password of the file: ", output) ?? "" : null;
        var plan = transfer.Open(file, secret, deleteExpired: !dryRun);
        var chosen = plan.Entries.Where(e => e.ChosenAtFirst || (flags.Contains("--overwrite") && e is { Blocked: null, State: TransferState.Changed })).Select(e => e.Key).ToList();
        foreach (var entry in plan.Entries)
        {
            var state = entry.Blocked is not null ? "not possible" : entry.State switch
            {
                TransferState.New => "new",
                TransferState.Changed => "changed",
                _ => "same",
            };
            output.WriteLine($"  {(chosen.Contains(entry.Key) ? "x" : " ")} {entry.Key}: {state} - {entry.Blocked ?? entry.New}");
            if (entry is { Blocked: null, State: TransferState.Changed })
            {
                output.WriteLine($"      here: {entry.Old}");
            }
        }

        if (dryRun)
        {
            output.WriteLine("Nothing was written (--dry-run).");
            return 0;
        }

        var done = transfer.Import(plan, chosen, deleteFile: flags.Contains("--delete-after"), step: s => output.WriteLine("  " + s));
        output.WriteLine(done.Imported.Count == 0 ? "Nothing was imported." : "Imported: " + string.Join(", ", done.Imported) + ".");
        if (done.FileDeleted)
        {
            output.WriteLine("The settings file was deleted.");
        }

        foreach (var open in done.Open)
        {
            output.WriteLine("  still to do: " + open);
        }

        return 0;
    }

    private static string Local(DateTimeOffset time) => time.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
