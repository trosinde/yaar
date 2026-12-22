using System.Globalization;
using System.Text;
using Yaar.Core.Cache;

namespace Yaar.Core.Gym;

/// <summary>Changes a rule file's front matter and keeps every other byte (design D4).</summary>
public static class RuleFileWriter
{
    /// <summary>Sets the given fields (e.g. <c>status</c>) in the front matter: replaces the line <c>name: …</c> at the
    /// top level or adds it before the closing <c>---</c>.</summary>
    public static string SetFields(string text, IReadOnlyList<(string Name, string Value)> fields)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(fields);
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        if (lines.Count == 0 || lines[0].TrimEnd() != "---")
        {
            throw new InvalidOperationException("rule file has no front matter");
        }

        var end = lines.FindIndex(1, l => l.TrimEnd() == "---");
        if (end < 0)
        {
            throw new InvalidOperationException("rule file front matter is not closed");
        }

        foreach (var (name, value) in fields)
        {
            var index = lines.FindIndex(1, end - 1,
                l => l.StartsWith(name, StringComparison.Ordinal) && l[name.Length..].TrimStart().StartsWith(':'));
            if (index >= 0)
            {
                lines[index] = name + ": " + value;
            }
            else
            {
                lines.Insert(end, name + ": " + value);
                end++;
            }
        }

        return string.Join(newline, lines);
    }
}

/// <summary>What a release changed.</summary>
public sealed record ReleaseOutcome(string RuleFile, string ResultFile, string Model, bool Committed, string Message);

/// <summary>Releases a rule: gates, front matter, commit in the rule repository (design D2, D4, D5).</summary>
public sealed class GymRelease(GitRunner git)
{
    /// <summary>Releases <paramref name="ruleId"/> as <paramref name="status"/> (observe or released), or takes it back to
    /// observe or draft. <paramref name="reason"/> says why a rule goes back; it ends up in the commit message.</summary>
    public ReleaseOutcome Release(string root, string ruleId, RuleStatus status, string? model, string? level, Severity? severity, bool commit,
        string? reason = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        if (status is not (RuleStatus.Draft or RuleStatus.Observe or RuleStatus.Released))
        {
            throw new ArgumentException("status must be draft, observe or released", nameof(status));
        }

        var rules = RuleLoader.Load(root);
        var rule = rules.Rules.FirstOrDefault(r => r.Id == ruleId)
            ?? throw new InvalidOperationException($"rule '{ruleId}' not found or invalid");
        if (level is not null && !rules.Config.Levels.Any(l => l.Id == level))
        {
            throw new InvalidOperationException(
                $"unknown level '{level}'; configured: {string.Join(", ", rules.Config.Levels.Select(l => l.Id))}");
        }

        if (status == RuleStatus.Draft && rule.Status is not (RuleStatus.Observe or RuleStatus.Released))
        {
            throw new InvalidOperationException($"{ruleId} is not observe or released; nothing to take back to draft");
        }

        if (status == RuleStatus.Draft || (rule.Status == RuleStatus.Released && status == RuleStatus.Observe))
        {
            return Demote(root, rule, status, level, severity, commit, reason);
        }

        if (!string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("a reason is only for a rule that goes back to observe or draft", nameof(reason));
        }

        var result = GymResults.Latest(root, ruleId);
        GymResults.EnsureCurrent(root, result, rule.RelativePath, git);
        var stored = GymResults.CheckGates(result, model);

        var inGit = commit && git.Run(root, "rev-parse", "--is-inside-work-tree").Output == "true";
        if (commit && !inGit)
        {
            throw new InvalidOperationException($"{root} is not a git work tree; use --no-commit");
        }

        if (inGit && git.Check(root, "diff", "--cached", "--name-only").Length > 0)
        {
            throw new InvalidOperationException("other changes are staged; commit or unstage them first");
        }

        var file = Path.Join(root, rule.RelativePath);
        var original = File.ReadAllText(file);
        var fields = new List<(string, string)> { ("status", Name(status)), ("model", stored.Id) };
        if (level is not null)
        {
            fields.Add(("level", level));
        }

        if (severity is { } s)
        {
            fields.Add(("severity", GymClassify.Name(s)));
        }

        File.WriteAllText(file, RuleFileWriter.SetFields(original, fields));
        var reloaded = RuleLoader.Load(root);
        if (!reloaded.Rules.Any(r => r.Id == ruleId))
        {
            File.WriteAllText(file, original);
            throw new InvalidOperationException("the changed rule file is not valid; it was restored: "
                + string.Join("; ", reloaded.Errors.Where(e => e.File == rule.RelativePath)));
        }

        var minimumHits = stored.Cases.Where(c => c.Expect == Expectation.Finding).Min(c => c.Hits);
        var message = string.Create(CultureInfo.InvariantCulture,
            $"Release {ruleId} as {Name(status)} with {stored.Id} (gate 1 {minimumHits}/{result.Runs}, gate 2 0 false positives)");
        if (inGit)
        {
            git.Check(root, "add", "--", rule.RelativePath, result.RelativePath);
            git.Check(root, "commit", "--quiet", "-m", message);
        }

        return new ReleaseOutcome(rule.RelativePath, result.RelativePath, stored.Id, inGit, message);
    }

