using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Yaar.Spike.Knowledge;

/// <summary>Tokens and cost; <see cref="Usd"/> is null as soon as one call had no price, never 0 instead (design D8).</summary>
internal sealed record Cost(int Calls, long InputTokens, long OutputTokens, decimal? Usd)
{
    public static Cost Of(IEnumerable<(long Input, long Output, decimal? Usd)> calls)
    {
        var list = calls.ToList();
        return new Cost(list.Count, list.Sum(c => c.Input), list.Sum(c => c.Output), list.Any(c => c.Usd is null) ? null : list.Sum(c => c.Usd!.Value));
    }

    public static Cost Of(IEnumerable<ModelCall> calls) => Of(calls.Select(c => (c.InputTokens, c.OutputTokens, c.Usd)));

    [JsonIgnore]
    public long Tokens => InputTokens + OutputTokens;
}

internal sealed record RunRow(string Label, string Run, bool Other, int PullRequests, int Places, int Hits, int Partly, int Unchecked, int Alternatives, Cost Cost);

internal sealed record SupportRow(string Label, int Findings, int Hits, int Justified, int Wrong, int DoesNotMatter);

internal sealed record EvidenceView(int PullRequest, DateTimeOffset At, string Component, bool SamePullRequest);

internal sealed record SourceView(
    string Id, string Title, string When, string Decision, string? Why, string? DoesNotApply, string? Added, IReadOnlyList<EvidenceView> Evidence,
    int PullRequests, DateTimeOffset LastConfirmed, bool SameComponent, IReadOnlyList<string> Contradicts);

/// <param name="Pot">hit | partly | unchecked.</param>
/// <param name="Thread">The comment it met.</param>
/// <param name="Alternatives">It rests on two entries that contradict each other.</param>
internal sealed record FindingView(
    string Run, string Id, string File, int Line, string Message, string? Fix, string Pot, int? Thread, IReadOnlyList<SourceView> Sources, bool Alternatives, string Support);

internal sealed record PlaceView(int Thread, string File, int Line, string Text, string State, string? Outcome, bool Target);

internal sealed record PullRequestView(int Id, string Title, DateTimeOffset Closed, bool Other, IReadOnlyList<PlaceView> Places, IReadOnlyList<FindingView> Findings, Cost Capture);

/// <summary>A mark somebody set by hand on the page <c>check.html</c>.</summary>
/// <param name="Kind">entry | judge | unchecked.</param>
internal sealed record Mark(string Kind, string Key, string Value);

internal sealed record Samples(IReadOnlyList<string> Judge, IReadOnlyList<string> Unchecked);

internal sealed record Counts(
    int PullRequests, int WithThread, int Threads, int WithoutPlace, int Changed, int NotChanged, int CannotTell, int YaarToo, int Captured, int Targets,
    int Entries, int EntriesReplaced, int WithoutReason, int WithAdded, int New, int Confirm, int Replace, int Contradict, IReadOnlyList<int> NewPerQuarter);

