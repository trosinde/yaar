using System.Globalization;
using System.Text.Json;
using Yaar.Application;
using Yaar.Core;
using Yaar.Spike.Knowledge;

Console.OutputEncoding = System.Text.Encoding.UTF8;
const string Usage = """
    Spike "Capture and Replay" (docs/spikes/project-knowledge.md). Reads pull requests, posts nothing, writes only to the local folder.

      selftest [--out <folder>]                  everything on made-up data, no network, no model
      check    --project <name> [--model <id>]   project, trusted people and models; with --model one tiny call
      collect  --project <name> [--from <yyyy-mm-dd>] [--to <yyyy-mm-dd>] [--other] [--reviewers <id,id>] [--component-depth 2]
      capture  --project <name> [--model <id>] [--limit 10 | --all] [--other] [--unclear]
      replay   --project <name> [--model <id>] [--limit 10 | --all] [--other] [--estimate] [--max-diff-tokens 60000] [--exclude <glob,glob>]
      score    --project <name>
      report   --project <name>                  overview.html, review/<pull request>.html, check.html, results.json, report-public.md
      marks    --project <name> [--file <marks.json>]   takes over what was marked on check.html (default: the Downloads folder)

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

    if (command is not ("check" or "collect" or "capture" or "replay" or "score" or "report" or "marks"))
    {
        throw new ArgumentException($"unknown command '{command}'; run help");
    }

    var environment = YaarEnvironment.ForCurrentUser();
    var project = ProjectService.Find(new ProjectService(environment).ProjectsFile(null), Option("--project") ?? throw new ArgumentException("--project is missing"));
    var other = options.ContainsKey("--other");
    int? limit = options.ContainsKey("--all") ? null : Number(Option("--limit"), 10);
    var defaultModel = Directory.Exists(project.Rules) ? RuleConfigFile.Load(project.Rules).DefaultModel : null;
    if (command == "check")
    {
        return Check(environment, project, defaultModel, Option("--model"));
    }

    var folder = new DataFolder(DataFolder.DefaultRoot(project.Name, environment.Variables));
    var workflow = new Workflow(folder, Console.WriteLine);
    switch (command)
    {
        case "collect":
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
            using var source = new YaarSource(environment, project, Console.WriteLine);
            workflow.Collect(new Collector(source), new CollectRequest(from, to, other, reviewers, Number(Option("--component-depth"), 2)));
            break;
        }

        case "capture":
        case "score":
        {
            var model = workflow.Model("capture", Option("--model"), defaultModel);
            using var models = new YaarModels(environment);
            var ask = models.Open(model, folder);
            workflow.Keep("capture", ask.Model);
            if (command == "capture")
            {
                workflow.Capture(new Capturer(ask), other, limit, options.ContainsKey("--unclear"));
            }
            else
            {
                workflow.Score(new Scorer(ask));
            }

            break;
        }

        case "replay":
        {
            var exclude = (Option("--exclude") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var most = Number(Option("--max-diff-tokens"), 60_000);
            using var source = new YaarSource(environment, project, Console.WriteLine);
            if (options.ContainsKey("--estimate"))
            {
                workflow.Replay(null, source, "", other, limit, most, exclude, estimate: true);
                break;
            }

            var model = workflow.Model("replay", Option("--model"), defaultModel);
            using var models = new YaarModels(environment);
            var ask = models.Open(model, folder);
            workflow.Keep("replay", ask.Model);
            workflow.Replay(new Replayer(ask, ask.Model), source, ask.Model, other, limit, most, exclude, estimate: false);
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

static int Check(YaarEnvironment environment, Project project, string? defaultModel, string? model)
{
    Console.WriteLine($"Project {project.Name}, target branch {project.Branch ?? "(default)"}.");
    Console.WriteLine($"Trusted people chosen in YAAR: {DiscoveryService.Chosen(project.Rules).Count}.");
    Console.WriteLine("Local folder: " + new DataFolder(DataFolder.DefaultRoot(project.Name, environment.Variables)).Root);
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
    string[] flags = ["--other", "--all", "--unclear", "--estimate"];
    string[] values = ["--project", "--model", "--from", "--to", "--reviewers", "--component-depth", "--limit", "--max-diff-tokens", "--exclude", "--out", "--file"];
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
