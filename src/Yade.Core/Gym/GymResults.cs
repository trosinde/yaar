using System.Globalization;
using System.Text.Json;
using Yade.Core.Cache;

namespace Yade.Core.Gym;

/// <summary>One case of one model in a result file.</summary>
public sealed record StoredCase(string Name, Expectation Expect, int Hits, int Runs);

/// <summary>One model in a result file.</summary>
public sealed record StoredModel(string Id, IReadOnlyList<StoredCase> Cases);

/// <summary>A result file of <c>yade gym measure</c>, read back for the release (design D1).</summary>
/// <param name="RelativePath">Path below the rule root with forward slashes.</param>
public sealed record StoredResult(string RelativePath, string RuleId, DateTimeOffset Started, int Runs, int RequiredHits,
    string? Proposal, IReadOnlyList<StoredModel> Models);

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
            throw new InvalidOperationException($"no measurement for {ruleId}; run yade gym measure first");
        }

        return Read(file, Path.GetRelativePath(root, file).Replace('\\', '/'));
    }

    internal static StoredResult Read(string file, string relativePath)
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
                    c.GetProperty("runs").GetArrayLength())).ToList())).ToList();
            return new StoredResult(
                relativePath,
                json.GetProperty("rule").GetString()!,
                DateTimeOffset.Parse(json.GetProperty("started").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
                json.GetProperty("runs").GetInt32(),
                json.GetProperty("requiredHits").GetInt32(),
                json.TryGetProperty("proposal", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null,
                models);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidOperationException($"{relativePath}: not a result file of yade gym measure", ex);
        }
    }

    /// <summary>Throws <c>measurement is older than the rule; measure again</c> when the rule file or the test cases
    /// changed after the measurement. In a git work tree without local changes the commit times count, else file times.</summary>
    public static void EnsureCurrent(string root, StoredResult result, string ruleRelativePath, GitRunner git)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(git);
        var stale = new[] { ruleRelativePath, ExpectedFindings.RelativePath }
            .FirstOrDefault(relative => Changed(root, relative, git) is { } changed && changed > result.Started);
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
            var log = git.Run(root, "log", "-1", "--format=%cI", "--", relative);
            if (log.Succeeded && DateTimeOffset.TryParse(log.Output, CultureInfo.InvariantCulture, DateTimeStyles.None, out var committed))
            {
                return committed;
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