/// <summary>Everything the pages show (design D12); also written as <c>results.json</c>.</summary>
internal sealed record Results(
    DateTimeOffset At, SpikeSettings Settings, Counts Training, Counts OtherPeriod, IReadOnlyList<RunRow> Runs, IReadOnlyList<SupportRow> Support,
    Cost Capture, int CapturePullRequests, IReadOnlyDictionary<string, Cost> Spent, IReadOnlyDictionary<string, int> Skipped, int NotScored,
    IReadOnlyList<PullRequestView> PullRequests, IReadOnlyList<SourceView> Entries, Samples Samples, IReadOnlyList<Mark> Marks, int JudgeMarked, int JudgeAgreed)
{
    private const int SampleSize = 20;

    public static readonly IReadOnlyList<string> SupportLabels = ["one evidence, same component", "one evidence, other component", "several evidence", "no entry"];

    public RunRow? Row(string run, bool other = false) => Runs.FirstOrDefault(r => r.Run == run && r.Other == other);

    /// <summary>What knowledge adds to the cost of a review, over all measured pull requests; null without a price.</summary>
    [JsonIgnore]
    public decimal? ExtraReplayUsd => Row("before")?.Cost.Usd - Row("none")?.Cost.Usd;

    [JsonIgnore]
    public int ExtraHits => (Row("before")?.Hits ?? 0) - (Row("none")?.Hits ?? 0);

    [JsonIgnore]
    public decimal? UsdPerExtraHit => ExtraHits > 0 ? (Capture.Usd + ExtraReplayUsd) / ExtraHits : null;

    [JsonIgnore]
    public long? TokensPerExtraHit => ExtraHits > 0 ? (Capture.Tokens + Row("before")!.Cost.Tokens - Row("none")!.Cost.Tokens) / ExtraHits : null;

    public static string JudgeKey(int pullRequest, Judged pair) => string.Create(CultureInfo.InvariantCulture, $"{pullRequest}|{pair.Run}|{pair.Finding}|{pair.Thread}");

    public static string FindingKey(int pullRequest, string run, string finding) => string.Create(CultureInfo.InvariantCulture, $"{pullRequest}|{run}|{finding}");

    public static Results Build(DataFolder folder, DateTimeOffset now)
    {
        var collected = folder.PullRequests();
        var captured = folder.Captured().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Last());
        var store = new KnowledgeStore(folder.Events());
        var all = store.AsOf(null);
        var replays = folder.Replays().GroupBy(r => (r.PullRequest, r.Run)).ToDictionary(g => g.Key, g => g.Last());
        var scores = folder.Scores();
        var calls = folder.Calls();
        var marks = folder.Load<List<Mark>>("marks.json") ?? [];
        var value = marks.GroupBy(m => (m.Kind, m.Key)).ToDictionary(g => g.Key, g => g.Last().Value);
        var captureCalls = calls.Where(c => c.Step is "capture" or "targets").ToLookup(c => c.PullRequest);

        var views = new List<PullRequestView>();
        var measured = new List<(CollectedPullRequest Pr, int Targets, Dictionary<string, (ReplayRun Run, IReadOnlyList<FindingView> Findings)> Runs)>();
        var skipped = new Dictionary<string, int>(StringComparer.Ordinal);
        var notScored = 0;
        var pairs = new List<(int PullRequest, Judged Pair)>();
        foreach (var pr in collected)
        {
            var result = captured.GetValueOrDefault(pr.Id);
            var threads = result?.Threads.ToDictionary(t => t.Thread) ?? [];
            var places = pr.Threads.Select(t => new PlaceView(t.Thread, t.File, t.Line, t.Text, t.State, threads.GetValueOrDefault(t.Thread)?.Outcome,
                threads.GetValueOrDefault(t.Thread)?.IsTarget == true)).ToList();
            var runs = Runs_(pr).Select(r => replays.GetValueOrDefault((pr.Id, r))).OfType<ReplayRun>().ToList();
            var findings = new List<FindingView>();
            if (runs.FirstOrDefault(r => r.Skipped is not null) is { Skipped: { } reason })
            {
                skipped[reason] = skipped.GetValueOrDefault(reason) + 1;
            }
            else if (runs.Count == Runs_(pr).Count && result is not null)
            {
                var score = scores.GetValueOrDefault(pr.Id);
                if (score is null || score.Key != Scorer.KeyOf(runs, result))
                {
                    notScored++;
                }
                else
                {
                    // The pairs of a reused run stand in the run without knowledge already.
                    pairs.AddRange(score.Pairs.Where(p => !runs.Any(r => r.Reused && r.Run == p.Run)).Select(p => (pr.Id, p)));
                    var perRun = new Dictionary<string, (ReplayRun, IReadOnlyList<FindingView>)>(StringComparer.Ordinal);
                    foreach (var run in runs)
                    {
                        var entries = (run.Run == Yaar.Spike.Knowledge.Runs.Before ? store.AsOf(pr.Closed) : all).ToDictionary(e => e.Id, StringComparer.Ordinal);
                        var assigned = Scorer.Assign(score.Pairs.Where(p => p.Run == run.Run));
                        var list = run.Findings.Select(f => View(f, run.Run, pr, assigned.GetValueOrDefault(f.Id), entries)).ToList();
                        perRun[run.Run] = (run, list);
                        findings.AddRange(list);
                    }

                    measured.Add((pr, Scorer.Targets(result).Count, perRun));
                }
            }

            if (places.Count > 0)
            {
                views.Add(new PullRequestView(pr.Id, pr.Title, pr.Closed, pr.Other, places, findings, Cost.Of(captureCalls[pr.Id])));
            }
        }

        var rows = new List<RunRow>();
        foreach (var other in (bool[])[false, true])
        {
            var set = measured.Where(m => m.Pr.Other == other).ToList();
            if (set.Count == 0)
            {
                continue;
            }

            rows.AddRange(Yaar.Spike.Knowledge.Runs.Of(other).Select(run => Row((other ? "other period, " : "") + run, run, other, set)));
            if (!other && set.Count > 1)
            {
                // The first pull requests see almost no knowledge.
                var half = set.Skip(set.Count / 2).ToList();
                rows.Add(Row("before, second half", "before-half", false, half, Yaar.Spike.Knowledge.Runs.Before));
                rows.Add(Row("none, second half", "none-half", false, half, Yaar.Spike.Knowledge.Runs.None));
            }
        }

        var before = views.Where(v => !v.Other).SelectMany(v => v.Findings.Where(f => f.Run == Yaar.Spike.Knowledge.Runs.Before).Select(f => (v.Id, Finding: f))).ToList();
        string? Marked((int Id, FindingView Finding) f) => value.GetValueOrDefault(("unchecked", FindingKey(f.Id, f.Finding.Run, f.Finding.Id)));
        var support = SupportLabels.Select(label =>
        {
            var some = before.Where(f => f.Finding.Support == label).ToList();
            return new SupportRow(label, some.Count, some.Count(f => f.Finding.Pot == "hit"), some.Count(f => Marked(f) == "justified"),
                some.Count(f => Marked(f) == "wrong"), some.Count(f => Marked(f) == "does not matter"));
        }).ToList();

        var old = folder.Load<Samples>("samples.json");
        var trainingIds = collected.Where(p => !p.Other).Select(p => p.Id).ToHashSet();
        var judgeKeys = pairs.Where(p => trainingIds.Contains(p.PullRequest))
            .Select(p => (Key: JudgeKey(p.PullRequest, p.Pair), Met: p.Pair.Verdict != "no")).DistinctBy(p => p.Key).ToList();
        // Half of the pairs the model called the same, half it did not: with chance alone nearly all would be "no".
        var judged = Sample(old?.Judge, [.. judgeKeys.Where(k => k.Met).Select(k => k.Key)], SampleSize / 2)
            .Concat(Sample(old?.Judge, [.. judgeKeys.Where(k => !k.Met).Select(k => k.Key)], SampleSize / 2)).ToList();
        var uncheckedKeys = before.Where(f => f.Finding.Pot == "unchecked").Select(f => FindingKey(f.Id, f.Finding.Run, f.Finding.Id)).ToList();
        var samples = new Samples(judged, Sample(old?.Unchecked, uncheckedKeys, SampleSize));
        var verdicts = pairs.GroupBy(p => JudgeKey(p.PullRequest, p.Pair)).ToDictionary(g => g.Key, g => g.First().Pair.Verdict);
        var judgeMarks = value.Where(m => m.Key.Kind == "judge" && verdicts.ContainsKey(m.Key.Key)).ToList();

        var trainingCapture = calls.Where(c => c.Step == "capture").ToList();
        return new Results(now, folder.Load<SpikeSettings>("settings.json") ?? new SpikeSettings(),
            Count([.. collected.Where(p => !p.Other)], captured, folder.Events(), all), Count([.. collected.Where(p => p.Other)], captured, [], []),
            rows, support, Cost.Of(trainingCapture), collected.Count(p => !p.Other && captured.ContainsKey(p.Id) && p.Changed.Any()),
            calls.GroupBy(c => c.Step).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => Cost.Of(g)),
            skipped, notScored, views, [.. all.Select(e => Source(e, null, null))], samples, marks, judgeMarks.Count, judgeMarks.Count(m => verdicts[m.Key.Key] == m.Value));
    }

    private static IReadOnlyList<string> Runs_(CollectedPullRequest pr) => Yaar.Spike.Knowledge.Runs.Of(pr.Other);

    private static RunRow Row(string label, string run, bool other,
        List<(CollectedPullRequest Pr, int Targets, Dictionary<string, (ReplayRun Run, IReadOnlyList<FindingView> Findings)> Runs)> set, string? source = null)
    {
        var runs = set.Select(m => m.Runs[source ?? run]).ToList();
        var findings = runs.SelectMany(r => r.Findings).ToList();
        return new RunRow(label, run, other, set.Count, set.Sum(m => m.Targets), findings.Count(f => f.Pot == "hit"), findings.Count(f => f.Pot == "partly"),
            findings.Count(f => f.Pot == "unchecked"), findings.Count(f => f.Alternatives), Cost.Of(runs.Select(r => (r.Run.InputTokens, r.Run.OutputTokens, r.Run.Usd))));
    }

    private static FindingView View(ReplayFinding finding, string run, CollectedPullRequest pr, Judged? met, IReadOnlyDictionary<string, Entry> entries)
    {
        var used = finding.Entries.Select(e => entries.GetValueOrDefault(e)).OfType<Entry>().ToList();
        var sources = used.Select(e => Source(e, pr.Id, finding.File)).ToList();
        var support = sources.Count == 0 ? SupportLabels[3]
            : sources.Any(s => s.PullRequests > 1) ? SupportLabels[2]
            : sources.Any(s => s.SameComponent) ? SupportLabels[0] : SupportLabels[1];
        return new FindingView(run, finding.Id, finding.File, finding.Line, finding.Message, finding.Fix,
            met is null ? "unchecked" : met.Verdict == "yes" ? "hit" : "partly", met?.Thread, sources,
            used.Any(e => used.Any(o => e.Contradicts.Contains(o.Id))), support);
    }

    private static SourceView Source(Entry entry, int? pullRequest, string? file) => new(
        entry.Id, entry.Text.Title, entry.Text.When, entry.Text.Decision, entry.Text.Why, entry.Text.DoesNotApply, entry.Text.Added,
        [.. entry.Evidence.Select(e => new EvidenceView(e.PullRequest, e.At, e.Component, e.PullRequest == pullRequest))],
        entry.PullRequests, entry.LastConfirmed, file is not null && entry.Evidence.Any(e => InComponent(file, e.Component)), entry.Contradicts);

    private static bool InComponent(string file, string component) =>
        component == "(root)" ? !file.Contains('/', StringComparison.Ordinal) : file.StartsWith(component + "/", StringComparison.OrdinalIgnoreCase);

    private static Counts Count(IReadOnlyList<CollectedPullRequest> pullRequests, Dictionary<int, CapturedPullRequest> captured, IReadOnlyList<KnowledgeEvent> events, IReadOnlyList<Entry> entries)
    {
        var threads = pullRequests.SelectMany(p => p.Threads).ToList();
        var results = pullRequests.Select(p => captured.GetValueOrDefault(p.Id)).OfType<CapturedPullRequest>().ToList();
        var learning = pullRequests.Where(p => p.Changed.Any() && captured.ContainsKey(p.Id)).Select(p => p.Id).ToList();
        int Event(string kind) => results.SelectMany(r => r.Threads).Count(t => t.Event == kind);
        var quarters = Enumerable.Range(0, 4).Select(q => learning.Skip(learning.Count * q / 4).Take(learning.Count * (q + 1) / 4 - learning.Count * q / 4).ToHashSet())
            .Select(ids => events.Count(e => e.Kind == "new" && ids.Contains(e.Evidence.PullRequest))).ToList();
        return new Counts(pullRequests.Count, pullRequests.Count(p => p.Threads.Count > 0), threads.Count, pullRequests.Sum(p => p.WithoutPlace),
            threads.Count(t => t.State == ThreadState.Changed), threads.Count(t => t.State == ThreadState.NotChanged), threads.Count(t => t.State == ThreadState.CannotTell),
            threads.Count(t => t.State == ThreadState.YaarToo), learning.Count, results.SelectMany(r => r.Threads).Count(t => t.IsTarget),
            entries.Count, entries.Count(e => e.ReplacedBy is not null), entries.Count(e => e.Text.Why is null), entries.Count(e => e.Text.Added is not null),
            Event("new"), Event("confirm"), Event("replace"), Event("contradict"), quarters);
    }

    /// <summary>The same sample every time: what was drawn before stays, new ones are drawn by a hash of their key.</summary>
    private static List<string> Sample(IReadOnlyList<string>? old, IReadOnlyList<string> keys, int size)
    {
        var known = keys.ToHashSet(StringComparer.Ordinal);
        return
        [
            .. (old ?? []).Where(known.Contains)
                .Concat(keys.OrderBy(k => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(k))), StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal).Take(size),
        ];
    }
}
