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

/// <param name="Places">Comments that led to the rework asked for.</param>
/// <param name="Shown">Of these, in a part of the change the review got to see.</param>
/// <param name="Decisions">The places of a pull request that gave the same entry are one decision; one finding can answer them all.</param>
/// <param name="ReworkPlaces">Rework nobody commented at the place (step "rework").</param>
internal sealed record RunRow(
    string Label, string Run, bool Other, int PullRequests, int Places, int Hits, int Partly, int Unchecked, int Alternatives, Cost Cost, int ReworkPlaces = 0, int ReworkHits = 0,
    int Shown = 0, int Decisions = 0, int DecisionsShown = 0, int DecisionHits = 0);

internal sealed record SupportRow(string Label, int Findings, int Hits, int Justified, int Wrong, int DoesNotMatter);

/// <param name="FromRework">Seen in rework without a captured comment.</param>
internal sealed record EvidenceView(int PullRequest, DateTimeOffset At, string Component, bool SamePullRequest, bool FromRework = false);

internal sealed record SourceView(
    string Id, string Title, string When, string Decision, string? Why, string? DoesNotApply, string? Added, IReadOnlyList<EvidenceView> Evidence,
    int PullRequests, DateTimeOffset LastConfirmed, bool SameComponent, IReadOnlyList<string> Contradicts);

/// <param name="Pot">hit | partly | unchecked.</param>
/// <param name="Thread">The comment it met.</param>
/// <param name="Change">The rework it met.</param>
/// <param name="Alternatives">It rests on two entries that contradict each other.</param>
internal sealed record FindingView(
    string Run, string Id, string File, int Line, string Message, string? Fix, string Pot, int? Thread, IReadOnlyList<SourceView> Sources, bool Alternatives, string Support,
    string? Change = null);

/// <param name="After">What the developer changed there afterwards: how the people decided.</param>
/// <param name="Entry">The entry capture wrote or confirmed from it.</param>
/// <param name="ShownIn">The runs whose review got to see this place.</param>
internal sealed record PlaceView(int Thread, string File, int Line, string Text, string State, string? Outcome, bool Target, string? After = null, string? Entry = null,
    IReadOnlyList<string>? ShownIn = null);

/// <summary>Rework nobody commented at the place, as capture grouped it.</summary>
internal sealed record ChangeView(string Id, string What, bool Target, bool Design, string? Comment, string File, int Line, string Diff, string? Entry);

internal sealed record PullRequestView(
    int Id, string Title, DateTimeOffset Closed, bool Other, IReadOnlyList<PlaceView> Places, IReadOnlyList<FindingView> Findings, Cost Capture,
    IReadOnlyList<ChangeView>? Changes = null, IReadOnlyList<string>? Runs = null, bool Focused = false, bool OutputOnly = false);

/// <summary>Pull requests without a place to hit: what the review says there, per run.</summary>
internal sealed record OutputRow(string Run, bool Other, int PullRequests, int Findings, int FromEntries, Cost Cost);

/// <summary>Does an entry come back: at the places it was learned from, and elsewhere.</summary>
/// <param name="OwnPlaces">Places it was learned from, in replayed pull requests.</param>
/// <param name="OwnHits">Of these, hit by the run with all knowledge.</param>
/// <param name="Cited">Findings of the run "before" that rest on it: pull requests it was not learned from.</param>
internal sealed record EntryUse(string Id, string Title, IReadOnlyList<int> LearnedFrom, int OwnPlaces, int OwnHits, int Cited, int CitedHits);

/// <summary>A mark somebody set by hand on the page <c>check.html</c>.</summary>
/// <param name="Kind">entry | judge | unchecked.</param>
internal sealed record Mark(string Kind, string Key, string Value);

internal sealed record Samples(IReadOnlyList<string> Judge, IReadOnlyList<string> Unchecked);

internal sealed record Counts(
    int PullRequests, int WithThread, int Threads, int WithoutPlace, int Changed, int NotChanged, int CannotTell, int YaarToo, int Captured, int Targets,
    int Entries, int EntriesReplaced, int WithoutReason, int WithAdded, int New, int Confirm, int Replace, int Contradict, IReadOnlyList<int> NewPerQuarter);

