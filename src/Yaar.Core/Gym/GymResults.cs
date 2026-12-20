using System.Globalization;
using System.Text.Json;
using Yaar.Core.Cache;

namespace Yaar.Core.Gym;

/// <summary>One case of one model in a result file.</summary>
public sealed record StoredCase(string Name, Expectation Expect, int Hits, int Runs);

/// <summary>One model in a result file.</summary>
/// <param name="UnavailableRuns">Runs that could not ask the model (change fix-gym-transport-errors); 0 in older files.</param>
public sealed record StoredModel(string Id, IReadOnlyList<StoredCase> Cases, int UnavailableRuns = 0);

/// <summary>A result file of <c>yaar gym measure</c>, read back for the release (design D1).</summary>
/// <param name="RelativePath">Path below the rule root with forward slashes.</param>
/// <param name="RuleFingerprint">Hash of the rule file without the release fields at measuring time; null in older files.</param>
/// <param name="PromptVersion"><see cref="GymMeasure.PromptVersion"/> at measuring time; 1 in older files.</param>
public sealed record StoredResult(string RelativePath, string RuleId, DateTimeOffset Started, int Runs, int RequiredHits,
    string? Proposal, IReadOnlyList<StoredModel> Models, string? RuleFingerprint = null,
    int PromptVersion = 1);

/// <summary>Reads result files and checks gate 1 and gate 2 (design D1, D2).</summary>
public static class GymResults
{
    /// <summary>The newest result file of the rule; throws when there is none.</summary>
    public static StoredResult Latest(string root, string ruleId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
        var folder = Path.Join(root, "evaluation", "results", ruleId);
        var file = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal).LastOrDefault()
            : null;
        if (file is null)
        {
            throw new InvalidOperationException($"no measurement for {ruleId}; run yaar gym measure first");
        }

