using System.Globalization;
using System.Text;
using System.Text.Json;
using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Models;

namespace Yaar.Application;

/// <summary>A synthetic case the improvement proposes.</summary>
public sealed record ProposedCase(string Name, Expectation Expect, string File, int? Line, string Code);

/// <summary>What "Improve" proposes for one rule (change add-rule-improve): the diagnosis of the three steps, the rule text
/// after the change and the change as a diff, and a synthetic case. Kept locally until accepted or rejected.</summary>
/// <param name="Diagnosis"><c>overlap</c>, <c>not-seen</c>, <c>too-narrow</c>, <c>too-broad</c>, <c>case</c> or <c>none</c>.</param>
/// <param name="Overlap">The rule that already finds the same problem; null when none does.</param>
/// <param name="Evidence">Which case and run shows the diagnosis.</param>
/// <param name="RuleText">The rule file after the change; null when the text stays.</param>
/// <param name="GateBefore">Gate 1 of the latest measurement, for the record of the attempt.</param>
public sealed record ImproveProposal(
    string RuleId, int Round, DateTimeOffset Time, string Diagnosis, string? Overlap, string Evidence, string Summary,
    string? RuleText, string Diff, IReadOnlyList<string> Changed, ProposedCase? Case, string GateBefore, decimal? CostUsd)
{
    /// <summary>"Step 2 · too broad" and the like, for the page.</summary>
    public string Step => Diagnosis switch
    {
        "overlap" => "Step 1 · overlap with " + (Overlap ?? "another rule"),
        "not-seen" => "Step 2 · the model does not see what it needs",
        "too-narrow" => "Step 2 · too narrow",
        "too-broad" => "Step 2 · too broad",
        "case" => "Step 3 · the case is the problem",
        _ => "No clear cause",
    };

    /// <summary>True when accepting changes the rule text or adds a case.</summary>
    public bool HasChange => RuleText is not null || Case is not null;
}

/// <summary>What "Accept" did: the rule text, the case and the record in <c>improvements.md</c>; measure again next.</summary>
public sealed record ImproveAccepted(string RuleId, int Round, bool RuleChanged, string? CaseName, string Record);

/// <summary>"Improve" without OpenCode (change add-rule-improve, decision 118): one model call reads the rule, its cases, the
/// newest gym result, the feedback from reviews and earlier attempts, and goes through the steps of the skill
/// <c>yaar-gym-improve</c> – overlap with another rule, the model does not see what it needs, too narrow or
/// too broad, the case is the problem. The proposal is a diff; "Accept" writes it, adds the case and records the attempt; then the gym measures again. At most three rounds, then the
/// person decides. Nothing is committed.</summary>
public sealed class RuleImproveService(YaarEnvironment environment)
{
    public const int MaxRounds = 3;

    /// <summary>Folder of the open proposals; else <c>&lt;LocalApplicationData&gt;/yaar/improve</c>.</summary>
    public const string FolderVariable = "YAAR_IMPROVE";

    public const string ImprovementsFile = "improvements.md";

    private const int MaxCodeLines = 80;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>One model call with the default model of <c>yaar.json</c>, priced by the length of what it reads.</summary>
    public CostEstimate Estimate(string root, string ruleId)
    {
        var input = Input(root, Rule(root, ruleId), RuleLoader.Load(root)).Length / 4;
        var model = RuleLoader.Load(root).Config.DefaultModel;
        ModelPrice? price = null;
        try
        {
            price = model is null ? null : _environment.LoadModelSettings(null).Prices.GetValueOrDefault(model);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or JsonException)
        {
            price = null;
        }

        return price is null ? new CostEstimate(1, null, 0, 1) : new CostEstimate(1, Math.Round(price.Cost(input, 1500), 3), 0);
    }

    /// <summary>The round the next proposal would be, 1 to <see cref="MaxRounds"/>; above it the person decides.</summary>
    public static int NextRound(string root, string ruleId) => Rounds(root, ruleId) + 1;

