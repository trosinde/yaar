using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Cache;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Cli;

/// <summary><c>yaar report quality|effectiveness|coverage|costs|performance</c>: the reports of the manager's Reporting area on the
/// command line, as Markdown or JSON (change add-report-cli). The numbers come from <see cref="ReportingService"/> and
/// <see cref="CostService"/>; this class only reads the options and writes the result.</summary>
internal static class ReportCommand
{
    public const string Usage = """
        Usage:  yaar report quality <root> --repo <url> [--from <date>] [--to <date>] [--open-prs] [--mine] [--with-observe] [--review-new [--yes]]
                yaar report effectiveness <root> --repo <url> [--from <date>] [--threads]
                yaar report coverage <root> --repo <url> [--from <date>] [--to <date>] [--group <reviewer group>] [--mine]
                yaar report costs <root> --repo <url> [--planned-rules <n>] [--refresh]
                yaar report performance <root> --repo <url> [--refresh]
                common: [--format md|json] (costs: md|csv) [--out <file>] [--name <project>] [--target-branch <b>]
                        [--reviews <dir>] [--cache <dir>] [--models-file <file>]
        --project <name> replaces <root> and --repo. The period is the last 90 days unless --from and --to say otherwise.
        quality reads the saved reviews; --review-new reviews the pull requests not covered by the rules in scope at their
        current commit first (it costs money: without --yes it only shows the estimate). --with-observe counts observe rules
        too; without a released rule they are counted anyway. performance shows reviews per day, week, month and year
        and per rule time, cost per run, findings and the marks "removal candidate" and "expensive"; it costs nothing.
        """;

    private static readonly string[] ValueOptions =
        ["--repo", "--from", "--to", "--group", "--format", "--out", "--name", "--target-branch", "--reviews", "--cache", "--models-file", "--planned-rules"];

