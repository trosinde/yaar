using Yaar.Core.Gym;
using Yaar.Core.Models;

namespace Yaar.Core.Tests;

/// <summary>Synthetic measurement results for release tests.</summary>
internal static class GymTestData
{
    /// <summary>A result for DEMO-001 under <paramref name="root"/>: <paramref name="badHits"/> hits on the bad case and
    /// <paramref name="goodHits"/> on every good case, 5 runs, one model.</summary>
    public static MeasureResult Result(string root, int badHits, int goodHits = 5, string model = "model-a", DateTimeOffset? started = null)
    {
        var rule = RuleLoader.Load(root).Rules.Single(r => r.Id == "DEMO-001");
        var cases = ExpectedFindings.Load(root).For("DEMO-001");
        static RunResult Run(bool hit) => new(hit, [], 1000, 100, 0.001m, TimeSpan.FromSeconds(1), null);
        var perCase = cases.Select(c =>
        {
            var hits = c.Expect == Expectation.Finding ? badHits : goodHits;
            return new CaseResult(c, Enumerable.Range(0, 5).Select(i => Run(i < hits)).ToList());
        }).ToList();
        var modelResult = new ModelResult(new ModelInfo(model, null, null, new ModelPrice(1m, 1m)), perCase, 4);
        return new MeasureResult(rule, 5, cases, [modelResult], started ?? DateTimeOffset.UtcNow);
    }

    /// <summary>Copies <c>demo</c> (without <c>demo/invalid</c>) into <paramref name="target"/>.</summary>
    public static void CopyDemo(string target)
    {
        var demo = Repo.Demo();
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(demo, file);
            if (relative.StartsWith("invalid", StringComparison.Ordinal) || relative.StartsWith(Path.Join("evaluation", "results"), StringComparison.Ordinal))
            {
                continue;
            }

            var copy = Path.Join(target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }
}