    /// <summary>Asks the model for a proposal. <paramref name="caseOnly"/> skips to step 3 ("Reject · go to step 3"): the text
    /// stays, only a case. Refused after <see cref="MaxRounds"/> accepted rounds.</summary>
    public ImproveProposal Diagnose(string root, string ruleId, bool caseOnly, DateTimeOffset now, CancellationToken cancel = default)
    {
        var round = NextRound(root, ruleId);
        if (round > MaxRounds)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"{ruleId}: {MaxRounds} rounds done; decide yourself – go on in OpenCode, change the cases, or retire the rule"));
        }

        var rules = RuleLoader.Load(root);
        var rule = Rule(root, ruleId);
        var model = rules.Config.DefaultModel
            ?? throw new InvalidOperationException($"{YaarConfig.FileName} has no defaultModel; set it under Settings › Models or with yaar models default");
        using var access = _environment.OpenModels(null);
        var info = access.Catalog().Require(model);
        var result = access.Gateway().RunAsync(info, Prompt(caseOnly), Input(root, rule, rules), cancellationToken: cancel).GetAwaiter().GetResult();
        var answer = result.Json;

        var original = File.ReadAllText(Path.Join(root, rule.RelativePath)).Replace("\r\n", "\n", StringComparison.Ordinal);
        var text = original;
        var changed = new List<string>();
        if (!caseOnly)
        {
            foreach (var (heading, field) in new[] { ("Instructions", "instructions"), ("Fail when", "fail"), ("Do not flag", "doNotFlag") })
            {
                if (Strings(answer, field) is { Count: > 0 } items)
                {
                    var next = ReplaceSection(text, heading, items);
                    if (next != text)
                    {
                        text = next;
                        changed.Add(heading);
                    }
                }
            }

            if (Strings(answer, "context") is { Count: > 0 } context && AddToSection(text, "Context", context) is var withContext && withContext != text)
            {
                text = withContext;
                changed.Add("Context");
            }

            if (Strings(answer, "appliesTo").Where(g => !g.Contains('"', StringComparison.Ordinal) && !g.Contains('\\', StringComparison.Ordinal)).ToList() is { Count: > 0 } globs
                && ReplaceAppliesTo(text, globs) is var withGlobs && withGlobs != text)
            {
                text = withGlobs;
                changed.Add("applies_to");
            }
        }

        var diagnosis = Text(answer, "diagnosis").ToLowerInvariant();
        diagnosis = caseOnly ? "case" : diagnosis is "overlap" or "not-seen" or "too-narrow" or "too-broad" or "case" ? diagnosis : "none";
        var overlap = Text(answer, "overlap");
        var proposal = new ImproveProposal(
            ruleId, round, now, diagnosis, rules.Rules.Any(r => r.Id == overlap && r.Id != ruleId) ? overlap : null,
            OneLine(Text(answer, "evidence")), OneLine(Text(answer, "summary")),
            text == original ? null : text, text == original ? "" : Diff(original, text), changed, Case(answer, rule), Gate(root, ruleId), result.CostUsd);
        Directory.CreateDirectory(Folder(root));
        File.WriteAllText(ProposalFile(root, ruleId), JsonSerializer.Serialize(proposal, Json));
        return proposal;
    }

    /// <summary>The open proposal of the rule, or null.</summary>
    public ImproveProposal? Proposal(string root, string ruleId)
    {
        var file = ProposalFile(root, ruleId);
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<ImproveProposal>(File.ReadAllText(file), Json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Writes the proposed rule text (restored when it no longer loads), adds the case and appends the attempt to
    /// <c>evaluation/results/&lt;rule&gt;/improvements.md</c>. Measure again next.</summary>
    public ImproveAccepted Accept(string root, string ruleId, DateOnly today)
    {
        var proposal = Proposal(root, ruleId) ?? throw new InvalidOperationException($"{ruleId}: no proposal to accept; click Improve first");
        var rule = Rule(root, ruleId);
        var file = Path.Join(root, rule.RelativePath);
        var original = File.ReadAllText(file);
        if (proposal.RuleText is { } text)
        {
            File.WriteAllText(file, text);
            var reloaded = RuleLoader.Load(root);
            if (!reloaded.Rules.Any(r => r.Id == ruleId))
            {
                File.WriteAllText(file, original);
                throw new InvalidOperationException($"{ruleId}: the changed rule did not load and was restored: "
                    + string.Join("; ", reloaded.Errors.Where(e => e.File == rule.RelativePath)));
            }
        }

        string? caseName = null;
        if (proposal.Case is { } proposed)
        {
            var existing = ExpectedFindings.Load(root).For(ruleId).Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
            caseName = proposed.Name;
            for (var i = 2; existing.Contains(caseName); i++)
            {
                caseName = string.Create(CultureInfo.InvariantCulture, $"{proposed.Name} ({i})");
            }

            AddCase.Add(root, ruleId, caseName, proposed.Expect, proposed.File, proposed.Code, proposed.Line);
        }

        var changes = new List<string>(proposal.Changed);
        if (caseName is not null)
        {
            changes.Add("case \"" + caseName + "\"");
        }

        var record = string.Create(CultureInfo.InvariantCulture,
            $"- {today:yyyy-MM-dd} round {proposal.Round} (YAAR Improve): {proposal.Step} – {proposal.Summary} · changed: {(changes.Count == 0 ? "nothing" : string.Join(", ", changes))} · gate 1 before: {proposal.GateBefore}");
        var improvements = Path.Join(root, "evaluation", "results", ruleId, ImprovementsFile);
        Directory.CreateDirectory(Path.GetDirectoryName(improvements)!);
        File.AppendAllText(improvements, (File.Exists(improvements) ? "" : $"# Improvements of {ruleId}\n\n") + record + "\n");
        File.Delete(ProposalFile(root, ruleId));
        return new ImproveAccepted(ruleId, proposal.Round, proposal.RuleText is not null, caseName, record);
    }

    /// <summary>Drops the open proposal; nothing changes.</summary>
    public void Reject(string root, string ruleId)
    {
        var file = ProposalFile(root, ruleId);
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }

    /// <summary>Rounds accepted since the newest measurement in which a model passed gate 1, read from
    /// <c>improvements.md</c>.</summary>
    private static int Rounds(string root, string ruleId)
    {
        var improvements = Path.Join(root, "evaluation", "results", ruleId, ImprovementsFile);
        if (!File.Exists(improvements))
        {
            return 0;
        }

        var passed = GymReport.ResultFiles(root, ruleId).Select(f => GymResults.Read(Path.Join(root, f), f)).FirstOrDefault(r => r.Proposal is not null)?.Started;
        return File.ReadAllLines(improvements)
            .Where(l => l.Contains("(YAAR Improve)", StringComparison.Ordinal))
            .Select(l => DateOnly.TryParseExact(l.Length > 12 ? l[2..12] : "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : (DateOnly?)null)
            .Count(day => day is { } d && (passed is null || d >= DateOnly.FromDateTime(passed.Value.UtcDateTime)));
    }

    private static Rule Rule(string root, string ruleId) =>
        RuleLoader.Load(root).Rules.FirstOrDefault(r => r.Id == ruleId) ?? throw new InvalidOperationException($"rule '{ruleId}' not found or invalid");

    private static string Prompt(bool caseOnly) =>
        "You improve a code review rule that does not pass its test cases in the gym. Go through three steps and stop at the first "
        + "that applies. Step 1 overlap: another rule of the list finds the same problem; then name it and change nothing. Step 2: first "
        + "ask whether the model that checks the rule sees what it needs. It gets the changed files that match applies_to as a diff with "
        + "three lines around each change and nothing else; it can read a file with read_file when it is part of the change or the rule "
        + "names its path; it can see the names in one folder with list_folder only when the rule names "
        + "list_folder; it cannot search. If something is missing, the diagnosis is not-seen: say in instructions which file to read "
        + "with read_file (when its name differs per folder: which folder to list with list_folder, and at most how many "
        + "folders), add to context what it cannot know (lines are added, none is removed; write <path: what it holds> for a path "
        + "you do not know), or return the whole new appliesTo list. If no reading helps because the whole code base is needed, say in "
        + "the summary that an analyzer or an architecture test fits better. Otherwise the "
        + "rule is too narrow (it hangs on names, files or wording the case does not have; it misses the bad case) or too broad "
        + "(findings at the wrong place, vague findings, findings on a good case); several feedback reasons alike are one missing "
        + "\"Do not flag\". Then rewrite only the sections Instructions, Fail when and Do not flag. Step 3: the case is the problem; "
        + "then propose one synthetic case that clearly has the problem or clearly does not. Never repeat an earlier attempt. Never "
        + "name a person, a project or a real file; the code of a case is invented. Feedback may link pages you cannot open: never "
        + "guess what they say, and name in the evidence the links you did not read. "
        + (caseOnly ? "Only step 3 now: the rule text stays as it is, propose one case. " : "")
        + "Answer only with JSON: {\"diagnosis\":\"overlap|not-seen|too-narrow|too-broad|case|none\",\"overlap\":\"<rule id or null>\","
        + "\"evidence\":\"<which case and run shows it>\",\"summary\":\"<one or two sentences>\",\"instructions\":[\"…\"] or null,"
        + "\"fail\":[\"…\"] or null,\"doNotFlag\":[\"…\"] or null,\"context\":[\"…\"] or null,\"appliesTo\":[\"<glob>\"] or null,\"case\":{\"name\":\"synthetic …\",\"expect\":\"finding|clean\","
        + "\"file\":\"<invented path>\",\"line\":<number or null>,\"code\":\"<the file>\"} or null}.";

    /// <summary>What the model reads: the rule file, its cases, the newest result, feedback, earlier attempts, the other rules
    /// of the category.</summary>
    internal static string Input(string root, Rule rule, RuleSet rules)
    {
        var text = new StringBuilder("Rule file ").Append(rule.RelativePath).Append(":\n")
            .Append(File.ReadAllText(Path.Join(root, rule.RelativePath)).Replace("\r\n", "\n", StringComparison.Ordinal)).Append("\n\nCases:\n");
        foreach (var testCase in ExpectedFindings.Load(root).For(rule.Id))
        {
            text.Append("### ").Append(testCase.Name).Append(" (expect ").Append(testCase.Expect == Expectation.Finding ? "finding" : "clean");
            if (testCase.File is { } file)
            {
                text.Append(", ").Append(file).Append(testCase.Line is { } line ? ":" + line.ToString(CultureInfo.InvariantCulture) : "");
            }

            text.Append(")\n");
            if (testCase.Reason is { Length: > 0 } reason)
            {
                // The comment with its lines (change change-finding-decision-area, D8): lists and code stay readable.
                text.Append(testCase.Expect == Expectation.Finding
                        ? "Feedback: the rule missed this problem; the person said:\n"
                        : "Feedback: the rule reported \"" + (testCase.Reported ?? "") + "\"; wrong because:\n")
                    .Append(string.Join('\n', reason.Split('\n').Select(l => "> " + l))).Append('\n');
                if (CommentMarkdown.Links(reason) is { Count: > 0 } links)
                {
                    text.Append("Links in this feedback, not opened here: ").Append(string.Join(", ", links)).Append('\n');
                }
            }

            foreach (var caseFile in testCase.Files.Take(2))
            {
                var lines = caseFile.Content.Split('\n');
                text.Append("```").Append(caseFile.Path).Append('\n').Append(string.Join('\n', lines.Take(MaxCodeLines)))
                    .Append(lines.Length > MaxCodeLines ? "\n…" : "").Append("\n```\n");
                if (!Glob.Matches(rule.AppliesTo, caseFile.Path))
                {
                    text.Append("(does not match applies_to: the model never got this file)\n");
                }
            }

            if (testCase.PullRequest is not null)
            {
                text.Append("(a pull request case; its code is not shown)\n");
            }
        }

        text.Append("\nNewest gym result:\n").Append(Result(root, rule.Id));
        var improvements = Path.Join(root, "evaluation", "results", rule.Id, ImprovementsFile);
        if (File.Exists(improvements))
        {
            text.Append("\nEarlier attempts:\n").Append(File.ReadAllText(improvements));
        }

        text.Append("\nOther rules of the category ").Append(rule.Category).Append(":\n")
            .Append(CommentAnalysisService.RuleIndex(rules.Rules.Where(r => r.Category == rule.Category && r.Id != rule.Id)));
        return text.ToString();
    }

    /// <summary>Per model and case: hits of runs and up to two messages of runs that missed.</summary>
    private static string Result(string root, string ruleId)
    {
        var files = GymReport.ResultFiles(root, ruleId);
        if (files.Count == 0)
        {
            return "(not measured yet)\n";
        }

        var text = new StringBuilder();
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Join(root, files[0])));
            foreach (var model in Elements(document.RootElement, "models"))
            {
                text.Append("Model ").Append(Text(model, "model")).Append(Bool(model, "gate1") ? " passes gate 1\n" : " fails gate 1\n");
                foreach (var testCase in Elements(model, "cases"))
                {
                    var runs = Elements(testCase, "runs");
                    text.Append("- ").Append(Text(testCase, "name")).Append(" (").Append(Text(testCase, "expect")).Append("): ")
                        .Append(runs.Count(r => Bool(r, "hit")).ToString(CultureInfo.InvariantCulture)).Append(" of ")
                        .Append(runs.Count.ToString(CultureInfo.InvariantCulture)).Append(" runs right\n");
                    foreach (var message in runs.Where(r => !Bool(r, "hit")).SelectMany(r => Elements(r, "findings")).Select(f => Text(f, "message"))
                        .Where(m => m.Length > 0).Distinct(StringComparer.Ordinal).Take(2))
                    {
                        text.Append("  wrong run reported: ").Append(OneLine(message)).Append('\n');
                    }
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            text.Append("(result not readable)\n");
        }

        return text.ToString();
    }

    /// <summary>"model-a: bad 2/5, good 5/5" of the newest result; "not measured" without one.</summary>
    private static string Gate(string root, string ruleId)
    {
        var files = GymReport.ResultFiles(root, ruleId);
        if (files.Count == 0)
        {
            return "not measured";
        }

        var stored = GymResults.Read(Path.Join(root, files[0]), files[0]);
        return string.Join("; ", stored.Models.Select(m => m.Id + ": " + string.Join(", ", m.Cases.Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Name} {c.Hits}/{c.Runs}")))))
            + (stored.Proposal is null ? " (no model passed)" : " (passed with " + stored.Proposal + ")");
    }

    /// <summary>Replaces the list of a section by <paramref name="items"/>; adds "Do not flag" before "Finding" when missing.</summary>
    internal static string ReplaceSection(string text, string heading, List<string> items)
    {
        var body = "## " + heading + "\n\n" + string.Concat(items.Select(i => "- " + i + "\n")) + "\n";
        var lines = text.Split('\n').ToList();
        var start = lines.FindIndex(l => l.TrimEnd() == "## " + heading);
        if (start < 0)
        {
            var finding = lines.FindIndex(l => l.TrimEnd() == "## Finding");
            if (finding < 0)
            {
                return text.TrimEnd('\n') + "\n\n" + body.TrimEnd('\n') + "\n";
            }

            lines.Insert(finding, body.TrimEnd('\n') + "\n");
            return string.Join('\n', lines);
        }

        var end = lines.FindIndex(start + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
        var after = end < 0 ? [] : lines.Skip(end);
        return string.Join('\n', lines.Take(start).Append(body.TrimEnd('\n')).Append("").Concat(after));
    }

    /// <summary>Adds <paramref name="items"/> at the end of a section and keeps what stands there (a table of paths, for
    /// example); a missing section is added before "Finding". Items that stand there already are left out.</summary>
    internal static string AddToSection(string text, string heading, List<string> items)
    {
        var lines = text.Split('\n').ToList();
        var start = lines.FindIndex(l => l.TrimEnd() == "## " + heading);
        if (start < 0)
        {
            return ReplaceSection(text, heading, items);
        }

        var next = lines.FindIndex(start + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
        var end = next < 0 ? lines.Count : next;
        var known = lines.Skip(start).Take(end - start).Select(l => l.Trim()).ToHashSet(StringComparer.Ordinal);
        var added = items.Select(i => "- " + i).Where(i => !known.Contains(i)).ToList();
        if (added.Count == 0)
        {
            return text;
        }

        while (end > start + 1 && lines[end - 1].Trim().Length == 0)
        {
            end--;
        }

        // A list after a table or a paragraph needs an empty line.
        var gap = lines[end - 1].StartsWith("- ", StringComparison.Ordinal) ? Array.Empty<string>() : [""];
        lines.InsertRange(end, gap.Concat(added));
        return string.Join('\n', lines);
    }

    /// <summary>Replaces the list <c>applies_to</c> of the front matter, or adds it.</summary>
    internal static string ReplaceAppliesTo(string text, List<string> globs)
    {
        var lines = text.Split('\n').ToList();
        var end = lines.FindIndex(1, l => l.TrimEnd() == "---");
        if (lines[0].TrimEnd() != "---" || end < 0)
        {
            return text;
        }

        var at = lines.FindIndex(l => l.StartsWith("applies_to:", StringComparison.Ordinal));
        if (at < 0 || at > end)
        {
            at = end;
        }
        else
        {
            var after = at + 1;
            while (after < end && (lines[after].StartsWith(' ') || lines[after].StartsWith('-')))
            {
                after++;
            }

            lines.RemoveRange(at, after - at);
        }

        lines.InsertRange(at, globs.Select(g => "  - \"" + g + "\"").Prepend("applies_to:"));
        return string.Join('\n', lines);
    }

    /// <summary>A line diff: removed lines with "- ", added lines with "+ ", two lines of context around each change.</summary>
    internal static string Diff(string before, string after)
    {
        var a = before.Split('\n');
        var b = after.Split('\n');
        var lcs = new int[a.Length + 1][];
        for (var i = 0; i <= a.Length; i++)
        {
            lcs[i] = new int[b.Length + 1];
        }

        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                lcs[i][j] = a[i] == b[j] ? lcs[i + 1][j + 1] + 1 : Math.Max(lcs[i + 1][j], lcs[i][j + 1]);
            }
        }

        var lines = new List<(char Kind, string Text)>();
        int x = 0, y = 0;
        while (x < a.Length || y < b.Length)
        {
            if (x < a.Length && y < b.Length && a[x] == b[y])
            {
                lines.Add((' ', a[x++]));
                y++;
            }
            else if (x < a.Length && (y == b.Length || lcs[x + 1][y] >= lcs[x][y + 1]))
            {
                lines.Add(('-', a[x++]));
            }
            else
            {
                lines.Add(('+', b[y++]));
            }
        }

        var keep = new bool[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Kind != ' ')
            {
                for (var k = Math.Max(0, i - 2); k <= Math.Min(lines.Count - 1, i + 2); k++)
                {
                    keep[k] = true;
                }
            }
        }

        var diff = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            if (keep[i])
            {
                diff.Append(lines[i].Kind).Append(' ').Append(lines[i].Text).Append('\n');
            }
            else if (i > 0 && keep[i - 1])
            {
                diff.Append("…\n");
            }
        }

        return diff.ToString();
    }

    private static ProposedCase? Case(JsonElement answer, Rule rule)
    {
        if (answer.ValueKind != JsonValueKind.Object || !answer.TryGetProperty("case", out var value) || value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var file = Text(value, "file").Replace('\\', '/').TrimStart('/');
        var code = value.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString()! : "";
        if (file.Length == 0 || file.Contains("..", StringComparison.Ordinal) || code.Trim().Length == 0
            || code.Split('\n').Any(l => l.TrimStart().StartsWith("```", StringComparison.Ordinal)))
        {
            return null;
        }

        var name = OneLine(Text(value, "name"));
        name = name.StartsWith("synthetic", StringComparison.OrdinalIgnoreCase) ? name : "synthetic " + (name.Length > 0 ? name : "case for " + rule.Id);
        var expect = Text(value, "expect").Equals("clean", StringComparison.OrdinalIgnoreCase) ? Expectation.Clean : Expectation.Finding;
        int? line = value.TryGetProperty("line", out var l) && l.ValueKind == JsonValueKind.Number && l.TryGetInt32(out var n) && n > 0 ? n : null;
        return new ProposedCase(name, expect, file, line, code);
    }

    private string Folder(string root)
    {
        var configured = _environment.Variables(FolderVariable);
        var base0 = configured is { Length: > 0 }
            ? configured
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yaar", "improve");
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(root))))[..12];
        return Path.Join(base0, hash);
    }

    private string ProposalFile(string root, string ruleId)
    {
        if (!ruleId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ArgumentException($"rule id '{ruleId}' cannot be a file name", nameof(ruleId));
        }

        return Path.Join(Folder(root), ruleId + ".json");
    }

    private static List<JsonElement> Elements(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? [.. list.EnumerateArray()] : [];

    private static bool Bool(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static string Text(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!.Trim()
            : "";

    private static List<string> Strings(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => OneLine(e.GetString()!)).Where(s => s.Length > 0)]
            : [];

    private static string OneLine(string text) => string.Join(' ', text.Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim())).Trim();

    private static readonly char[] LineBreaks = ['\r', '\n', '\t'];
}
