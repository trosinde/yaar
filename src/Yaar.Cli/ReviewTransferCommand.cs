using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Models;

namespace Yaar.Cli;

/// <summary><c>yaar review export</c> and <c>yaar review import</c> (change add-review-transfer): review results from one
/// computer to another, the same service as Settings › "Export and import" › Review results of the manager.
/// <c>yaar review sync</c> (change add-review-results-sync): the same as "Sync" of the manager with the project's YAAR server.</summary>
internal static class ReviewTransferCommand
{
    private static readonly string[] _exportOptions = ["--repo", "--since", "--reviews", "--projects-file"];
    private static readonly string[] _importOptions = ["--reviews", "--projects-file"];

    /// <summary>Runs the command; returns the exit code, or null for unknown arguments.</summary>
    public static int? Run(string[] args, TextWriter output, Func<string, string?> environment, TimeProvider? time = null, IKeyStore? store = null)
    {
        if (args is ["sync", .. var syncArgs])
        {
            return Sync(syncArgs, output, new YaarEnvironment(environment, store), time);
        }

        if (args is not [var action and ("export" or "import"), var file, .. var rest] || file.StartsWith('-'))
        {
            return null;
        }

        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        var dryRun = false;
        var allowed = action == "export" ? _exportOptions : _importOptions;
        for (var i = 0; i < rest.Length; i++)
        {
            if (action == "import" && rest[i] == "--dry-run")
            {
                dryRun = true;
            }
            else if (allowed.Contains(rest[i], StringComparer.Ordinal) && i + 1 < rest.Length)
            {
                options[rest[i]] = rest[++i];
            }
            else
            {
                return null;
            }
        }

        try
        {
            var yaar = new YaarEnvironment(environment);
            var projects = ProjectService.List(new ProjectService(yaar).ProjectsFile(options.GetValueOrDefault("--projects-file")));
            var transfer = ReviewTransferService.ForUser(yaar, options.GetValueOrDefault("--reviews"), time);
            return action == "export"
                ? Export(file, options, projects, transfer, output)
                : Import(file, dryRun, projects, transfer, output);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary><c>yaar review sync --project &lt;name&gt;</c> (expanded to <c>--repo &lt;url&gt;</c>): sends what waits, fetches what is
    /// new, prints what it did. Exit code 1 when the sync failed.</summary>
    private static int Sync(string[] args, TextWriter output, YaarEnvironment yaar, TimeProvider? time)
    {
        if (args is not ["--repo", var repository])
        {
            output.WriteLine("error: yaar review sync --project <name>");
            return 2;
        }

        try
        {
            var project = ProjectService.List(new ProjectService(yaar).ProjectsFile(null))
                .FirstOrDefault(p => ReviewTransferService.SameRepository(p.Repository, repository))
                ?? throw new InvalidOperationException("no project with the repository " + repository);
            var sync = ReviewResultsSync.ForUser(yaar, time);
            var result = sync.SyncAsync(project.Name, [project.Repository], new LineProgress(output)).GetAwaiter().GetResult();
            output.WriteLine(result.Text);
            return result.Problem is null ? 0 : 1;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static int Export(string file, Dictionary<string, string> options, IReadOnlyList<Project> projects, ReviewTransferService transfer, TextWriter output)
    {
        if (!options.TryGetValue("--repo", out var repository))
        {
            output.WriteLine("error: name the project with --project <name> or the repository with --repo <url>");
            return 2;
        }

        if (File.Exists(file))
        {
            output.WriteLine($"error: {file} exists already; choose another name or delete it");
            return 1;
        }

        DateTimeOffset? since = null;
        if (options.TryGetValue("--since", out var text))
        {
            if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                output.WriteLine("error: --since expects a date like 2026-12-01");
                return 2;
            }

            since = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeZoneInfo.Local.GetUtcOffset(day.ToDateTime(TimeOnly.MinValue)));
        }

        var project = projects.FirstOrDefault(p => ReviewTransferService.SameRepository(p.Repository, repository))?.Name ?? "";
        var done = transfer.Export(file, project, [repository], new ReviewExportOptions(Since: since));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Saved: {done.File} ({done.PullRequests} pull requests, {done.Reviews} reviews)"));
        output.WriteLine(ReviewTransferService.Warning);
        return 0;
    }

    private static int Import(string file, bool dryRun, IReadOnlyList<Project> projects, ReviewTransferService transfer, TextWriter output)
    {
        var plan = transfer.Open(file, [.. projects.Select(p => p.Repository)]);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{Path.GetFileName(file)} · project {(plan.Project.Length > 0 ? plan.Project : "?")} · exported {plan.Exported.ToLocalTime():yyyy-MM-dd HH:mm}"));
        var chosen = plan.Rows.Where(r => r.ChosenAtFirst).Select(r => r.Key).ToList();
        foreach (var row in plan.Rows)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  {(chosen.Contains(row.Key) ? "x" : " ")} PR {row.PullRequest} {row.Title}: {row.StateText}{(row.Blocked is { } why ? " - " + why : $" - {row.Findings} findings, commit {Short(row.SourceCommit)}")}"));
        }

        if (dryRun)
        {
            output.WriteLine("Nothing was written (--dry-run).");
            return 0;
        }

        var done = transfer.Import(plan, chosen);
        output.WriteLine(done.PullRequests == 0
            ? "Nothing was imported."
            : string.Create(CultureInfo.InvariantCulture, $"Imported: {done.PullRequests} pull requests, {done.Reviews} reviews. They cost nothing on this computer."));
        return 0;
    }

    private static string Short(string commit) => commit.Length > 8 ? commit[..8] : commit;

    /// <summary>Prints each step at once, in order.</summary>
    private sealed class LineProgress(TextWriter output) : IProgress<string>
    {
        public void Report(string value) => output.WriteLine(value);
    }
}
