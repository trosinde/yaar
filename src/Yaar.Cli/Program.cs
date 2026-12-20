using System.Diagnostics;
using System.Globalization;
using Yaar.Application;
using Yaar.Cli;

Console.OutputEncoding = System.Text.Encoding.UTF8;

// Data of an installed YADE comes along before anything reads or writes the data folder (decision 94).
var adopted = FormerData.Adopt();

// Every call goes to the diagnostic log shared with the manager: command, duration, exit code, and on failure the last
// lines of output and the exception (change add-manager-shell, requirement "Diagnostic log").
var log = DiagnosticLog.ForCurrentUser("cli");
log.Prune();
foreach (var line in adopted.Lines)
{
    log.Info("data", line);
}

using var output = new TailWriter(Console.Out, 30);
var watch = Stopwatch.StartNew();
var command = "yaar " + string.Join(' ', args.Select(a => a.Contains(' ', StringComparison.Ordinal) ? '"' + a + '"' : a));
log.Info("command", command + " · " + SetupCommand.Describe());
try
{
    var code = CommandLine.Run(args, output);
    var summary = string.Create(CultureInfo.InvariantCulture, $"{command} → exit {code} after {watch.Elapsed.TotalSeconds:0.0} s");
    if (code == 0)
    {
        log.Info("command", summary);
    }
    else
    {
        log.Write(LogLevel.Warning, "command", summary + "; last output:", null, output.Lines);
    }

    return code;
}
catch (Exception ex)
{
    log.Write(LogLevel.Error, "command", string.Create(CultureInfo.InvariantCulture,
        $"{command} crashed after {watch.Elapsed.TotalSeconds:0.0} s; last output:"), ex, output.Lines);
    throw;
}
