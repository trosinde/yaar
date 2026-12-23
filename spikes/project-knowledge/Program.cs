using System.Globalization;
using System.Text.Json;
using Yaar.Application;
using Yaar.Core;
using Yaar.Spike.Knowledge;

Console.OutputEncoding = System.Text.Encoding.UTF8;
const string Usage = """
    Spike "Capture and Replay" (docs/spikes/project-knowledge.md). Reads pull requests, posts nothing, writes only to the local folder.

      selftest [--out <folder>]                  everything on made-up data, no network, no model
      check    --project <name> [--model <id>]   project, trusted people, where git reads from, models; with --model one tiny call
      collect  --project <name> [--from <yyyy-mm-dd>] [--to <yyyy-mm-dd>] [--other] [--reviewers <id,id>] [--component-depth 2]
      capture  --project <name> [--model <id>] [--limit 10 | --all] [--other] [--unclear]
      replay   --project <name> [--model <id>] [--limit 10 | --all] [--from <yyyy-mm-dd>] [--to <yyyy-mm-dd>] [--other] [--estimate]
               [--max-diff-tokens 60000] [--exclude <glob,glob>]     --from/--to: only pull requests closed then
               Replays every collected pull request of the period. Where the trusted people decided something, the review is
               compared with it; elsewhere there is only what the review says (two runs). --compared-only leaves those out.
      score    --project <name>
      report   --project <name>                  overview.html, review/<pull request>.html, check.html, results.json, report-public.md
      marks    --project <name> [--file <marks.json>]   takes over what was marked on check.html (default: the Downloads folder)

    Second step, on top of what the comments gave: what was changed between the state the reviewers saw and the merge.
      rework   --project <name> [--from] [--to] [--other] [--reviewers] [--exclude <glob,glob>] [--max-rework-lines 1500]   no model
      capture  --project <name> --rework [--limit 10 | --all] [--other]     reads only rework no captured comment stands at
      replay   --project <name> --rework [...]                              adds two runs with that knowledge; what ran is not run again
      copy-run --project <name> --run <new> [--from-run <old>]              a second folder that starts as a copy; the first stays as it is

    Everywhere: --run <name>   work in the folder of that run instead of the first one
                --repo <folder> [--no-fetch]   read git from your own clone instead of YAAR's repository cache; remembered per folder
    --other: pull requests of another period; they are replayed, nothing is learned from them.
    Model ids: copilot/<id> is your GitHub Copilot license. Replay keeps the model of its first run, capture and score share one.
    """;

try
{
    return Run(args);
}
catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or HttpRequestException or UnauthorizedAccessException or TimeoutException or OperationCanceledException or JsonException)
{
    Console.Error.WriteLine("error: " + ex.Message);
    return 1;
}

