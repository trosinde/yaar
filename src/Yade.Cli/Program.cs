using System.Diagnostics;
using System.Globalization;
using Yade.Application;
using Yade.Cli;

Console.OutputEncoding = System.Text.Encoding.UTF8;

// Every call goes to the diagnostic log shared with the manager: command, duration, exit code, and on failure the last
// lines of output and the exception (change add-manager-shell, requirement "Diagnostic log").
var log = DiagnosticLog.ForCurrentUser("cli");
log.Prune();
using var output = new TailWriter(Console.Out, 30);
var watch = Stopwatch.StartNew();
var command = "yade " + string.Join(' ', args.Select(a => a.Contains(' ', StringComparison.Ordinal) ? '"' + a + '"' : a));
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
