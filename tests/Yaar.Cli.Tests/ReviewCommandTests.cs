using System.Globalization;
using Yaar.Core.Cache;
using Yaar.Core.Gym;

namespace Yaar.Cli.Tests;

public sealed class ReviewCommandTests : IDisposable
{
    private const string Repo = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app";
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _rules;
    private readonly GitRunner _git = new();
    private readonly GymFakeEndpoint _models;
    private readonly FakeAzureDevOps _azure;
    private readonly RoutingHandler _handler;

    public ReviewCommandTests()
    {
        _rules = Path.Join(_temp, "rules-repo");
        var demo = Path.Join(FindRoot(), "demo");
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Join(_rules, Path.GetRelativePath(demo, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        var source = Path.Join(_temp, "source");
        Directory.CreateDirectory(Path.Join(source, "src", "Demo"));
        _git.Check(source, "init", "--quiet", "-b", "main");
        _git.Check(source, "config", "user.name", "YAAR Test");
        _git.Check(source, "config", "user.email", "test@example.local");
        _git.Check(source, "config", "commit.gpgsign", "false");
        File.WriteAllText(Path.Join(source, "README.md"), "demo\n");
        _git.Check(source, "add", "--all");
        _git.Check(source, "commit", "--quiet", "-m", "base");
        var target = _git.Check(source, "rev-parse", "HEAD");
        _git.Check(source, "checkout", "--quiet", "-b", "feature");
        File.WriteAllText(Path.Join(source, "src", "Demo", "OrderWorker.cs"),
            "namespace Demo;\n\npublic sealed class OrderWorker(IOrderQueue queue)\n{\n    public void ProcessNext()\n    {\n        try\n        {\n            queue.Dequeue().Process();\n        }\n        catch (InvalidOperationException)\n        {\n            // ignored\n        }\n    }\n}\n");
        _git.Check(source, "add", "--all");
        _git.Check(source, "commit", "--quiet", "-m", "worker");
        var head = _git.Check(source, "rev-parse", "HEAD");

        _models = new GymFakeEndpoint(["model-a", "model-b", "gpt-4.1-mini"], (_, user, _) => GymFakeEndpoint.Correct(user));
        _azure = new FakeAzureDevOps(new Uri(source).AbsoluteUri, head, target);
        _handler = new RoutingHandler(_models, _azure);
    }

    public void Dispose()
    {
        _handler.Dispose();
        _models.Dispose();
        _azure.Dispose();
        foreach (var file in new DirectoryInfo(_temp).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(_temp, recursive: true);
    }

    private (int ExitCode, string[] Lines) Run(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        string[] all = [.. args, "--repo", Repo, "--reviews", Path.Join(_temp, "reviews")];
        if (args[0] is "run" or "show")
        {
            all = args[0] == "run"
                ? [.. all, "--models-file", Path.Join(_rules, "models", "models.json"), "--cache", Path.Join(_temp, "cache")]
                : [.. all, "--cache", Path.Join(_temp, "cache")];
        }

        var code = ReviewCommand.Run(all, output, n => n == "YAAR_API_KEY" ? "test-key" : null, _handler);
        return (code ?? -1, output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private (int ExitCode, string[] Lines) Pipeline(Dictionary<string, string> environment, params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        string[] all = [.. args, "--reviews", Path.Join(_temp, "reviews"), "--models-file", Path.Join(_rules, "models", "models.json"), "--cache", Path.Join(_temp, "cache")];
        var code = ReviewCommand.Run(all, output, n => n == "YAAR_API_KEY" ? "test-key" : environment.GetValueOrDefault(n), _handler);
        return (code ?? -1, output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static Dictionary<string, string> Build => new()
    {
        ["TF_BUILD"] = "True",
        ["SYSTEM_ACCESSTOKEN"] = "synthetic-build-token",
        ["BUILD_REPOSITORY_URI"] = Repo,
        ["SYSTEM_PULLREQUEST_PULLREQUESTID"] = "42",
    };

    /// <summary>Change rerun-missing-rules: at the same commit nothing runs twice, unless asked for; a single rule always runs.</summary>
    [Fact]
    public void Run_again_keeps_the_results_all_runs_everything_and_one_rule_always_runs()
    {
        UseKnownModelForDemo003();
        Run("run", _rules, "--pr", "42");
        var calls = _models.ChatModels.Count;

        var (code, lines) = Run("run", _rules, "--pr", "42");
        Assert.Equal(0, code);
        Assert.Contains(lines, l => l.StartsWith("Unchanged: all ", StringComparison.Ordinal) && l.Contains("--all", StringComparison.Ordinal));
        Assert.Equal(calls, _models.ChatModels.Count);

        Run("run", _rules, "--pr", "42", "--all");
        Assert.Equal(2 * calls, _models.ChatModels.Count);

        var before = _models.ChatModels.Count;
        Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");
        var (_, single) = Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");
        Assert.Equal(before + 2, _models.ChatModels.Count);
        Assert.Contains(single, l => l.Contains("] DEMO-001 ", StringComparison.Ordinal));
        Assert.DoesNotContain(single, l => l.Contains("] DEMO-004 ", StringComparison.Ordinal));
    }

    [Fact]
    public void Pipeline_check_runs_released_rules_posts_once_and_passes_below_major()
    {
        var (code, lines) = Pipeline(Build, "pipeline", _rules);

        Assert.Equal(0, code);
        Assert.StartsWith("YAAR pull request check · #42 · 1 released rules · 1 findings", lines[0], StringComparison.Ordinal);
        Assert.Contains(lines, l => l.StartsWith("##vso[task.logissue type=warning;sourcepath=src/Demo/OrderWorker.cs;linenumber=", StringComparison.Ordinal) && l.Contains(";code=DEMO-004;]DEMO-004 ", StringComparison.Ordinal));
        Assert.Contains("Comments: 1 posted, 0 already on the pull request.", lines);
        Assert.Equal("Gate: passed, no finding at major or above.", lines[^1]);
        Assert.All(_azure.Requests.Where(r => r.Authorization is not null), r => Assert.Equal("Bearer synthetic-build-token", r.Authorization));
        Assert.Contains("**[minor | ", _azure.Posted.Single(), StringComparison.Ordinal);

        var (again, second) = Pipeline(Build, "pipeline", _rules);
        Assert.Equal(0, again);
        Assert.Contains("Comments: 0 posted, 1 already on the pull request.", second);
        Assert.Single(_azure.Posted);
    }

    [Fact]
    public void Pipeline_check_fails_the_build_at_the_given_severity()
    {
        var (code, lines) = Pipeline(Build, "pipeline", _rules, "--fail-on", "minor", "--no-comments");

        Assert.Equal(2, code);
        Assert.Contains(lines, l => l.StartsWith("##vso[task.logissue type=error;", StringComparison.Ordinal));
        Assert.Equal("Gate: 1 findings at minor or above: action required, the build fails.", lines[^1]);
        Assert.Empty(_azure.Posted);
        Assert.DoesNotContain(lines, l => l.StartsWith("Comments:", StringComparison.Ordinal));

        var (wrong, message) = Pipeline(Build, "pipeline", _rules, "--fail-on", "high");
        Assert.Equal(1, wrong);
        Assert.Equal("error: --fail-on expects critical, major, minor or none, not 'high'", message[^1]);
    }

    [Fact]
    public void Pipeline_check_without_repository_or_pull_request_is_no_command()
    {
        var (code, _) = Pipeline([], "pipeline", _rules);

        Assert.Equal(-1, code);
    }

    [Theory]
    [InlineData("error", "src/a;b.cs", 3, "DEMO-001", "50% done\nnext", "##vso[task.logissue type=error;sourcepath=src/a%3Bb.cs;linenumber=3;code=DEMO-001;]50%AZP25 done%0Anext")]
    [InlineData("warning", null, null, null, "plain", "##vso[task.logissue type=warning;]plain")]
    public void Pipeline_issues_are_escaped(string type, string? file, int? line, string? code, string message, string expected) =>
        Assert.Equal(expected, ReviewCommand.Issue(type, file, line, code, message.Replace("\\n", "\n", StringComparison.Ordinal)));

    [Fact]
    public void Open_pull_requests_are_listed()
    {
        var (code, lines) = Run("prs");

        Assert.Equal(0, code);
        Assert.Equal(new[] { "#42  Add order worker  Demo Author  feature -> main  2026-12-17" }, lines);
    }

    [Fact]
    public void Run_lists_numbered_findings_and_apply_posts_one()
    {
        var (code, lines) = Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");

        Assert.Equal(0, code);
        Assert.Equal("PR 42 Add order worker (Demo Author) feature -> main", lines[0]);
        Assert.Equal("Rules: DEMO-001", lines[1]);
        Assert.Equal("[1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.", lines[2]);
        Assert.Equal("Code: catch (InvalidOperationException)", lines[3]);
        Assert.Equal("Fix: Log the InvalidOperationException.", lines[4]);
        Assert.StartsWith("1 findings · ", lines[5], StringComparison.Ordinal);

        var (applyCode, applied) = Run("apply", "--pr", "42", "--finding", "1");

        Assert.Equal(0, applyCode);
        Assert.Equal("Posted [1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.", applied[0]);
        var post = Assert.Single(_azure.Requests, r => r.Method == HttpMethod.Post);
        Assert.Contains("DEMO-001 No silent catch", post.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_does_not_post_a_comment_again_and_keeps_the_decision_for_the_manager()
    {
        Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");
        Assert.Equal(0, Run("apply", "--pr", "42", "--finding", "1").ExitCode);

        var (code, lines) = Run("apply", "--pr", "42", "--finding", "1");

        Assert.Equal(0, code);
        Assert.Equal("Already on pull request 42: [1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.", lines[0]);
        Assert.Single(_azure.Posted);
        var kept = Assert.Single(Directory.EnumerateFiles(Path.Join(_temp, "reviews"), "*-triage.json"));
        Assert.Contains("\"Decision\": \"Post\"", File.ReadAllText(kept), StringComparison.Ordinal);

        // Without the file of this computer the comment on the pull request alone says it.
        File.Delete(kept);
        Assert.StartsWith("Already on pull request 42: ", Run("apply", "--pr", "42", "--finding", "1").Lines[0], StringComparison.Ordinal);
        Assert.Single(_azure.Posted);
    }

    private (int ExitCode, string Text) Report(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        string[] all = [.. args, "--repo", Repo, "--reviews", Path.Join(_temp, "reviews"), "--cache", Path.Join(_temp, "cache"),
            "--models-file", Path.Join(_rules, "models", "models.json")];
        var code = ReportCommand.Run(all, output, n => n == "YAAR_API_KEY" ? "test-key" : null, _handler,
            now: new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
        return (code ?? -1, output.ToString());
    }

    [Fact]
    public void Report_effectiveness_after_a_review_as_markdown_and_json()
    {
        UseKnownModelForDemo003();
        Assert.Equal(0, Run("run", _rules, "--pr", "42").ExitCode);

        var (code, markdown) = Report("effectiveness", _rules);
        Assert.Equal(0, code);
        Assert.StartsWith("# Rule effectiveness · app", markdown, StringComparison.Ordinal);
        Assert.Contains("| DEMO-004 | released | 1 |", markdown, StringComparison.Ordinal);

        var (jsonCode, json) = Report("effectiveness", _rules, "--format", "json");
        Assert.Equal(0, jsonCode);
        var rules = System.Text.Json.Nodes.JsonNode.Parse(json)!["rules"]!.AsArray();
        Assert.Contains(rules, r => r!["ruleId"]!.GetValue<string>() == "DEMO-004");

        var file = Path.Join(_temp, "effectiveness.md");
        var (outCode, written) = Report("effectiveness", _rules, "--out", file);
        Assert.Equal(0, outCode);
        Assert.StartsWith("Written: ", written, StringComparison.Ordinal);
        Assert.StartsWith("# Rule effectiveness", File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact]
    public void Report_quality_with_observe_counts_observe_rules()
    {
        // Change fix-quality-report-rule-scope.
        UseKnownModelForDemo003();
        Assert.Equal(0, Run("run", _rules, "--pr", "42").ExitCode);

        var (code, markdown) = Report("quality", _rules, "--open-prs", "--with-observe");

        Assert.Equal(0, code);
        Assert.Contains("reviewed · released and observe rules", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_refuses_wrong_options()
    {
        Assert.Equal((1, "error: --format expects md or json"), First(Report("quality", _rules, "--format", "csv")));
        Assert.Equal((1, "error: --format expects md or csv"), First(Report("costs", _rules, "--format", "json")));
        Assert.Equal((1, "error: --from is after --to"), First(Report("coverage", _rules, "--from", "2026-12-31", "--to", "2026-12-01")));
        Assert.Equal((1, "error: --to: expected a date like 2026-12-31"), First(Report("coverage", _rules, "--to", "31.12.2026")));
        Assert.Equal((1, "error: unknown option --bogus"), First(Report("quality", _rules, "--bogus")));
        Assert.Equal(1, Report("trend", _rules).ExitCode);

        static (int, string) First((int ExitCode, string Text) result) => (result.ExitCode, result.Text.Split('\n')[0].TrimEnd('\r'));
    }

    /// <summary>DEMO-003 uses gpt-4.1, which the fake endpoint does not list; the active rules need a known model.</summary>
    private void UseKnownModelForDemo003()
    {
        var file = Path.Join(_rules, "rules", "resources", "dispose-fields.md");
        var text = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), @"^model: gpt-4\.1(\r?)$", "model: gpt-4.1-mini$1",
            System.Text.RegularExpressions.RegexOptions.Multiline);
        File.WriteAllText(file, text);
    }

    [Fact]
    public void Review_of_the_active_rules_records_usage_and_a_single_rule_counts_for_cost_only()
    {
        var stats = Path.Join(_temp, "stats");
        UseKnownModelForDemo003();
        _git.Check(_rules, "init", "--quiet");
        _git.Check(_rules, "remote", "add", "origin", "https://dev.example.local/org/project/_git/rules");

        var (code, lines) = Run("run", _rules, "--pr", "42", "--stats", stats);

        Assert.Equal(0, code);
        Assert.Contains("Usage statistics: recorded; collect with: yaar stats collect", lines);
        var record = Assert.Single(new Yaar.Core.Stats.UsageOutbox(stats).Pending()).Record;
        Assert.Equal("https://dev.example.local/org/project/_git/rules", record.RulesRepository);
        Assert.Equal((Repo, 42, "local"), (record.Repository, record.PullRequest, record.Origin));
        Assert.Equal(new[] { "DEMO-003", "DEMO-004" }, record.Rules.Select(r => r.Id));
        Assert.All(record.Rules, r => Assert.Equal(Yaar.Core.Review.RuleOutcome.Finding, r.Outcome));

        Assert.All(record.Rules, r => Assert.NotNull(r.Status));

        var (_, single) = Run("run", _rules, "--pr", "42", "--rule", "DEMO-001", "--stats", stats);

        Assert.DoesNotContain(single, l => l.StartsWith("Usage statistics:", StringComparison.Ordinal));
        var records = new Yaar.Core.Stats.UsageOutbox(stats).Pending().Select(p => p.Record).ToList();
        Assert.Equal(2, records.Count);
        var test = Assert.Single(records, r => r.Kind == Yaar.Core.Stats.UsageRecord.RuleTestKind);
        Assert.Equal("DEMO-001", Assert.Single(test.Rules).Id);
        Assert.False(test.CountsForUsage);
    }

    [Fact]
    public void Review_without_rule_remote_keeps_the_cost_on_this_computer()
    {
        var stats = Path.Join(_temp, "stats");
        UseKnownModelForDemo003();

        var (_, lines) = Run("run", _rules, "--pr", "42", "--stats", stats);

        Assert.Contains("Usage statistics: not collected, the rule folder has no remote 'origin'; costs are counted on this computer only.", lines);
        var record = Assert.Single(new Yaar.Core.Stats.UsageOutbox(stats).Pending()).Record;
        Assert.StartsWith(Yaar.Core.Stats.UsageRecord.LocalPrefix, record.RulesRepository, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_performance_counts_the_recorded_times()
    {
        var stats = Path.Join(_temp, "stats");
        UseKnownModelForDemo003();
        Assert.Equal(0, Run("run", _rules, "--pr", "42", "--stats", stats).ExitCode);
        var record = Assert.Single(new Yaar.Core.Stats.UsageOutbox(stats).Pending()).Record;
        Assert.NotNull(record.Seconds);
        Assert.All(record.Rules, r => Assert.NotNull(r.Seconds));

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var code = ReportCommand.Run(["performance", _rules, "--repo", Repo, "--format", "json"], output,
            n => n switch { "YAAR_API_KEY" => "test-key", "YAAR_STATS" => stats, _ => null }, _handler, now: DateTimeOffset.UtcNow.AddMinutes(1));

        Assert.Equal(0, code);
        using var json = System.Text.Json.JsonDocument.Parse(output.ToString());
        var day = json.RootElement.GetProperty("periods")[0];
        Assert.Equal(("Day", 1, 1), (day.GetProperty("name").GetString(), day.GetProperty("reviews").GetInt32(), day.GetProperty("pullRequests").GetInt32()));
        var rules = json.RootElement.GetProperty("rules").EnumerateArray().Select(r => r.GetProperty("ruleId").GetString()!).ToList();
        Assert.Equal(record.Rules.Select(r => r.Id).Order(StringComparer.Ordinal), rules.Order(StringComparer.Ordinal));
        Assert.Equal(0, json.RootElement.GetProperty("withoutTime").GetInt32());
    }

    [Fact]
    public void Run_narrows_to_category_and_status()
    {
        var (code, lines) = Run("run", _rules, "--pr", "42", "--category", "naming", "--status", "released", "--stats", Path.Join(_temp, "stats"));

        Assert.Equal(0, code);
        Assert.Equal("Rules: DEMO-004", lines[1]);
    }

    [Fact]
    public void Run_without_a_matching_rule_asks_no_model()
    {
        var (code, lines) = Run("run", _rules, "--pr", "42", "--category", "resources", "--status", "released");

        Assert.Equal(0, code);
        Assert.Equal("No rules to run: no enabled rule matches category resources · released.", lines[1]);
        Assert.Empty(_models.ChatModels);
    }

    [Fact]
    public void Run_refuses_category_with_rule_and_an_unknown_status()
    {
        var (code, lines) = Run("run", _rules, "--pr", "42", "--rule", "DEMO-001", "--category", "code");

        Assert.Equal(1, code);
        Assert.Equal("error: --category and --status do not combine with --rule", lines[0]);

        (code, lines) = Run("run", _rules, "--pr", "42", "--status", "draft");

        Assert.Equal(1, code);
        Assert.Equal("error: --status expects observe or released", lines[0]);
    }

    [Fact]
    public void Overview_shows_what_needs_attention_and_all_on_request()
    {
        UseKnownModelForDemo003();
        Run("run", _rules, "--pr", "42", "--stats", Path.Join(_temp, "stats"));

        var (code, lines) = Run("overview", _rules, "--pr", "42,43");

        Assert.Equal(0, code);
        Assert.StartsWith("Review overview · app · all categories · observe + released · 2 pull requests · 2 rules · ", lines[0], StringComparison.Ordinal);
        Assert.Equal("1 pull request with findings · 1 not reviewed", lines[1]);
        Assert.Equal("### naming · 1 rule · 1 finding in 1 pull request", lines[2]);
        Assert.Equal("|  | PR | Title | Author | DEMO-004 | Findings | USD |", lines[3]);
        Assert.StartsWith("| ⚪ | #42 | Add order worker | Demo Author | ⚪ 1 | ⚪ 1 | ", lines[5], StringComparison.Ordinal);
        Assert.StartsWith("|  | Hits |  |  | 1 / 1 | 1 in 1 of 2 PRs | ", lines[6], StringComparison.Ordinal);
        Assert.Equal("### resources · 1 rule · 1 finding in 1 pull request", lines[7]);
        Assert.Equal("|  | PR | Title | Author | DEMO-003 ᵒ | Findings | USD |", lines[8]);
        Assert.StartsWith("| 🔴 | #42 | Add order worker | Demo Author | 🔴 1 | 🔴 1 | ", lines[10], StringComparison.Ordinal);
        Assert.Contains("Not reviewed: #43", lines);
        Assert.DoesNotContain(_azure.Requests, r => r.Method == HttpMethod.Post);
        Assert.StartsWith("[Open the overview in the browser](file:///", lines[^1], StringComparison.Ordinal);
        var page = new Uri(lines[^1].Split('(', ')')[1]).LocalPath;
        Assert.EndsWith("-overview.html", page, StringComparison.Ordinal);
        Assert.Contains("Add order worker", File.ReadAllText(page), StringComparison.Ordinal);

        (code, lines) = Run("overview", _rules, "--pr", "42", "--all");

        Assert.Equal(0, code);
        Assert.Equal("| PR | Title | Author | DEMO-004 | Findings | USD |", lines[2]);
        Assert.Equal("| PR | Title | Author | DEMO-003 ᵒ | Findings | USD |", lines[7]);
    }

    [Fact]
    public void Open_without_pull_requests_needs_an_earlier_overview()
    {
        var (code, lines) = Run("overview", _rules, "--open");

        Assert.Equal(1, code);
        Assert.StartsWith("error: no overview yet", lines[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Console_table_counts_the_severity_circles_as_two_columns()
    {
        Assert.Equal(4, TextTable.Width("🔴 1"));
        Assert.Equal(4, TextTable.Width("⚪ 1"));
        Assert.Equal(1, TextTable.Width("✓"));
    }

    [Fact]
    public void Apply_refuses_when_the_pull_request_changed()
    {
        Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");
        _azure.SourceCommit = new string('c', 40);

        var (code, lines) = Run("apply", "--pr", "42", "--finding", "1");

        Assert.Equal(1, code);
        Assert.StartsWith("error: pull request changed since the review", lines[0], StringComparison.Ordinal);
        Assert.DoesNotContain(_azure.Requests, r => r.Method == HttpMethod.Post);
    }

    [Fact]
    public void False_positive_becomes_a_good_case()
    {
        Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");

        var (code, lines) = Run("false-positive", _rules, "--pr", "42", "--finding", "1", "--reason", "Logged by the caller.");

        Assert.Equal(0, code);
        Assert.StartsWith("Added 'good: false positive in pull request 42 src/Demo/OrderWorker.cs:11' to DEMO-001", lines[0], StringComparison.Ordinal);
        var text = File.ReadAllText(Path.Join(_rules, Assert.Single(ExpectedFindings.FeedbackFiles(_rules, "DEMO-001"))));
        Assert.Contains("- repo: file://", text, StringComparison.Ordinal);
        Assert.Contains("- reason: Logged by the caller.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Draft_rule_run_says_nothing_is_posted()
    {
        var (_, lines) = Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");

        Assert.StartsWith("Rule improvement: nothing is posted.", lines[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void Show_marks_the_finding_line_in_the_code()
    {
        Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");

        var (code, lines) = Run("show", "--pr", "42", "--context", "2");

        Assert.Equal(0, code);
        Assert.EndsWith("· 1 findings · rules DEMO-001 · nothing is posted", lines[0], StringComparison.Ordinal);
        Assert.Equal("### [1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.", lines[1]);
        Assert.Equal("Fix: Log the InvalidOperationException.", lines[2]);
        Assert.Equal("```", lines[3]);
        Assert.Equal("9 |             queue.Dequeue().Process();", lines[4]);
        Assert.Equal(">>   11 |         catch (InvalidOperationException)", lines[6]);
        Assert.Equal("13 |             // ignored", lines[8]);
        Assert.Equal("```", lines[9]);
        Assert.DoesNotContain(_azure.Requests, r => r.Method == HttpMethod.Post);
    }

    [Fact]
    public void Missed_problem_becomes_a_bad_case()
    {
        Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");

        var (code, lines) = Run("missed", _rules, "--pr", "42", "--rule", "DEMO-001", "--file", "src/Demo/OrderWorker.cs", "--line", "13");

        Assert.Equal(0, code);
        Assert.StartsWith("Added 'bad: missed in pull request 42 src/Demo/OrderWorker.cs:13' to DEMO-001", lines[0], StringComparison.Ordinal);
        var cases = File.ReadAllText(Path.Join(_rules, Assert.Single(ExpectedFindings.FeedbackFiles(_rules, "DEMO-001"))));
        Assert.Contains("- expect: finding", cases, StringComparison.Ordinal);
        Assert.Contains("- line: 13", cases, StringComparison.Ordinal);
        Assert.DoesNotContain("- reason:", cases, StringComparison.Ordinal);
    }

    [Fact]
    public void Missed_problem_takes_a_comment()
    {
        Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");

        var (code, _) = Run("missed", _rules, "--pr", "42", "--rule", "DEMO-001", "--file", "src/Demo/OrderWorker.cs", "--line", "11",
            "--comment", "The exception is swallowed.");

        Assert.Equal(0, code);
        var cases = File.ReadAllText(Path.Join(_rules, Assert.Single(ExpectedFindings.FeedbackFiles(_rules, "DEMO-001"))));
        Assert.Contains("- reason: The exception is swallowed.", cases, StringComparison.Ordinal);
    }

    [Fact]
    public void Missed_with_unknown_rule_is_refused()
    {
        Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");

        var (code, lines) = Run("missed", _rules, "--pr", "42", "--rule", "DEMO-999", "--file", "a.cs");

        Assert.Equal(1, code);
        Assert.StartsWith("error: rule DEMO-999 is not in", lines[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_finding_is_refused()
    {
        Run("run", _rules, "--pr", "42", "--rule", "DEMO-001");

        var (code, lines) = Run("apply", "--pr", "42", "--finding", "7");

        Assert.Equal(1, code);
        Assert.Equal("error: finding '7' is not in the review", lines[0]);
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }
}