        return Read(file, Path.GetRelativePath(root, file).Replace('\\', '/'));
    }

    public static StoredResult Read(string file, string relativePath)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            var json = document.RootElement;
            var models = json.GetProperty("models").EnumerateArray().Select(m => new StoredModel(
                m.GetProperty("model").GetString()!,
                m.GetProperty("cases").EnumerateArray().Select(c => new StoredCase(
                    c.GetProperty("name").GetString()!,
                    c.GetProperty("expect").GetString() == "finding" ? Expectation.Finding : Expectation.Clean,
                    c.GetProperty("hits").GetInt32(),
                    c.GetProperty("runs").GetArrayLength())).ToList(),
                m.GetProperty("cases").EnumerateArray().SelectMany(c => c.GetProperty("runs").EnumerateArray())
                    .Count(r => r.TryGetProperty("unavailable", out var u) && u.ValueKind == JsonValueKind.True))).ToList();
            return new StoredResult(
                relativePath,
                json.GetProperty("rule").GetString()!,
                DateTimeOffset.Parse(json.GetProperty("started").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
                json.GetProperty("runs").GetInt32(),
                json.GetProperty("requiredHits").GetInt32(),
                json.TryGetProperty("proposal", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null,
                models,
                json.TryGetProperty("ruleFingerprint", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null,
                json.TryGetProperty("promptVersion", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 1);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidOperationException($"{relativePath}: not a result file of yaar gym measure", ex);
        }
    }

    /// <summary>Front matter fields a release writes; changing them does not make a measurement stale.</summary>
    public static readonly IReadOnlyList<string> ReleaseFields = ["status", "model", "level", "severity"];

    /// <summary>Commit subjects of release and demotion commits; they change only release fields.</summary>
    public static readonly IReadOnlyList<string> ReleaseCommitPrefixes = ["Release ", "Demote "];

    /// <summary>SHA-256 of the rule file without the front matter lines of <see cref="ReleaseFields"/>, without the
    /// section <c>## Examples</c> and with unified line endings: a release and the examples do not change it, every
    /// other edit of the rule text does.</summary>
    public static string RuleFingerprint(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        // The examples are documentation copied from the cases (decision 44); writing them is no change of the rule.
        var lines = Docs.RuleExamples.Strip(text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList());
        var end = lines.Count > 0 && lines[0].TrimEnd() == "---" ? lines.FindIndex(1, l => l.TrimEnd() == "---") : -1;
        var kept = lines.Where((line, i) => !(i > 0 && i < end
            && ReleaseFields.Any(f => line.StartsWith(f, StringComparison.Ordinal) && line[f.Length..].TrimStart().StartsWith(':'))));
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', kept))));
    }

    /// <summary>Throws <c>measurement is older than …; measure again</c> when the rule text or the test cases changed
    /// after the measurement. Release fields (status, model, level, severity) never count. The rule file is compared by
    /// fingerprint when the result has one; else, like the test cases, by time: in a git work tree without local changes
    /// the newest commit that is not a release or demotion commit, otherwise the file time.</summary>
    public static void EnsureCurrent(string root, StoredResult result, string ruleRelativePath, GitRunner git)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(git);
        var ruleFile = Path.Join(root, ruleRelativePath);
        var ruleStale = result.RuleFingerprint is { } fingerprint
            ? File.Exists(ruleFile) && RuleFingerprint(File.ReadAllText(ruleFile)) != fingerprint
            : Changed(root, ruleRelativePath, git) is { } changed && changed > result.Started;
        var casesStale = Changed(root, ExpectedFindings.RelativePath, git) is { } cases && cases > result.Started;
        var stale = ruleStale ? ruleRelativePath : casesStale ? ExpectedFindings.RelativePath
            : ExpectedFindings.FeedbackFiles(root, result.RuleId).FirstOrDefault(f => Changed(root, f, git) is { } added && added > result.Started);
        if (stale is not null)
        {
            throw new InvalidOperationException($"measurement is older than {stale}; measure again");
        }
    }

    private static DateTimeOffset? Changed(string root, string relative, GitRunner git)
    {
        var file = Path.Join(root, relative);
        if (!File.Exists(file))
        {
            return null;
        }

        var status = git.Run(root, "status", "--porcelain", "--", relative);
        if (status.Succeeded && status.Output.Length == 0)
        {
            var log = git.Run(root, "log", "--format=%cI%x09%s", "--", relative);
            if (log.Succeeded && log.Output.Length > 0)
            {
                foreach (var parts in log.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(entry => entry.Split('\t', 2)))
                {
                    if (parts.Length == 2 && ReleaseCommitPrefixes.Any(prefix => parts[1].StartsWith(prefix, StringComparison.Ordinal)))
                    {
                        continue;
                    }

                    if (DateTimeOffset.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out var committed))
                    {
                        return committed;
                    }
                }

                return null;
            }
        }

        return new DateTimeOffset(File.GetLastWriteTimeUtc(file), TimeSpan.Zero);
    }

    /// <summary>The model to release with: <paramref name="model"/>, else the proposal. Throws with the reason when a
    /// gate fails.</summary>
    public static StoredModel CheckGates(StoredResult result, string? model)
    {
        ArgumentNullException.ThrowIfNull(result);
        var id = model ?? result.Proposal ?? throw new InvalidOperationException("gate 1 failed: no model passed; improve the rule and measure again");
        var stored = result.Models.FirstOrDefault(m => m.Id == id)
            ?? throw new InvalidOperationException($"model {id} was not measured");

        if (stored.UnavailableRuns > 0)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"measurement incomplete: {stored.UnavailableRuns} runs of {id} could not reach the model; measure again"));
        }

        if (stored.Cases.FirstOrDefault(c => c.Expect == Expectation.Finding && c.Hits < result.RequiredHits) is { } bad)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"gate 1 failed: '{bad.Name}' hit {bad.Hits} of {bad.Runs} (needs {result.RequiredHits})"));
        }

        if (stored.Cases.FirstOrDefault(c => c.Expect == Expectation.Clean && c.Hits < c.Runs) is { } good)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"gate 2 failed: '{good.Name}' had a finding in {good.Runs - good.Hits} of {good.Runs} runs"));
        }

        if (!stored.Cases.Any(c => c.Expect == Expectation.Finding))
        {
            throw new InvalidOperationException("gate 1 failed: no bad case was measured");
        }

        return stored;
    }
}