    /// <summary>Back from released to observe, or from either to draft: always allowed, without measurement and gates, because
    /// it takes the rule out of the pipeline and out of automatic comments. Only status (and level or severity, if given) change.</summary>
    private ReleaseOutcome Demote(string root, Rule rule, RuleStatus status, string? level, Severity? severity, bool commit, string? reason)
    {
        var inGit = commit && git.Run(root, "rev-parse", "--is-inside-work-tree").Output == "true";
        if (commit && !inGit)
        {
            throw new InvalidOperationException($"{root} is not a git work tree; use --no-commit");
        }

        if (inGit && git.Check(root, "diff", "--cached", "--name-only").Length > 0)
        {
            throw new InvalidOperationException("other changes are staged; commit or unstage them first");
        }

        var file = Path.Join(root, rule.RelativePath);
        var fields = new List<(string, string)> { ("status", Name(status)) };
        if (level is not null)
        {
            fields.Add(("level", level));
        }

        if (severity is { } s)
        {
            fields.Add(("severity", GymClassify.Name(s)));
        }

        File.WriteAllText(file, RuleFileWriter.SetFields(File.ReadAllText(file), fields));
        // One line: the history is read as a list of subjects.
        var why = string.Join(' ', (reason ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var message = $"Demote {rule.Id} to {Name(status)}" + (why.Length == 0 ? "" : ": " + why);
        if (inGit)
        {
            git.Check(root, "add", "--", rule.RelativePath);
            git.Check(root, "commit", "--quiet", "-m", message);
        }

        return new ReleaseOutcome(rule.RelativePath, "", rule.Model, inGit, message);
    }

    private static string Name(RuleStatus status) => status switch
    {
        RuleStatus.Released => "released",
        RuleStatus.Draft => "draft",
        _ => "observe",
    };
}


/// <summary>Adds a dry-run case to <c>evaluation/expected-findings.md</c> (design D6).</summary>
public static class AddCase
{
    public static void Add(string root, string ruleId, string name, Expectation expect, string file, string content, int? line)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        ArgumentNullException.ThrowIfNull(content);
        if (content.Split('\n').Any(l => l.TrimStart().StartsWith("```", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("the file contains a line starting with ```; it cannot be stored as a code block");
        }

        var block = new StringBuilder()
            .Append("### ").Append(name).Append('\n')
            .Append("- expect: ").Append(expect == Expectation.Finding ? "finding" : "clean").Append('\n')
            .Append("- file: ").Append(file).Append('\n');
        if (line is { } number)
        {
            block.Append("- line: ").Append(number.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        block.Append("\n```\n").Append(content.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n')).Append("\n```\n");

        Insert(root, ruleId, name, block.ToString());
    }

    /// <summary>Adds a pull request case, e.g. a false positive from a review as a good case. No code is copied.</summary>
    public static void AddPullRequest(string root, string ruleId, string name, Expectation expect, PullRequestRef pullRequest, string file, int? line)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        ArgumentNullException.ThrowIfNull(pullRequest);
        Insert(root, ruleId, name, PullRequestBlock(name, expect, pullRequest, file, line).ToString());
    }

    private static StringBuilder PullRequestBlock(string name, Expectation expect, PullRequestRef pullRequest, string file, int? line)
    {
        var block = new StringBuilder()
            .Append("### ").Append(name).Append('\n')
            .Append("- expect: ").Append(expect == Expectation.Finding ? "finding" : "clean").Append('\n')
            .Append("- repo: ").Append(pullRequest.Repo).Append('\n')
            .Append("- ref: ").Append(pullRequest.Ref).Append('\n')
            .Append("- base: ").Append(pullRequest.Base).Append('\n')
            .Append("- head: ").Append(pullRequest.Head).Append('\n')
            .Append("- file: ").Append(file).Append('\n');
        if (line is { } number)
        {
            block.Append("- line: ").Append(number.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        return block;
    }

    /// <summary>Stores what a person said about a finding as a pull request case in a file of its own below
    /// <c>evaluation/feedback/&lt;rule&gt;/</c>; returns the path below <paramref name="root"/>. No code is copied.
    /// <paramref name="reported"/> is the message of the finding, <paramref name="reason"/> why it is wrong.</summary>
    public static string AddFeedback(string root, string ruleId, string name, Expectation expect, PullRequestRef pullRequest, int pullRequestId, string file,
        int? line, string? reported, string? reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        if (!ruleId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ArgumentException($"rule id '{ruleId}' cannot be a folder name", nameof(ruleId));
        }

        var block = PullRequestBlock(name, expect, pullRequest, file, line);
        if (OneLine(reported) is { Length: > 0 } finding)
        {
            block.Append("- finding: ").Append(finding).Append('\n');
        }

        AppendText(block, "reason", reason);

        var text = "# Feedback from a review\n\nAdded by YAAR, one file per decision. The gym measures it like the cases in "
            + ExpectedFindings.RelativePath + ".\n\n## " + ruleId + "\n\n" + block;
        var check = ExpectedFindings.Parse(text.Split('\n'));
        if (check.Errors.Count > 0 || check.For(ruleId).Count != 1)
        {
            throw new InvalidOperationException("the feedback cannot be stored as a test case: " + string.Join("; ", check.Errors));
        }

        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..8];
        var relative = string.Create(CultureInfo.InvariantCulture, $"{ExpectedFindings.FeedbackFolder}/{ruleId}/pr{pullRequestId}-{hash}.md");
        var path = Path.Join(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return relative;
    }

    private static string OneLine(string? text) =>
        string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>A text of one line as <c>- field: text</c>, as before; a text of several lines as <c>- field: |</c> with
    /// every line indented by four spaces (change change-finding-decision-area, D8), so a heading, a list or a code
    /// block in it is never read as a rule, a case or a field. Empty lines stay empty.</summary>
    private static void AppendText(StringBuilder block, string field, string? text)
    {
        var lines = (text ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n')
            .Select(l => l.TrimEnd()).ToList();
        while (lines.Count > 0 && lines[0].Length == 0)
        {
            lines.RemoveAt(0);
        }

        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        if (lines.Count == 0)
        {
            return;
        }

        if (lines.Count == 1)
        {
            block.Append("- ").Append(field).Append(": ").Append(OneLine(lines[0])).Append('\n');
            return;
        }

        block.Append("- ").Append(field).Append(": |\n");
        foreach (var line in lines)
        {
            block.Append(line.Length == 0 ? "" : ExpectedFindings.TextIndent + line).Append('\n');
        }
    }

    private static void Insert(string root, string ruleId, string name, string blockText)
    {
        var path = Path.Join(root, ExpectedFindings.RelativePath);
        var original = File.Exists(path) ? File.ReadAllText(path) : null;
        var existing = original is null ? null : ExpectedFindings.Parse(original.Split('\n').Select(l => l.TrimEnd('\r')).ToList());
        if (existing?.For(ruleId).Any(c => c.Name == name) == true)
        {
            throw new InvalidOperationException($"case '{name}' already exists in {ruleId}");
        }

        var lines = (original ?? "# Expected findings\n").Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n').ToList();
        var section = lines.FindIndex(l => l.Trim() == "## " + ruleId);
        if (section < 0)
        {
            lines.AddRange(["", "## " + ruleId, "", blockText.TrimEnd('\n')]);
        }
        else
        {
            var next = NextSection(lines, section + 1);
            lines.InsertRange(next, ["", blockText.TrimEnd('\n')]);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var text = string.Join('\n', lines) + "\n";
        File.WriteAllText(path, text);
        var check = ExpectedFindings.Parse(text.Split('\n'));
        if (check.Errors.Count > 0 || !check.For(ruleId).Any(c => c.Name == name))
        {
            if (original is null)
            {
                File.Delete(path);
            }
            else
            {
                File.WriteAllText(path, original);
            }

            throw new InvalidOperationException("the new case could not be read back; the file was restored: "
                + string.Join("; ", check.Errors));
        }
    }

    /// <summary>Index of the next <c>##</c> heading outside code blocks, or the end; trailing blank lines stay after the case.</summary>
    private static int NextSection(List<string> lines, int start)
    {
        var fenced = false;
        for (var i = start; i < lines.Count; i++)
        {
            if (lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                fenced = !fenced;
            }
            else if (!fenced && lines[i].StartsWith("## ", StringComparison.Ordinal))
            {
                var end = i;
                while (end > start && lines[end - 1].Trim().Length == 0)
                {
                    end--;
                }

                return end;
            }
        }

        return lines.Count;
    }
}
