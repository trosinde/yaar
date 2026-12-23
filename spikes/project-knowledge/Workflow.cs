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

    /// <summary>Adds, for the pull requests of the period, what was reworked after the review. Nothing that exists is changed, except that a
    /// pull request without a comment gets the commit the reviewers saw.</summary>
    public void Rework(ICollector collector, ReworkCollector rework, IPullRequestSource source, CollectRequest request, ReworkRequest more)
    {
        Collect(collector, request);
        var completed = source.Completed(request.From, request.To).ToDictionary(p => p.PullRequest.Id);
        var known = folder.Rework().ToDictionary(r => r.Id);
        var open = folder.PullRequests().Where(p => p.Other == request.Other && completed.ContainsKey(p.Id) && !known.ContainsKey(p.Id)).ToList();
        for (var i = 0; i < open.Count; i++)
        {
            print(string.Create(C, $"rework of pull request {i + 1} of {open.Count}"));
            known[open[i].Id] = rework.Read(open[i], completed[open[i].Id], more);
        }

        folder.SaveRework(known.Values.OrderBy(r => r.Closed).ThenBy(r => r.Id));
        folder.SavePullRequests(folder.PullRequests().Select(p => p.ReviewedCommit is null && known.GetValueOrDefault(p.Id) is { InputCommit: { } input, BaseCommit: { } start }
            ? p with { ReviewedCommit = input, BaseCommit = start } : p));
        var set = known.Values.Where(r => r.Other == request.Other && r.Involved).ToList();
        var pieces = set.SelectMany(r => r.Pieces).ToList();
        print(string.Create(C, $"{set.Count} pull requests a trusted person reviewed: {set.Count(r => r.InputCommit is null)} where the state they saw cannot be told, {set.Count(r => r.InputCommit is not null && r.Pieces.Count == 0)} without rework, {set.Count(r => r.Pieces.Count > 0)} with rework."));
        print(string.Create(C, $"{pieces.Count} pieces of rework: {pieces.Count(p => p.State == "covered")} at a comment that is captured already, {pieces.Count(p => p.State == "yaar")} where YAAR commented, {pieces.Count(p => p.State == "open")} new. {set.Sum(r => r.Cut)} more were cut off."));
        foreach (var problem in set.Where(r => r.Problem is not null).Take(5))
        {
            print($"  pull request {problem.Id.ToString(C)}: {problem.Problem}");
        }

        var todo = set.Where(r => r.Open.Any()).ToList();
        print(string.Create(C, $"Capture of the rework would read about {todo.Sum(r => ReworkCapturer.Prompt([.. r.Open], r.Comments, []).Length) / 4 + todo.Count * ReworkCapturer.System.Length / 4:N0} input tokens in {todo.Count} calls or a few more, plus the known entries. No model was called."));
    }

    public void CaptureRework(IReworkCapture capture, bool other, int? limit)
    {
        var done = folder.ReworkCaptured().Select(c => c.Id).ToHashSet();
        var all = folder.Rework().Where(r => r.Other == other && r.Open.Any() && !done.Contains(r.Id)).ToDictionary(r => r.Id);
        var open = folder.PullRequests().Where(p => all.ContainsKey(p.Id)).ToList();
        var finished = Each([.. open.Take(limit ?? int.MaxValue)], pr =>
        {
            var log = folder.Events();
            var (captured, events) = capture.Capture(all[pr.Id], log, NextId());
            folder.AddReworkCapture(captured, events);
            return string.Create(C, $"{captured.Changes.Count(c => c.IsTarget)} places, {events.Count(e => e.Kind == "new")} new entries, {events.Count(e => e.Kind == "confirm")} confirmed");
        });
        KnowledgeStore.WriteFiles(new KnowledgeStore(folder.Events()).AsOf(null, true), folder.PathOf("knowledge"));
        Rest(other ? "targets-rework" : "capture-rework", open.Count - finished, "pull requests");
    }

    /// <summary>The next free number of an entry, also above entries of a capture that was stopped.</summary>
    private int NextId() => 1 + folder.Events().Select(e => int.Parse(e.Entry[2..], C)).DefaultIfEmpty(0).Max();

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
            var (captured, events) = capture.Capture(pr, log, NextId());
            folder.AddCapture(captured, events);
            return string.Create(C, $"{captured.Threads.Count(t => t.IsTarget)} places, {events.Count(e => e.Kind == "new")} new entries");
        });
        KnowledgeStore.WriteFiles(new KnowledgeStore(folder.Events()).AsOf(null, true), folder.PathOf("knowledge"));
        Rest(other ? "targets" : "capture", open.Count - finished, "pull requests");
    }

    /// <summary>Pull requests the replay measures: with the commit the reviewers saw and a place to hit – a comment that led to the rework asked
    /// for, or (<paramref name="rework"/>) rework nobody commented.</summary>
    private List<CollectedPullRequest> Measurable(bool other, bool rework)
    {
        var captured = folder.Captured().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Last());
        var more = folder.ReworkCaptured().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Last());
        return [.. folder.PullRequests().Where(p => p.Other == other && p.ReviewedCommit is not null
            && (captured.GetValueOrDefault(p.Id)?.Threads.Any(t => t.IsTarget) == true || (rework && more.GetValueOrDefault(p.Id)?.Changes.Any(c => c.IsTarget) == true)))];
    }

    public void Replay(IReplay? replay, IPullRequestSource source, string model, bool other, bool rework, int? limit, int maxTokens, IReadOnlyList<string> exclude, bool estimate,
        DateTimeOffset? from = null, DateTimeOffset? to = null, bool unreviewed = false)
    {
        var store = new KnowledgeStore(folder.Events());
        var stored = folder.Replays().GroupBy(r => (r.PullRequest, r.Run)).ToDictionary(g => g.Key, g => g.Last());
        // One replay for all pull requests. Where the trusted people decided something, all runs are made and compared with it. Where they
        // decided nothing there is nothing to hit: two runs are enough to see what the knowledge says there.
        var compared = Measurable(other, rework).Select(p => p.Id).ToHashSet();
        string[] full = rework ? [.. Runs.Of(other), .. Runs.Rework(other)] : [.. Runs.Of(other)];
        string[] lean = [Runs.None, other ? Runs.All : Runs.Before, .. rework ? (string[])[other ? Runs.AllRework : Runs.BeforeRework] : []];
        string[] Wanted(CollectedPullRequest pr) => compared.Contains(pr.Id) ? full : lean;
        string Widest(CollectedPullRequest pr) => compared.Contains(pr.Id) ? (rework ? Runs.AllRework : Runs.All) : lean[^1];
        IReadOnlyList<Entry> Knowledge(string run, CollectedPullRequest pr) => run == Runs.None ? []
            : KnowledgeStore.Valid(store.AsOf(Runs.FromBefore(run) ? pr.Closed : null, Runs.IsRework(run)));
        // The knowledge of a run may have grown since; then it is run again. A skipped one is looked at again, without a call.
        bool Done(CollectedPullRequest pr, string run) => stored.GetValueOrDefault((pr.Id, run)) is { Skipped: null } old && old.Offered == Knowledge(run, pr).Count;
        // Only pull requests closed in the period asked for; the knowledge is not cut by it.
        var open = folder.PullRequests().Where(p => p.Other == other && (compared.Contains(p.Id) || (unreviewed && p.SourceCommit.Length > 0 && p.TargetCommit.Length > 0)))
            .Where(p => (from is null || p.Closed >= from) && (to is null || p.Closed <= to) && Wanted(p).Any(r => !Done(p, r))).ToList();
        var next = open.Take(limit ?? int.MaxValue).ToList();
        Funnel(other, from, to, compared);
        if (estimate)
        {
            var tokens = next.Select(p => Change(source, p, exclude).Tokens).ToList();
            var heads = KnowledgeStore.Valid(store.AsOf(null, rework)).Sum(e => KnowledgeStore.Head(e).Length) / 4;
            var plain = next.Count(p => !compared.Contains(p.Id));
            var all = next.Zip(tokens).ToList();
            long Runs_(CollectedPullRequest p) => Wanted(p).Count(r => !Done(p, r));
            // A large one is reviewed only where terms of the knowledge occur, at most up to the limit per run.
            long Large(CollectedPullRequest p) => Focus.Select(Change(source, p, exclude).Diff, Knowledge(Widest(p), p), [], maxTokens).Parts.Sum(x => x.Text.Length / 4);
            print(string.Create(C, $"{open.Count} pull requests to replay, {next.Count} in this step: {next.Count - plain} with a decision of the trusted people to compare with, {plain} without (output only). {all.Count(t => t.Second > maxTokens)} of them are large: these are reviewed only where terms of the knowledge occur. About {all.Sum(t => (t.Second <= maxTokens ? t.Second + heads : Large(t.First)) * Runs_(t.First)):N0} input tokens for the changes and the knowledge; what the model reads on top (files, entries) comes in addition, often several times as much. No model was called."));
            return;
        }

        var finished = Each(next, pr =>
        {
            var change = Change(source, pr, exclude);
            if (change.Diff.Length == 0)
            {
                const string reason = "with an empty change";
                foreach (var run in Wanted(pr).Where(r => stored.GetValueOrDefault((pr.Id, r))?.Skipped != reason))
                {
                    folder.AddReplay(new ReplayRun(pr.Id, run, model, 0, [], [], 0, 0, 0m, 0, Skipped: reason));
                }

                return string.Create(C, $"skipped, {reason} ({change.Tokens:N0} tokens)");
            }

            folder.SaveDiff(pr.Id, change.Diff);
            var text = new List<string>();
            var now = new Dictionary<string, ReplayRun>(StringComparer.Ordinal);
            foreach (var run in Wanted(pr))
            {
                var knowledge = Knowledge(run, pr);
                // The same knowledge as an earlier run gives the same review: its result is taken, nothing is called.
                var same = run == Runs.None ? null
                    : knowledge.Count == 0 ? Runs.None
                    : Runs.IsRework(run) && Knowledge(Runs.BaseOf(run), pr).Select(e => e.Id).SequenceEqual(knowledge.Select(e => e.Id)) ? Runs.BaseOf(run) : null;
                ReplayRun Review()
                {
                    if (change.Tokens <= maxTokens)
                    {
                        return replay!.Run(pr.Id, run, change, knowledge);
                    }

                    // Too large for one call: only where terms of the knowledge occur. The run without knowledge sees the hunks all the knowledge points at.
                    var (parts, cut) = Focus.Select(change.Diff, run == Runs.None ? Knowledge(Widest(pr), pr) : knowledge, knowledge, maxTokens);
                    return replay!.RunFocused(pr.Id, run, change, parts, knowledge.Count, cut);
                }

                var result = Done(pr, run) ? stored[(pr.Id, run)]
                    : same is not null && now.TryGetValue(same, out var earlier) ? earlier with { Run = run, Reused = true, ReusedFrom = same }
                    : Review();
                now[run] = result;
                if (!Done(pr, run))
                {
                    folder.AddReplay(result);
                }

                text.Add(string.Create(C, $"{run} {result.Findings.Count}"));
            }

            return (change.Tokens > maxTokens ? string.Create(C, $"large ({change.Tokens:N0} tokens), reviewed where terms of the knowledge occur; ") : "") + "findings: " + string.Join(", ", text);
        });
        Rest("replay", open.Count - finished, "pull requests");
        print("Next: score, then report.");
    }

    /// <summary>Why a pull request has a comparison or not, step by step, so a wrong filter shows.</summary>
    private void Funnel(bool other, DateTimeOffset? from, DateTimeOffset? to, HashSet<int> compared)
    {
        var set = folder.PullRequests().Where(p => p.Other == other && (from is null || p.Closed >= from) && (to is null || p.Closed <= to)).ToList();
        var captured = folder.Captured().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Last());
        var commented = set.Where(p => p.Threads.Count > 0 || p.WithoutPlace > 0).ToList();
        var atLine = commented.Where(p => p.Threads.Count > 0).ToList();
        var changed = atLine.Where(p => p.Changed.Any()).ToList();
        var read = changed.Where(p => captured.ContainsKey(p.Id)).ToList();
        var asked = read.Where(p => captured[p.Id].Threads.Any(t => t.Outcome == "asked")).ToList();
        print(string.Create(C, $"Pull requests of the period: {set.Count} collected. A trusted person commented in {commented.Count}, at a code line in {atLine.Count}; the code there was changed afterwards in {changed.Count}; capture has read {read.Count} of these, found the change asked for in {asked.Count}, and called it a decision beyond the pull request in {asked.Count(p => captured[p.Id].Threads.Any(t => t.IsTarget))}. With a comparison in this replay: {set.Count(p => compared.Contains(p.Id))} (needs also the commit the reviewers saw; with --rework rework nobody commented counts too)."));
    }

    public void Score(IScoring scoring)
    {
        var open = Scoring(folder).Where(s => !s.Valid).ToList();
        var byId = folder.PullRequests().ToDictionary(p => p.Id);
        Each([.. open.Select(s => byId[s.PullRequest]).DistinctBy(p => p.Id)], pr =>
        {
            foreach (var plan in open.Where(s => s.PullRequest == pr.Id))
            {
                folder.AddScore(scoring.Score(pr.Id, plan.Plan));
            }

            return "judged";
        });
        print("Next: report.");
    }

    /// <summary>What has to be judged, per pull request whose first runs are complete, and whether it is judged already.</summary>
    public static IReadOnlyList<(int PullRequest, ScorePlan Plan, bool Valid)> Scoring(DataFolder folder)
    {
        var scores = folder.Scores();
        var replays = folder.Replays().GroupBy(r => (r.PullRequest, r.Run)).ToDictionary(g => g.Key, g => g.Last());
        var captured = folder.Captured().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Last());
        var rework = folder.Rework().ToDictionary(r => r.Id);
        var more = folder.ReworkCaptured().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Last());
        var result = new List<(int, ScorePlan, bool)>();
        foreach (var pr in folder.PullRequests())
        {
            var runs = ((string[])[.. Runs.Of(pr.Other), .. Runs.Rework(pr.Other)]).Select(r => replays.GetValueOrDefault((pr.Id, r))).OfType<ReplayRun>().Where(r => r.Skipped is null).ToList();
            if (runs.Count(r => !Runs.IsRework(r.Run)) < Runs.Of(pr.Other).Count)
            {
                continue;
            }

            var plans = Scorer.Plans(Scorer.CommentPlaces(pr, captured.GetValueOrDefault(pr.Id)), Scorer.ReworkPlaces(rework.GetValueOrDefault(pr.Id), more.GetValueOrDefault(pr.Id)), runs);
            result.AddRange(plans.Select(p => (pr.Id, p, scores.GetValueOrDefault((pr.Id, p.Kind))?.Key == p.Key)));
        }

        return result;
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

    private static ReviewedChange Change(IPullRequestSource source, CollectedPullRequest pr, IReadOnlyList<string> exclude)
    {
        var repository = source.Repository(new PullRequestInfo(pr.Id, pr.Title, "", pr.SourceRef, pr.TargetRef, pr.SourceCommit, pr.TargetCommit, pr.Closed, pr.CloneUrl));
        // Nobody of the trusted people commented: there is no "state they saw", so it is the change as it was merged.
        var reviewed = pr.ReviewedCommit ?? pr.SourceCommit;
        return ReviewedChange.Load(source.Git, repository, pr with { ReviewedCommit = reviewed, BaseCommit = pr.BaseCommit ?? source.Git.Check(repository, "merge-base", pr.TargetCommit, reviewed) }, exclude);
    }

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