/// <summary>What the step "rework" added in the capture period.</summary>
internal sealed record ReworkCounts(
    int Reviewed, int CannotTell, int NoRework, int WithRework, int Pieces, int Covered, int Yaar, int Open, int Cut, int Captured, int Changes, int Targets,
    int TargetsWithComment, int New, int Confirm, int Replace, int Contradict, int EntriesOnlyFromRework);

/// <summary>Everything the pages show (design D12); also written as <c>results.json</c>.</summary>
internal sealed record Results(
    DateTimeOffset At, SpikeSettings Settings, Counts Training, Counts OtherPeriod, IReadOnlyList<RunRow> Runs, IReadOnlyList<SupportRow> Support,
    Cost Capture, int CapturePullRequests, IReadOnlyDictionary<string, Cost> Spent, IReadOnlyDictionary<string, int> Skipped, int NotScored,
    IReadOnlyList<PullRequestView> PullRequests, IReadOnlyList<SourceView> Entries, Samples Samples, IReadOnlyList<Mark> Marks, int JudgeMarked, int JudgeAgreed,
    ReworkCounts? Rework = null, IReadOnlyList<EntryUse>? Use = null, IReadOnlyList<OutputRow>? Output = null)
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

    public static string JudgeKey(int pullRequest, Judged pair) => string.Create(CultureInfo.InvariantCulture, $"{pullRequest}|{pair.Run}|{pair.Finding}|{pair.Place}");

    public static string FindingKey(int pullRequest, string run, string finding) => string.Create(CultureInfo.InvariantCulture, $"{pullRequest}|{run}|{finding}");

    private sealed record Measured(CollectedPullRequest Pr, int Places, int ReworkPlaces, Dictionary<string, (ReplayRun Run, IReadOnlyList<FindingView> Findings)> Runs)
    {
        /// <summary>Per run: places shown, decisions shown, decisions hit.</summary>
        public Dictionary<string, (int Shown, int DecisionsShown, int DecisionHits)> Seen { get; } = new(StringComparer.Ordinal);

        public int Decisions { get; init; }

        public bool Focused => Runs.Values.Any(r => r.Run.Focused);
    }

    public static Results Build(DataFolder folder, DateTimeOffset now)
    {
        var collected = folder.PullRequests();
        var captured = folder.Captured().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Last());
        var rework = folder.Rework().ToDictionary(r => r.Id);
        var reworkCaptured = folder.ReworkCaptured().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Last());
        var store = new KnowledgeStore(folder.Events());
        var all = store.AsOf(null, true);
        var replays = folder.Replays().GroupBy(r => (r.PullRequest, r.Run)).ToDictionary(g => g.Key, g => g.Last());
        var scores = folder.Scores();
        var plans = Workflow.Scoring(folder).ToLookup(p => p.PullRequest);
        var calls = folder.Calls();
        var marks = folder.Load<List<Mark>>("marks.json") ?? [];
        var value = marks.GroupBy(m => (m.Kind, m.Key)).ToDictionary(g => g.Key, g => g.Last().Value);
        var captureCalls = calls.Where(c => c.Step is "capture" or "targets" or "capture-rework" or "targets-rework").ToLookup(c => c.PullRequest);

        var views = new List<PullRequestView>();
        var measured = new List<Measured>();
        var skipped = new Dictionary<string, int>(StringComparer.Ordinal);
        var notScored = 0;
        var output = new List<(CollectedPullRequest Pr, List<ReplayRun> Runs)>();
        var pairs = new List<(int PullRequest, Judged Pair)>();
        foreach (var pr in collected)
        {
            var result = captured.GetValueOrDefault(pr.Id);
            var threads = result?.Threads.ToDictionary(t => t.Thread) ?? [];
            var places = pr.Threads.Select(t => new PlaceView(t.Thread, t.File, t.Line, t.Text, t.State, threads.GetValueOrDefault(t.Thread)?.Outcome,
                threads.GetValueOrDefault(t.Thread)?.IsTarget == true, t.After, threads.GetValueOrDefault(t.Thread)?.Entry)).ToList();
            var pieces = rework.GetValueOrDefault(pr.Id)?.Pieces.ToDictionary(p => p.Id) ?? [];
            var comments = rework.GetValueOrDefault(pr.Id)?.Comments.ToDictionary(c => c.Thread) ?? [];
            var changes = (reworkCaptured.GetValueOrDefault(pr.Id)?.Changes ?? []).SelectMany(c => c.Pieces.Select(p => pieces.GetValueOrDefault(p)).OfType<Piece>()
                .Select(p => new ChangeView(c.Id, c.What, c.IsTarget, c.Design, c.Comment is { } id ? comments.GetValueOrDefault(id)?.Text : null, p.File, p.Line, p.Diff, c.Entry))).ToList();
            var commentPlaces = Scorer.CommentPlaces(pr, result).Count;
            var reworkPlaces = Scorer.ReworkPlaces(rework.GetValueOrDefault(pr.Id), reworkCaptured.GetValueOrDefault(pr.Id)).Count;
            var wanted = (string[])[.. Yaar.Spike.Knowledge.Runs.Of(pr.Other), .. Yaar.Spike.Knowledge.Runs.Rework(pr.Other)];
            var runs = wanted.Select(r => replays.GetValueOrDefault((pr.Id, r))).OfType<ReplayRun>().ToList();
            var findings = new List<FindingView>();
            if (runs.FirstOrDefault(r => r.Skipped is not null) is { Skipped: { } reason })
            {
                skipped[reason] = skipped.GetValueOrDefault(reason) + 1;
            }
            else if (runs.Count(r => !Yaar.Spike.Knowledge.Runs.IsRework(r.Run)) == Yaar.Spike.Knowledge.Runs.Of(pr.Other).Count && commentPlaces + reworkPlaces > 0)
            {
                if (plans[pr.Id].Any(p => !p.Valid))
                {
                    notScored++;
                }
                else
                {
                    var judged = plans[pr.Id].SelectMany(p => scores[(pr.Id, p.Plan.Kind)].Pairs).ToList();
                    pairs.AddRange(judged.Select(p => (pr.Id, p)));
                    var perRun = new Dictionary<string, (ReplayRun, IReadOnlyList<FindingView>)>(StringComparer.Ordinal);
                    foreach (var run in runs)
                    {
                        // The pairs of a reused run are those of the run it was taken from.
                        var from = run;
                        while (from.Reused && replays.GetValueOrDefault((pr.Id, from.ReusedFrom ?? Yaar.Spike.Knowledge.Runs.None)) is { } earlier && earlier != from)
                        {
                            from = earlier;
                        }

                        var entries = store.AsOf(Yaar.Spike.Knowledge.Runs.FromBefore(run.Run) ? pr.Closed : null, Yaar.Spike.Knowledge.Runs.IsRework(run.Run)).ToDictionary(e => e.Id, StringComparer.Ordinal);
                        var assigned = Scorer.Assign(judged.Where(p => p.Run == from.Run));
                        var list = run.Findings.Select(f => View(f, run.Run, pr, assigned.GetValueOrDefault(f.Id), entries)).ToList();
                        perRun[run.Run] = (run, list);
                        findings.AddRange(list);
                    }

                    // Several comments of one pull request that gave the same entry are one decision. And a place the review never got to see
                    // cannot be found: both are counted, so "not shown" is not read as "not found".
                    var targets = places.Where(p => p.Target).ToList();
                    var groups = targets.GroupBy(p => p.Entry ?? "thread " + p.Thread.ToString(CultureInfo.InvariantCulture)).ToList();
                    var one = new Measured(pr, commentPlaces, reworkPlaces, perRun) { Decisions = groups.Count };
                    var shown = folder.Diff(pr.Id) is { } diff ? Focus.Shown(diff, all) : [];
                    var seen = new Dictionary<int, List<string>>();
                    foreach (var run in runs)
                    {
                        var from = run;
                        while (from.Reused && replays.GetValueOrDefault((pr.Id, from.ReusedFrom ?? Yaar.Spike.Knowledge.Runs.None)) is { } earlier && earlier != from)
                        {
                            from = earlier;
                        }

                        // The run without knowledge sees the parts all the knowledge points at.
                        var ids = KnowledgeStore.Valid(store.AsOf(Yaar.Spike.Knowledge.Runs.FromBefore(run.Run) ? pr.Closed : null, run.Run == Yaar.Spike.Knowledge.Runs.None || Yaar.Spike.Knowledge.Runs.IsRework(run.Run)))
                            .Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
                        bool Sees(PlaceView p) => !run.Focused || shown.Any(h => Scorer.SameFile(h.File, p.File) && p.Line >= h.First && p.Line <= h.Last && h.Entries.Overlaps(ids));
                        var met = judged.Where(p => p.Run == from.Run && p is { Verdict: "yes", Change: null }).Select(p => p.Thread).ToHashSet();
                        foreach (var place in targets.Where(Sees))
                        {
                            (seen.TryGetValue(place.Thread, out var list) ? list : seen[place.Thread] = []).Add(run.Run);
                        }

                        one.Seen[run.Run] = (targets.Count(Sees), groups.Count(g => g.Any(Sees)), groups.Count(g => g.Any(p => met.Contains(p.Thread))));
                    }

                    for (var i = 0; i < places.Count; i++)
                    {
                        places[i] = places[i] with { ShownIn = seen.GetValueOrDefault(places[i].Thread) ?? [] };
                    }

                    measured.Add(one);
                }
            }

            var outputOnly = commentPlaces + reworkPlaces == 0 && runs.Count > 0 && runs.All(r => r.Skipped is null);
            if (outputOnly)
            {
                // Nothing to hit here: every finding is output, to look at and to sample.
                foreach (var run in runs)
                {
                    var entries = store.AsOf(Yaar.Spike.Knowledge.Runs.FromBefore(run.Run) ? pr.Closed : null, Yaar.Spike.Knowledge.Runs.IsRework(run.Run)).ToDictionary(e => e.Id, StringComparer.Ordinal);
                    findings.AddRange(run.Findings.Select(f => View(f, run.Run, pr, null, entries)));
                }

                output.Add((pr, runs));
            }

            if (places.Count + changes.Count > 0 || outputOnly)
            {
                views.Add(new PullRequestView(pr.Id, pr.Title, pr.Closed, pr.Other, places, findings, Cost.Of(captureCalls[pr.Id]), changes, [.. wanted.Where(r => findings.Any(f => f.Run == r) || runs.Any(x => x.Run == r && x.Skipped is null))], runs.Any(x => x.Focused), outputOnly));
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

            if (!other && set.Any(m => m.Focused) && set.Any(m => !m.Focused))
            {
                // Large pull requests are reviewed another way; their numbers stand apart as well.
                rows.AddRange(Yaar.Spike.Knowledge.Runs.Of(other).Select(run => Row(run + ", large pull requests only", run + "-large", false, [.. set.Where(m => m.Focused)], run)));
            }

            rows.AddRange(Yaar.Spike.Knowledge.Runs.Rework(other).Where(run => set.Any(m => m.Runs.ContainsKey(run)))
                .Select(run => Row((other ? "other period, " : "") + run, run, other, [.. set.Where(m => m.Runs.ContainsKey(run))])));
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
        var chosen = Sample(old?.Judge, [.. judgeKeys.Where(k => k.Met).Select(k => k.Key)], SampleSize / 2)
            .Concat(Sample(old?.Judge, [.. judgeKeys.Where(k => !k.Met).Select(k => k.Key)], SampleSize / 2)).ToList();
        var uncheckedKeys = before.Where(f => f.Finding.Pot == "unchecked").Select(f => FindingKey(f.Id, f.Finding.Run, f.Finding.Id)).ToList();
        var samples = new Samples(chosen, Sample(old?.Unchecked, uncheckedKeys, SampleSize));
        var verdicts = pairs.GroupBy(p => JudgeKey(p.PullRequest, p.Pair)).ToDictionary(g => g.Key, g => g.First().Pair.Verdict);
        var judgeMarks = value.Where(m => m.Key.Kind == "judge" && verdicts.ContainsKey(m.Key.Key)).ToList();

        // An entry at the places it was learned from (run with all knowledge) and at others (run "before").
        var use = all.Select(e =>
        {
            var own = e.Evidence.Select(x => (x.PullRequest, Place: x.Change ?? x.Thread.ToString(CultureInfo.InvariantCulture), Run: x.Change is null ? Yaar.Spike.Knowledge.Runs.All : Yaar.Spike.Knowledge.Runs.AllRework))
                .Select(x => (x.Place, Findings: measured.FirstOrDefault(m => m.Pr.Id == x.PullRequest)?.Runs.GetValueOrDefault(x.Run).Findings)).Where(x => x.Findings is not null).ToList();
            var cited = before.Where(f => f.Finding.Sources.Any(s => s.Id == e.Id)).ToList();
            return new EntryUse(e.Id, e.Text.Title, [.. e.Evidence.Select(x => x.PullRequest).Distinct()], own.Count,
                own.Count(x => x.Findings!.Any(f => f.Pot == "hit" && (f.Change ?? f.Thread?.ToString(CultureInfo.InvariantCulture)) == x.Place)), cited.Count, cited.Count(f => f.Finding.Pot == "hit"));
        }).ToList();

        var outputRows = output.SelectMany(o => o.Runs.Select(r => (o.Pr.Other, Run: r))).GroupBy(x => (x.Other, x.Run.Run)).OrderBy(g => g.Key.Other).ThenBy(g => g.Key.Run.Length)
            .Select(g => new OutputRow(g.Key.Run, g.Key.Other, g.Count(), g.Sum(x => x.Run.Findings.Count), g.Sum(x => x.Run.Findings.Count(f => f.Entries.Count > 0)),
                Cost.Of(g.Select(x => (x.Run.InputTokens, x.Run.OutputTokens, x.Run.Usd))))).ToList();

        var trainingCapture = calls.Where(c => c.Step == "capture").ToList();
        return new Results(now, folder.Load<SpikeSettings>("settings.json") ?? new SpikeSettings(),
            Count([.. collected.Where(p => !p.Other)], captured, folder.Events(), all), Count([.. collected.Where(p => p.Other)], captured, [], []),
            rows, support, Cost.Of(trainingCapture), collected.Count(p => !p.Other && captured.ContainsKey(p.Id) && p.Changed.Any()),
            calls.GroupBy(c => c.Step).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => Cost.Of(g)),
            skipped, notScored, views, [.. all.Select(e => Source(e, null, null))], samples, marks, judgeMarks.Count, judgeMarks.Count(m => verdicts[m.Key.Key] == m.Value),
            Count([.. rework.Values.Where(r => !r.Other && r.Involved)], reworkCaptured, all), use, outputRows);
    }

    private static RunRow Row(string label, string run, bool other, List<Measured> set, string? source = null)
    {
        var runs = set.Select(m => m.Runs[source ?? run]).ToList();
        var findings = runs.SelectMany(r => r.Findings).ToList();
        return new RunRow(label, run, other, set.Count, set.Sum(m => m.Places), findings.Count(f => f is { Pot: "hit", Change: null }), findings.Count(f => f.Pot == "partly"),
            findings.Count(f => f.Pot == "unchecked"), findings.Count(f => f.Alternatives), Cost.Of(runs.Select(r => (r.Run.InputTokens, r.Run.OutputTokens, r.Run.Usd))),
            set.Sum(m => m.ReworkPlaces), findings.Count(f => f is { Pot: "hit", Change: not null }),
            set.Sum(m => m.Seen.GetValueOrDefault(source ?? run).Shown), set.Sum(m => m.Decisions), set.Sum(m => m.Seen.GetValueOrDefault(source ?? run).DecisionsShown),
            set.Sum(m => m.Seen.GetValueOrDefault(source ?? run).DecisionHits));
    }

    private static FindingView View(ReplayFinding finding, string run, CollectedPullRequest pr, Judged? met, Dictionary<string, Entry> entries)
    {
        var used = finding.Entries.Select(e => entries.GetValueOrDefault(e)).OfType<Entry>().ToList();
        var sources = used.Select(e => Source(e, pr.Id, finding.File)).ToList();
        var support = sources.Count == 0 ? SupportLabels[3]
            : sources.Any(s => s.PullRequests > 1) ? SupportLabels[2]
            : sources.Any(s => s.SameComponent) ? SupportLabels[0] : SupportLabels[1];
        return new FindingView(run, finding.Id, finding.File, finding.Line, finding.Message, finding.Fix,
            met is null ? "unchecked" : met.Verdict == "yes" ? "hit" : "partly", met is { Change: null } ? met.Thread : null, sources,
            used.Any(e => used.Any(o => e.Contradicts.Contains(o.Id))), support, met?.Change);
    }

    private static SourceView Source(Entry entry, int? pullRequest, string? file) => new(
        entry.Id, entry.Text.Title, entry.Text.When, entry.Text.Decision, entry.Text.Why, entry.Text.DoesNotApply, entry.Text.Added,
        [.. entry.Evidence.Select(e => new EvidenceView(e.PullRequest, e.At, e.Component, e.PullRequest == pullRequest, e.Change is not null))],
        entry.PullRequests, entry.LastConfirmed, file is not null && entry.Evidence.Any(e => InComponent(file, e.Component)), entry.Contradicts);

    private static bool InComponent(string file, string component) =>
        component == "(root)" ? !file.Contains('/', StringComparison.Ordinal) : file.StartsWith(component + "/", StringComparison.OrdinalIgnoreCase);

    private static Counts Count(List<CollectedPullRequest> pullRequests, Dictionary<int, CapturedPullRequest> captured, IReadOnlyList<KnowledgeEvent> events, IReadOnlyList<Entry> entries)
    {
        var threads = pullRequests.SelectMany(p => p.Threads).ToList();
        var results = pullRequests.Select(p => captured.GetValueOrDefault(p.Id)).OfType<CapturedPullRequest>().ToList();
        var learning = pullRequests.Where(p => p.Changed.Any() && captured.ContainsKey(p.Id)).Select(p => p.Id).ToList();
        int Event(string kind) => results.SelectMany(r => r.Threads).Count(t => t.Event == kind);
        var quarters = Enumerable.Range(0, 4).Select(q => learning.Skip(learning.Count * q / 4).Take(learning.Count * (q + 1) / 4 - learning.Count * q / 4).ToHashSet())
            .Select(ids => events.Count(e => e.Kind == "new" && e.Evidence.Change is null && ids.Contains(e.Evidence.PullRequest))).ToList();
        return new Counts(pullRequests.Count, pullRequests.Count(p => p.Threads.Count > 0), threads.Count, pullRequests.Sum(p => p.WithoutPlace),
            threads.Count(t => t.State == ThreadState.Changed), threads.Count(t => t.State == ThreadState.NotChanged), threads.Count(t => t.State == ThreadState.CannotTell),
            threads.Count(t => t.State == ThreadState.YaarToo), learning.Count, results.SelectMany(r => r.Threads).Count(t => t.IsTarget),
            entries.Count, entries.Count(e => e.ReplacedBy is not null), entries.Count(e => e.Text.Why is null), entries.Count(e => e.Text.Added is not null),
            Event("new"), Event("confirm"), Event("replace"), Event("contradict"), quarters);
    }

    private static ReworkCounts? Count(List<ReworkPullRequest> rework, Dictionary<int, ReworkCaptured> captured, IReadOnlyList<Entry> entries)
    {
        if (rework.Count == 0)
        {
            return null;
        }

        var pieces = rework.SelectMany(r => r.Pieces).ToList();
        var changes = rework.SelectMany(r => captured.GetValueOrDefault(r.Id)?.Changes ?? []).ToList();
        return new ReworkCounts(rework.Count, rework.Count(r => r.InputCommit is null), rework.Count(r => r.InputCommit is not null && r.Pieces.Count == 0), rework.Count(r => r.Pieces.Count > 0),
            pieces.Count, pieces.Count(p => p.State == "covered"), pieces.Count(p => p.State == "yaar"), pieces.Count(p => p.State == "open"), rework.Sum(r => r.Cut),
            rework.Count(r => captured.ContainsKey(r.Id)), changes.Count, changes.Count(c => c.IsTarget), changes.Count(c => c is { IsTarget: true, Comment: not null }),
            changes.Count(c => c.Event == "new"), changes.Count(c => c.Event == "confirm"), changes.Count(c => c.Event == "replace"), changes.Count(c => c.Event == "contradict"),
            entries.Count(e => e.Evidence.All(x => x.Change is not null)));
    }

    /// <summary>The same sample every time: what was drawn before stays, new ones are drawn by a hash of their key.</summary>
    private static List<string> Sample(IReadOnlyList<string>? old, List<string> keys, int size)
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
