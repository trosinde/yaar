using System.Globalization;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Spike.Knowledge;

/// <summary>The steps of the spike over the local folder. Every step can be repeated; what is done is not called again (design D9).</summary>
internal sealed class Workflow(DataFolder folder, Action<string> print)
{
    private const int FailuresInARow = 3;
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public void Collect(ICollector collector, CollectRequest request)
    {
        var known = folder.PullRequests();
        var fresh = collector.Collect(request, known.Select(p => p.Id).ToHashSet(), print);
        var all = known.Concat(fresh).ToList();
        folder.SavePullRequests(all);
        var set = all.Where(p => p.Other == request.Other).ToList();
        var threads = set.SelectMany(p => p.Threads).ToList();
        int Count(string state) => threads.Count(t => t.State == state);
        print(string.Create(C, $"{fresh.Count} new pull requests read; {set.Count} in this period, {set.Count(p => p.Threads.Count > 0)} of them with a comment of a trusted person at a code line."));
        print(string.Create(C, $"{threads.Count} comments: code changed afterwards {Count(ThreadState.Changed)}, not changed {Count(ThreadState.NotChanged)}, cannot tell {Count(ThreadState.CannotTell)}, YAAR commented there too {Count(ThreadState.YaarToo)}. {set.Sum(p => p.WithoutPlace)} more without a code line."));
        foreach (var problem in set.Where(p => p.Problem is not null).Take(5))
        {
            print($"  pull request {problem.Id.ToString(C)}: {problem.Problem}");
        }

        if (TooUnclear(set))
        {
            print("STOP: for more than a third of the comments the code before them cannot be told. Capture would learn from guesses; look at the reasons first.");
        }

        print(string.Create(C, $"Capture would read about {set.SelectMany(p => p.Changed).Sum(t => Capturer.Prompt([t], []).Length) / 4 + set.Count(p => p.Changed.Any()) * Capturer.System.Length / 4:N0} input tokens in {set.Count(p => p.Changed.Any())} calls, plus the known entries. No model was called yet."));
    }

    public void Capture(ICapture capture, bool other, int? limit, bool unclear)
    {
        var set = folder.PullRequests().Where(p => p.Other == other).ToList();
        if (!unclear && TooUnclear(set))
        {
            throw new InvalidOperationException("for more than a third of the comments the code before them cannot be told; capture stops (--unclear goes on anyway)");
        }

        var done = folder.Captured().Select(c => c.Id).ToHashSet();
        // Pull requests without a rework have nothing to read; they are done without a call.
        foreach (var nothing in set.Where(p => p.Threads.Count > 0 && !p.Changed.Any() && !done.Contains(p.Id)))
        {
            folder.AddCapture(new CapturedPullRequest(nothing.Id, nothing.Closed, nothing.Other, []), []);
        }

        var open = set.Where(p => p.Changed.Any() && !done.Contains(p.Id)).ToList();
        var next = open.Take(limit ?? int.MaxValue).ToList();
        var finished = Each(next, pr =>
        {
            var log = folder.Events();
            var id = 1 + log.Select(e => int.Parse(e.Entry[2..], C)).DefaultIfEmpty(0).Max();
            var (captured, events) = capture.Capture(pr, log, id);
            folder.AddCapture(captured, events);
            return string.Create(C, $"{captured.Threads.Count(t => t.IsTarget)} places, {events.Count(e => e.Kind == "new")} new entries");
        });
        KnowledgeStore.WriteFiles(new KnowledgeStore(folder.Events()).AsOf(null), folder.PathOf("knowledge"));
        Rest(other ? "targets" : "capture", open.Count - finished, "pull requests");
    }