    private static readonly string[] Switches = ["--open-prs", "--review-new", "--yes", "--threads", "--refresh", "--mine", "--with-observe"];

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Runs a report command; returns the exit code, or null when the arguments are no report command.</summary>
    public static int? Run(string[] args, TextWriter output, Func<string, string?> environment, HttpMessageHandler? handler = null,
        IKeyStore? store = null, DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        var positional = new List<string>();
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        var switches = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            if (Array.IndexOf(Switches, args[i]) >= 0)
            {
                switches.Add(args[i]);
            }
            else if (Array.IndexOf(ValueOptions, args[i]) >= 0 && i + 1 < args.Length)
            {
                options[args[i]] = args[++i];
            }
            else if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                positional.Add(args[i]);
            }
            else
            {
                output.WriteLine($"error: unknown option {args[i]}");
                output.WriteLine(Usage);
                return 1;
            }
        }

        if (positional is not [("quality" or "effectiveness" or "coverage" or "costs" or "performance") and var kind, var root] || !options.TryGetValue("--repo", out var repo))
        {
            output.WriteLine(Usage);
            return 1;
        }

        var format = options.GetValueOrDefault("--format", "md");
        if (kind == "costs" ? format is not ("md" or "csv") : format is not ("md" or "json"))
        {
            output.WriteLine(kind == "costs" ? "error: --format expects md or csv" : "error: --format expects md or json");
            return 1;
        }

        var today = DateOnly.FromDateTime((now ?? DateTimeOffset.Now).Date);
        if (!Period(options, today, out var period, output))
        {
            return 1;
        }

        var name = options.TryGetValue("--name", out var given) ? given : repo.TrimEnd('/').Split('/')[^1];
        var project = new Project(name, repo, root, options.GetValueOrDefault("--target-branch"));
        var yaar = new YaarEnvironment(Variables(options, environment), store, handler);
        try
        {
            var text = kind switch
            {
                "quality" => Quality(new ReportingService(yaar), project, period, switches, format, today, output),
                "effectiveness" => Format(new ReportingService(yaar).Effectiveness(project, period.Start, switches.Contains("--threads")), format, r => r.ToMarkdown()),
                "coverage" => Format(Coverage(new ReportingService(yaar), project, period, options.GetValueOrDefault("--group"), switches.Contains("--mine"), today), format, r => r.ToMarkdown()),
                "performance" => Format(new PerformanceService(yaar).Report(project, switches.Contains("--refresh"), now ?? DateTimeOffset.Now),
                    format, r => r.ToMarkdown()),
                _ => Costs(new CostService(yaar), project, options, switches, format, now ?? DateTimeOffset.Now, output),
            };
            if (text is null)
            {
                return 1;
            }

            if (options.TryGetValue("--out", out var file))
            {
                File.WriteAllText(file, text);
                output.WriteLine("Written: " + Path.GetFullPath(file));
            }
            else
            {
                output.Write(text);
            }

            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or HttpRequestException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static string? Quality(ReportingService reporting, Project project, ReportPeriod period, HashSet<string> switches, string format,
        DateOnly today, TextWriter output)
    {
        var mine = switches.Contains("--mine") ? reporting.Me(project) : null;
        QualityScope? scope = switches.Contains("--with-observe") ? QualityScope.ReleasedAndObserve : null;
        var plan = Plan(reporting, project, period, switches.Contains("--open-prs"), mine, scope);
        if (plan.NoRuleInScope)
        {
            output.WriteLine("No released rule in this project. Add --with-observe or release a rule.");
        }

        if (plan.New.Count > 0)
        {
            var estimate = plan.EstimatedUsd is { } usd ? string.Create(CultureInfo.InvariantCulture, $"≈ {usd:0.00} USD") : string.Create(CultureInfo.InvariantCulture, $"{plan.Calls} model calls");
            if (!switches.Contains("--review-new"))
            {
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{plan.New.Count} pull requests are not covered by the {plan.ScopeText} rules at their current commit and are left out; --review-new --yes reviews them ({estimate})."));
            }
            else if (!switches.Contains("--yes"))
            {
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"Reviewing {plan.New.Count} new pull requests costs {estimate}. Add --yes to review them."));
                return null;
            }
            else
            {
                output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Reviewing {plan.New.Count} new pull requests ({estimate}) …"));
                var lines = reporting.RunQuality(project, plan, 4, SetupCommand.FullVersion);
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{lines.Count(l => !l.Skipped && !l.Failed)} reviewed, {lines.Count(l => l.Skipped)} unchanged, {lines.Count(l => l.Failed)} failed."));
                plan = Plan(reporting, project, period, switches.Contains("--open-prs"), mine, plan.Scope);
            }
        }

        return Format(reporting.Quality(project, plan, today), format, r => r.ToMarkdown());
    }

    private static QualityPlan Plan(ReportingService reporting, Project project, ReportPeriod period, bool open, string? mine, QualityScope? scope)
    {
        var plan = reporting.PlanQuality(project, period, open, scope);
        return mine is null ? plan : ReportingService.Mine(plan, mine);
    }

    private static CoverageReport Coverage(ReportingService reporting, Project project, ReportPeriod period, string? group, bool mine, DateOnly today) =>
        reporting.Coverage(project, period, group, today, mine ? reporting.Me(project) : null);

    private static string Costs(CostService costs, Project project, Dictionary<string, string> options, HashSet<string> switches, string format,
        DateTimeOffset now, TextWriter output)
    {
        int? planned = null;
        if (options.TryGetValue("--planned-rules", out var text))
        {
            planned = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
                ? n
                : throw new ArgumentException("--planned-rules expects a number of rules");
        }

        var overview = costs.Overview(project, switches.Contains("--refresh"), planned, now);
        if (overview.Warning is { } warning)
        {
            output.WriteLine("warning: " + warning);
        }

        return format == "csv" ? overview.Report.ToCsv() : overview.Report.ToMarkdown(project.Name);
    }

    private static string Format<T>(T report, string format, Func<T, string> markdown) =>
        format == "json" ? JsonSerializer.Serialize(report, Json) + Environment.NewLine : markdown(report);

    /// <summary>The period from <c>--from</c> and <c>--to</c>; the last 90 days without them.</summary>
    private static bool Period(Dictionary<string, string> options, DateOnly today, out ReportPeriod period, TextWriter output)
    {
        period = ReportPeriod.LastDays(90, today);
        if (!Day(options, "--from", period.From, out var from, output) || !Day(options, "--to", period.To, out var to, output))
        {
            return false;
        }

        if (from > to)
        {
            output.WriteLine("error: --from is after --to");
            return false;
        }

        period = new ReportPeriod(from, to);
        return true;
    }

    private static bool Day(Dictionary<string, string> options, string name, DateOnly fallback, out DateOnly day, TextWriter output)
    {
        day = fallback;
        if (!options.TryGetValue(name, out var text))
        {
            return true;
        }

        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day))
        {
            return true;
        }

        output.WriteLine($"error: {name}: expected a date like 2026-12-31");
        return false;
    }

    /// <summary>The environment with the folders and files given as options.</summary>
    private static Func<string, string?> Variables(Dictionary<string, string> options, Func<string, string?> environment) => name => name switch
    {
        ReviewStore.EnvironmentVariable when options.TryGetValue("--reviews", out var reviews) => reviews,
        CacheLayout.EnvironmentVariable when options.TryGetValue("--cache", out var cache) => cache,
        ModelSettings.EnvironmentVariable when options.TryGetValue("--models-file", out var models) => models,
        _ => environment(name),
    };
}