static int Run(string[] args)
{
    if (args.Length == 0 || args[0] is "help" or "--help" or "-h")
    {
        Console.WriteLine(Usage);
        return args.Length == 0 ? 2 : 0;
    }

    var command = args[0];
    var options = Options(args[1..]);
    string? Option(string name) => options.GetValueOrDefault(name);
    if (command == "selftest")
    {
        return SelfTest.Run(Option("--out"));
    }

    if (command is not ("check" or "collect" or "rework" or "capture" or "replay" or "score" or "report" or "marks" or "copy-run"))
    {
        throw new ArgumentException($"unknown command '{command}'; run help");
    }

    var environment = YaarEnvironment.ForCurrentUser();
    var project = ProjectService.Find(new ProjectService(environment).ProjectsFile(null), Option("--project") ?? throw new ArgumentException("--project is missing"));
    var other = options.ContainsKey("--other");
    var rework = options.ContainsKey("--rework");
    int? limit = options.ContainsKey("--all") ? null : Number(Option("--limit"), 10);
    var defaultModel = Directory.Exists(project.Rules) ? RuleConfigFile.Load(project.Rules).DefaultModel : null;
    var folder = new DataFolder(DataFolder.DefaultRoot(project.Name, environment.Variables, Option("--run")));
    if (command == "copy-run")
    {
        var from = new DataFolder(DataFolder.DefaultRoot(project.Name, environment.Variables, Option("--from-run")));
        if (Option("--run") is null || from.Root == folder.Root)
        {
            throw new ArgumentException("copy-run needs --run <new name>, other than --from-run");
        }

        if (Directory.EnumerateFileSystemEntries(folder.Root).Any())
        {
            throw new InvalidOperationException($"{folder.Root} is not empty; choose another name");
        }

        foreach (var file in Directory.GetFiles(from.Root, "*", SearchOption.AllDirectories))
        {
            var target = Path.Join(folder.Root, Path.GetRelativePath(from.Root, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        Console.WriteLine($"Copied {from.Root}\n    to {folder.Root}\nThe first stays as it is. Go on with --run {Option("--run")}; what is done there is not done again.");
        return 0;
    }

    var settings = folder.Load<SpikeSettings>("settings.json") ?? new SpikeSettings();
    if (Option("--repo") is { } repo)
    {
        settings = settings with { LocalRepository = Path.GetFullPath(repo), NoFetch = options.ContainsKey("--no-fetch") };
        folder.Save("settings.json", settings);
    }

    if (command == "check")
    {
        return Check(environment, project, folder, settings, defaultModel, Option("--model"));
    }

    var workflow = new Workflow(folder, Console.WriteLine);
    YaarSource Source() => new(environment, project, Console.WriteLine, settings.LocalRepository, settings.NoFetch);
    var exclude = (Option("--exclude") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    switch (command)
    {
        case "collect":
        case "rework":
        {
            var reviewers = Option("--reviewers") is { } ids
                ? [.. ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(i => new DiscoveryReviewer(i, i))]
                : DiscoveryService.Chosen(project.Rules);
            if (reviewers.Count == 0)
            {
                throw new InvalidOperationException("no trusted people chosen: pick them in the YAAR Manager on Train › New rules, or pass --reviewers");
            }

            var to = Option("--to") is { } end ? Day(end).AddDays(1).AddTicks(-1) : DateTimeOffset.Now;
            var from = Option("--from") is { } start ? Day(start) : to.AddMonths(-2);
            var depth = Number(Option("--component-depth"), 2);
            var request = new CollectRequest(from, to, other, reviewers, depth);
            using var source = Source();
            Console.WriteLine(YaarSource.Describe(environment, project, settings.LocalRepository, settings.NoFetch));
            if (command == "collect")
            {
                workflow.Collect(new Collector(source), request);
            }
            else
            {
                workflow.Rework(new Collector(source), new ReworkCollector(source), source, request, new ReworkRequest(reviewers, depth, exclude, Number(Option("--max-rework-lines"), 1500)));
            }

            break;
        }

        case "capture":
        case "score":
        {
            var model = workflow.Model("capture", Option("--model"), defaultModel);
            using var models = new YaarModels(environment);
            var ask = models.Open(model, folder);
            workflow.Keep("capture", ask.Model);
            if (command == "score")
            {
                workflow.Score(new Scorer(ask));
            }
            else if (rework)
            {
                workflow.CaptureRework(new ReworkCapturer(ask), other, limit);
            }
            else
            {
                workflow.Capture(new Capturer(ask), other, limit, options.ContainsKey("--unclear"));
            }

            break;
        }

        case "replay":
        {
            var most = Number(Option("--max-diff-tokens"), 60_000);
            var (first, last) = (Option("--from") is { } a ? Day(a) : (DateTimeOffset?)null, Option("--to") is { } b ? Day(b).AddDays(1).AddTicks(-1) : (DateTimeOffset?)null);
            using var source = Source();
            if (options.ContainsKey("--estimate"))
            {
                workflow.Replay(null, source, "", other, rework, limit, most, exclude, estimate: true, first, last, !options.ContainsKey("--compared-only"));
                break;
            }

            var model = workflow.Model("replay", Option("--model"), defaultModel);
            using var models = new YaarModels(environment);
            var ask = models.Open(model, folder);
            workflow.Keep("replay", ask.Model);
            workflow.Replay(new Replayer(ask, ask.Model), source, ask.Model, other, rework, limit, most, exclude, estimate: false, first, last, !options.ContainsKey("--compared-only"));
            break;
        }

        case "marks":
        {
            var file = Option("--file") ?? Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "marks.json");
            var marks = JsonSerializer.Deserialize<List<Mark>>(File.ReadAllText(file), DataFolder.Json) ?? [];
            folder.Save("marks.json", marks);
            Console.WriteLine($"{marks.Count} marks taken over. Next: report.");
            break;
        }

        default:
            Report.Write(folder, DateTimeOffset.Now);
            Console.WriteLine("Open in the browser: " + folder.PathOf("overview.html"));
            Console.WriteLine("For the repository, numbers only: " + folder.PathOf("report-public.md"));
            break;
    }

    return 0;
}

static int Check(YaarEnvironment environment, Project project, DataFolder folder, SpikeSettings settings, string? defaultModel, string? model)
{
    Console.WriteLine($"Project {project.Name}, target branch {project.Branch ?? "(default)"}.");
    Console.WriteLine($"Trusted people chosen in YAAR: {DiscoveryService.Chosen(project.Rules).Count}.");
    Console.WriteLine("Local folder: " + folder.Root);
    Console.WriteLine(YaarSource.Describe(environment, project, settings.LocalRepository, settings.NoFetch));
    using var models = new YaarModels(environment);
    Console.WriteLine($"Default model of the project: {defaultModel ?? "none"}. Models:");
    foreach (var known in models.All)
    {
        Console.WriteLine($"  {known.Id} · {known.Price?.ToString() ?? "no price"}");
    }

    if (model is null)
    {
        return 0;
    }

    var problem = models.Probe(model);
    Console.WriteLine(problem is null ? $"{models.Find(model).Id} answers." : $"{model} does not answer: {problem}");
    return problem is null ? 0 : 1;
}

static Dictionary<string, string> Options(string[] args)
{
    string[] flags = ["--other", "--all", "--unclear", "--estimate", "--rework", "--no-fetch", "--unreviewed", "--compared-only"];
    string[] values = ["--project", "--model", "--from", "--to", "--reviewers", "--component-depth", "--limit", "--max-diff-tokens", "--exclude", "--out", "--file",
        "--repo", "--run", "--from-run", "--max-rework-lines"];
    var result = new Dictionary<string, string>(StringComparer.Ordinal);
    for (var i = 0; i < args.Length; i++)
    {
        if (flags.Contains(args[i]))
        {
            result[args[i]] = "";
        }
        else if (values.Contains(args[i]) && i + 1 < args.Length)
        {
            result[args[i]] = args[++i];
        }
        else
        {
            throw new ArgumentException($"unknown option or missing value: '{args[i]}'; run help");
        }
    }

    return result;
}

static int Number(string? text, int otherwise) => text is null ? otherwise
    : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0 ? number
    : throw new ArgumentException($"expected a number above 0, not '{text}'");

static DateTimeOffset Day(string text) => DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
    ? new DateTimeOffset(day)
    : throw new ArgumentException($"expected a date like 2026-11-01, not '{text}'");