    /// <summary>Pull requests the replay measures: captured, with a target place and with the commit the reviewers saw.</summary>
    private List<(CollectedPullRequest Pr, CapturedPullRequest Captured)> Measurable(bool other)
    {
        var captured = folder.Captured().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Last());
        return [.. folder.PullRequests().Where(p => p.Other == other && p.ReviewedCommit is not null && captured.GetValueOrDefault(p.Id)?.Threads.Any(t => t.IsTarget) == true)
            .Select(p => (p, captured[p.Id]))];
    }

    public void Replay(IReplay? replay, IPullRequestSource source, string model, bool other, int? limit, int maxTokens, IReadOnlyList<string> exclude, bool estimate)
    {
        var store = new KnowledgeStore(folder.Events());
        var all = store.AsOf(null);
        var runs = folder.Replays().GroupBy(r => (r.PullRequest, r.Run)).ToDictionary(g => g.Key, g => g.Last());
        IReadOnlyList<Entry> Knowledge(string run, CollectedPullRequest pr) => run switch { Runs.None => [], Runs.All => all, _ => store.AsOf(pr.Closed) };
        // The knowledge of a run may have grown since; then it is run again. A skipped one is looked at again, without a call.
        bool Done(CollectedPullRequest pr, string run) => runs.GetValueOrDefault((pr.Id, run)) is { Skipped: null } old
            && old.Offered == KnowledgeStore.Valid(Knowledge(run, pr)).Count;
        var open = Measurable(other).Select(m => m.Pr).Where(p => Runs.Of(other).Any(r => !Done(p, r))).ToList();
        var next = open.Take(limit ?? int.MaxValue).ToList();
        if (estimate)
        {
            var tokens = next.Select(p => Change(source, p, exclude).Tokens).ToList();
            var heads = KnowledgeStore.Valid(all).Sum(e => KnowledgeStore.Head(e).Length) / 4;
            var fits = tokens.Where(t => t <= maxTokens).ToList();
            print(string.Create(C, $"{open.Count} pull requests to replay, {next.Count} in this step, {tokens.Count - fits.Count} of them too large. About {fits.Sum(t => (long)t * Runs.Of(other).Count + heads * 2L):N0} input tokens for the changes and the heads; what the model reads on top (files, entries) comes in addition, often several times as much. No model was called."));
            return;
        }

        var finished = Each(next, pr =>
        {
            var change = Change(source, pr, exclude);
            if (change.Tokens > maxTokens || change.Diff.Length == 0)
            {
                var reason = change.Diff.Length == 0 ? "with an empty change" : "with a change that is too large";
                foreach (var run in Runs.Of(other).Where(r => runs.GetValueOrDefault((pr.Id, r))?.Skipped != reason))
                {
                    folder.AddReplay(new ReplayRun(pr.Id, run, model, 0, [], [], 0, 0, 0m, 0, Skipped: reason));
                }

                return string.Create(C, $"skipped, {reason} ({change.Tokens:N0} tokens)");
            }

            folder.SaveDiff(pr.Id, change.Diff);
            var text = new List<string>();
            ReplayRun? none = null;
            foreach (var run in Runs.Of(other))
            {
                var knowledge = Knowledge(run, pr);
                var result = Done(pr, run) ? runs[(pr.Id, run)]
                    : run != Runs.None && KnowledgeStore.Valid(knowledge).Count == 0 && none is not null ? none with { Run = run, Reused = true }
                    : replay!.Run(pr.Id, run, change, knowledge);
                if (run == Runs.None)
                {
                    none = result;
                }

                if (!Done(pr, run))
                {
                    folder.AddReplay(result);
                }

                text.Add(string.Create(C, $"{run} {result.Findings.Count}"));
            }

            return "findings: " + string.Join(", ", text);
        });
        Rest("replay", open.Count - finished, "pull requests");
        print("Next: score, then report.");
    }

    public void Score(IScoring scoring)
    {
        var scores = folder.Scores();
        var replays = folder.Replays().GroupBy(r => (r.PullRequest, r.Run)).ToDictionary(g => g.Key, g => g.Last());
        var open = ((bool[])[false, true]).SelectMany(Measurable)
            .Select(m => (m.Pr, m.Captured, Runs: Runs.Of(m.Pr.Other).Select(r => replays.GetValueOrDefault((m.Pr.Id, r))).OfType<ReplayRun>().Where(r => r.Skipped is null).ToList()))
            .Where(m => m.Runs.Count == Runs.Of(m.Pr.Other).Count && scores.GetValueOrDefault(m.Pr.Id)?.Key != Scorer.KeyOf(m.Runs, m.Captured)).ToDictionary(m => m.Pr.Id);
        Each([.. open.Values.Select(m => m.Pr)], pr =>
        {
            var score = scoring.Score(pr, open[pr.Id].Captured, open[pr.Id].Runs);
            folder.AddScore(score);
            return "hits: " + string.Join(", ", Runs.Of(pr.Other).Select(r => string.Create(C, $"{r} {Scorer.Assign(score.Pairs.Where(p => p.Run == r)).Values.Count(p => p.Verdict == "yes")}")));
        });
        print("Next: report.");
    }

    /// <summary>The one model of a step: runs of different models cannot be compared.</summary>
    public string Model(string step, string? asked, string? otherwise)
    {
        var settings = folder.Load<SpikeSettings>("settings.json") ?? new SpikeSettings();
        var replay = step == "replay";
        var fixedModel = replay ? settings.ReplayModel : settings.CaptureModel;
        if (fixedModel is not null && asked is not null && asked != fixedModel)
        {
            throw new InvalidOperationException($"this folder was started with {fixedModel}; another model cannot be compared with it. Use another folder ({DataFolder.Variable})");
        }

        return fixedModel ?? asked ?? otherwise ?? throw new InvalidOperationException("no model: pass --model; the command check lists the ids");
    }

    public void Keep(string step, string model)
    {
        var settings = folder.Load<SpikeSettings>("settings.json") ?? new SpikeSettings();
        folder.Save("settings.json", step == "replay" ? settings with { ReplayModel = model } : settings with { CaptureModel = model });
    }

    private static ReviewedChange Change(IPullRequestSource source, CollectedPullRequest pr, IReadOnlyList<string> exclude) =>
        ReviewedChange.Load(source.Git, source.Repository(new PullRequestInfo(pr.Id, pr.Title, "", pr.SourceRef, pr.TargetRef, pr.SourceCommit, pr.TargetCommit, pr.Closed, pr.CloneUrl)), pr, exclude);

    private static bool TooUnclear(List<CollectedPullRequest> set)
    {
        var threads = set.SelectMany(p => p.Threads).ToList();
        return threads.Count(t => t.State == ThreadState.CannotTell) * 3 > threads.Count;
    }

    /// <summary>Runs a step per pull request. One that fails is left open and tried again next time; three in a row stop the step.</summary>
    private int Each(List<CollectedPullRequest> pullRequests, Func<CollectedPullRequest, string> step)
    {
        var (finished, failures) = (0, 0);
        for (var i = 0; i < pullRequests.Count; i++)
        {
            var pr = pullRequests[i];
            try
            {
                var text = step(pr);
                print(string.Create(C, $"{i + 1} of {pullRequests.Count}: pull request {pr.Id}: {text}"));
                finished++;
                failures = 0;
            }
            catch (Exception ex) when (ex is ModelUnavailableException or InvalidOperationException or HttpRequestException or IOException or TimeoutException or OperationCanceledException or ArgumentException)
            {
                print(string.Create(C, $"{i + 1} of {pullRequests.Count}: pull request {pr.Id} failed, it stays open: {ex.Message}"));
                if (++failures == FailuresInARow)
                {
                    throw new InvalidOperationException("three failures in a row; stopped. What is done stays done, start the same command again", ex);
                }
            }
        }

        return finished;
    }

    /// <summary>What the step cost so far and what the rest would cost.</summary>
    private void Rest(string step, int open, string what)
    {
        var calls = folder.Calls().Where(c => step == "replay" ? c.Step.StartsWith("replay-", StringComparison.Ordinal) : c.Step == step).ToList();
        var cost = Cost.Of(calls);
        var each = Math.Max(1, calls.Select(c => c.PullRequest).Distinct().Count());
        print(string.Create(C, $"So far: {cost.Calls} calls, {cost.InputTokens:N0} input and {cost.OutputTokens:N0} output tokens, {(cost.Usd is { } usd ? usd.ToString("0.00", C) + " USD" : "no price")}."));
        if (calls.Any(c => c.UsageMissing))
        {
            print("Some answers came without a token count; the numbers are too low.");
        }

        print(open == 0 ? "All done." : string.Create(C, $"{open} {what} left, about {cost.Tokens / each * open:N0} tokens{(cost.Usd is { } u ? string.Create(C, $", {u / each * open:0.00} USD") : "")}. Run the same command with --all."));
    }
}
