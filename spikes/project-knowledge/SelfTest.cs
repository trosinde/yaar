using System.Globalization;
using System.Text.Json;
using Yaar.Core;
using Yaar.Core.Cache;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Spike.Knowledge;

/// <summary>The whole way from pull requests to pages on made-up data: a small git repository of an invented web shop, invented comments, and
/// a model that answers from a table. No network, no real model.</summary>
internal static class SelfTest
{
    private const string Trusted = "trusted@example.invalid";
    private static int _failed;

    public static int Run(string? output)
    {
        _failed = 0;
        var root = Path.Join(Path.GetTempPath(), "knowledge-spike-" + Guid.NewGuid().ToString("N"));
        var target = output ?? Path.Join(root, "data");
        Directory.CreateDirectory(root);
        try
        {
            if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
            {
                throw new ArgumentException($"{target} is not empty");
            }

            Pieces(root);
            Everything(new Shop(Path.Join(root, "shop")), new DataFolder(target));
        }
        finally
        {
            Remove(root, output is null);
        }

        Console.WriteLine(_failed == 0 ? "Self test passed." : string.Create(CultureInfo.InvariantCulture, $"Self test: {_failed} checks FAILED."));
        if (output is not null)
        {
            Console.WriteLine("Pages of the made-up data: " + Path.Join(Path.GetFullPath(target), "overview.html"));
        }

        return _failed == 0 ? 0 : 1;
    }

    private static void Is(string what, object? expected, object? actual)
    {
        var good = Equals(expected, actual);
        _failed += good ? 0 : 1;
        Console.WriteLine((good ? "ok      " : "FAILED  ") + what + (good ? "" : $": expected {expected}, got {actual}"));
    }

    private static bool Throws(Action action)
    {
        try
        {
            action();
            return false;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static void Pieces(string root)
    {
        var text = new EntryText("t", "w", ["x"], "d", null, null, null);
        Evidence At(int day, int pr) => new(pr, pr * 10, new DateTimeOffset(2026, 11, day, 12, 0, 0, TimeSpan.Zero), "src/A");
        var store = new KnowledgeStore(
        [
            new("new", "K-0001", At(5, 1), text), new("confirm", "K-0001", At(8, 3), null), new("new", "K-0002", At(9, 4), text),
            new("replaced", "K-0001", At(9, 4), null, "K-0002"), new("new", "K-0003", At(10, 5), text),
            new("contradicted", "K-0002", At(10, 5), null, "K-0003"), new("contradicted", "K-0003", At(10, 5), null, "K-0002"),
            // Captured last, but closed first.
            new("new", "K-0004", At(1, 9), text),
        ]);
        Is("an entry of day 5 is missing on day 5", "K-0004", string.Join(",", store.AsOf(At(5, 1).At, true).Select(e => e.Id)));
        Is("and is there a moment later", "K-0001,K-0004", string.Join(",", store.AsOf(At(5, 1).At.AddTicks(1), true).Select(e => e.Id)));
        Is("confirming adds an evidence", 2, store.AsOf(At(9, 4).At, true).First(e => e.Id == "K-0001").PullRequests);
        Is("a replaced entry does not hold any more", "K-0002,K-0003,K-0004", string.Join(",", KnowledgeStore.Valid(store.AsOf(null, true)).Select(e => e.Id)));
        Is("before that it still did", null, store.AsOf(At(9, 4).At, true).First(e => e.Id == "K-0001").ReplacedBy);
        Is("a contradiction marks both", "K-0003|K-0002", string.Join("|", store.AsOf(null, true).Where(e => e.Contradicts.Count > 0).Select(e => e.Contradicts[0])));

        var assigned = Scorer.Assign([new("all", "F1", 1, "yes"), new("all", "F1", 2, "yes"), new("all", "F2", 1, "yes"), new("all", "F3", 3, "partly"), new("all", "F4", 3, "no")]);
        Is("one finding counts for one place", "F1:2:yes F2:1:yes F3:3:partly", string.Join(" ", assigned.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => $"{a.Key}:{a.Value.Thread}:{a.Value.Verdict}")));

        var cost = Cost.Of([(100L, 10L, 0.5m), (200L, 20L, 0.25m)]);
        Is("cost is summed", "2 300 30 0.75", string.Create(CultureInfo.InvariantCulture, $"{cost.Calls} {cost.InputTokens} {cost.OutputTokens} {cost.Usd}"));
        Is("a call without a price is no price, not 0", null, Cost.Of([(100L, 10L, 0.5m), (200L, 20L, null)]).Usd);
        Is("and is printed so", "no price", Report.Usd(null));

        var diff = "--- a/x.cs\n+++ b/x.cs\n@@ -5,2 +5,1 @@\n-one\n---two\n+three\n@@ -90,0 +90,1 @@\n+far\n";
        Is("a removed line that starts with -- is no file head", 1, Diffs.Parse(diff).Count);
        Is("only hunks near the comment count", false, Diffs.Touching(diff, 1, 40).Contains("far", StringComparison.Ordinal));
        Is("a file at the root", "(root)", Collector.Component("x.cs", 2));
        Is("a component is the first folders", "src/A", Collector.Component("src/A/B/x.cs", 2));

        // A model that contradicts, replaces and names an entry that does not exist.
        var log = (List<KnowledgeEvent>)[new("new", "K-0001", At(1, 1), text), new("new", "K-0002", At(1, 1), text)];
        const string Said = "\"entry\":{\"title\":\"n\",\"when\":\"w\",\"terms\":[],\"decision\":\"d\"}";
        var three = new CollectedPullRequest(8, "", At(8, 8).At, false, "", "", "", "", "", null, null,
            [.. ((int[])[81, 82, 83, 84]).Select(i => new Candidate(i, "src/A/x.cs", 1, "src/A", "c", null, ThreadState.Changed))], 0);
        var (captured, events) = new Capturer(new Fixed(
            $$"""{"threads":[{"thread":81,"outcome":"asked","general":true,"event":"contradict","id":"K-0001",{{Said}}},{"thread":82,"outcome":"asked","general":true,"event":"replace","id":"K-0002",{{Said}}},{"thread":83,"outcome":"asked","general":true,"event":"confirm","id":"K-7777"},{"thread":84,"outcome":"asked","general":true,"event":"confirm","id":"same as 82"}]}"""))
            .Capture(three, log, 3);
        Is("contradict, replace, an unknown entry, the same twice", "contradict:K-0003 replace:K-0004 none: confirm:K-0004", string.Join(" ", captured.Threads.Select(t => t.Event + ":" + t.Entry)));
        var after = new KnowledgeStore([.. log, .. events]).AsOf(null, true);
        Is("what holds afterwards", "K-0001,K-0003,K-0004", string.Join(",", KnowledgeStore.Valid(after).Select(e => e.Id)));
        SourceView View(string id) => new(id, "t", "w", "d", null, null, null, [new EvidenceView(1, At(1, 1).At, "src/A", false)], 1, At(1, 1).At, true, []);
        var alternatives = ReviewPage.Render(new PullRequestView(1, "t", At(2, 1).At, false, [],
            [new FindingView("before", "F1", "x.cs", 1, "m", null, "unchecked", null, [View("K-0001"), View("K-0003")], true, "")], Cost.Of((IEnumerable<ModelCall>)[])), null);
        Is("contradicting entries are shown as alternatives", true, alternatives.Contains("Both are offered as alternatives", StringComparison.Ordinal));

        var oldLine = JsonSerializer.Deserialize<KnowledgeEvent>("{\"kind\":\"confirm\",\"entry\":\"K-0001\",\"evidence\":{\"pullRequest\":1,\"thread\":2,\"at\":\"2026-11-01T00:00:00+00:00\",\"component\":\"a\"}}", DataFolder.Json);
        Is("data written before the step \"rework\" existed is still read", "2 True", $"{oldLine?.Evidence.Thread} {oldLine?.Evidence.Change is null}");

        var repository = Path.Join(root, "working-copy");
        Directory.CreateDirectory(Path.Join(repository, ".git"));
        Is("data inside a git working copy is refused", true, Throws(() => _ = new DataFolder(Path.Join(repository, "data"))));

        var broken = new DataFolder(Path.Join(root, "broken"));
        broken.AddCall(new ModelCall("judge", 1, "m", 1, 1, 0m, 1));
        File.AppendAllText(broken.PathOf("calls.jsonl"), "{\"step\":\"jud");
        broken.AddCall(new ModelCall("judge", 2, "m", 1, 1, 0m, 1));
        Is("a line that was cut off costs only itself", 2, broken.Calls().Count);
        broken.AddCapture(new CapturedPullRequest(1, At(1, 1).At, false, []), [new("new", "K-0001", At(1, 1), text)]);
        File.AppendAllText(broken.PathOf("events.jsonl"), JsonSerializer.Serialize(new KnowledgeEvent("new", "K-0002", At(2, 2), text), DataFolder.Json) + "\n");
        Is("events of a pull request that was not finished do not count", 1, broken.Events().Count);
        broken.AddCapture(new CapturedPullRequest(2, At(2, 2).At, false, []), [new("new", "K-0002", At(2, 2), text)]);
        Is("and are not there twice when it is captured again", 2, broken.Events().Count);
    }

    private static void Everything(Shop shop, DataFolder folder)
    {
        var output = new List<string>();
        var workflow = new Workflow(folder, output.Add);
        var model = new MadeUpModel();
        var ask = new CountedModel("made-up-model", model.Answer, folder);
        IReadOnlyList<DiscoveryReviewer> people = [new("Trusted Person", Trusted)];
        var november = new CollectRequest(Shop.At(11, 1), Shop.At(11, 30), false, people);
        workflow.Keep("capture", ask.Model);
        workflow.Keep("replay", ask.Model);
        workflow.Collect(new Collector(shop), november);
        var pullRequests = folder.PullRequests();
        Candidate Thread(int id) => folder.PullRequests().SelectMany(p => p.Threads).First(t => t.Thread == id);
        Is("pull requests are read oldest first", "7,9,12,15,17,19,23", string.Join(",", pullRequests.Select(p => p.Id)));
        Is("a comment before the rework: changed", ThreadState.Changed, Thread(71).State);
        Is("the code before is the code of that day", true, Thread(71).Before!.Contains("country switch", StringComparison.Ordinal));
        Is("the rework is what came later", true, Thread(71).After!.Contains('+') && Thread(71).After!.Contains("_tariffs.For(order)", StringComparison.Ordinal));
        Is("a comment nobody followed", ThreadState.NotChanged, Thread(73).State);
        Is("YAAR commented the same place: no evidence", ThreadState.YaarToo, Thread(121).State);
        Is("a comment older than every commit: cannot tell", ThreadState.CannotTell, Thread(151).State);
        Is("a thread of another person and one of YAAR are left out", false, pullRequests.SelectMany(p => p.Threads).Any(t => t.Thread is 74 or 120));
        Is("entered as reviewer only gives nothing", 0, pullRequests.First(p => p.Id == 15).Threads.Count(t => t.State == ThreadState.Changed));
        Is("the reviewed commit is not the final one", true, pullRequests[0].ReviewedCommit is { } reviewed && reviewed != pullRequests[0].SourceCommit);

        workflow.Capture(new Capturer(ask), other: false, limit: 1, unclear: false);
        Is("the trial captures only so many", "7", string.Join(",", folder.Captured().Where(c => c.Threads.Count > 0).Select(c => c.Id)));
        Is("and says what is left", true, output[^1].StartsWith("2 pull requests left", StringComparison.Ordinal));
        workflow.Capture(new Capturer(ask), other: false, limit: null, unclear: false);
        var calls = folder.Calls().Count;
        workflow.Capture(new Capturer(ask), other: false, limit: null, unclear: false);
        Is("a second start calls nothing", calls, folder.Calls().Count);
        var entries = new KnowledgeStore(folder.Events()).AsOf(null, true);
        Is("two entries, the first one confirmed", "K-0001:2,K-0002:1", string.Join(",", entries.Select(e => $"{e.Id}:{e.PullRequests}")));
        Is("a typo is no knowledge", "none", folder.Captured().SelectMany(c => c.Threads).First(t => t.Thread == 72).Event);
        Is("no reason is invented", null, entries[1].Text.Why);
        KnowledgeStore.WriteFiles(entries, folder.PathOf("knowledge"));
        var files = Directory.GetFiles(folder.PathOf("knowledge")).ToDictionary(f => f, File.ReadAllText);
        Directory.Delete(folder.PathOf("knowledge"), recursive: true);
        KnowledgeStore.WriteFiles(new KnowledgeStore(folder.Events()).AsOf(null, true), folder.PathOf("knowledge"));
        Is("the files are built again the same", true, files.All(f => File.ReadAllText(f.Key) == f.Value));

        Is("the entries can be checked before any replay", 2, Report.Write(folder, Shop.At(12, 1)).Entries.Count);

        workflow.Collect(new Collector(shop), november with { From = Shop.At(9, 1), To = Shop.At(9, 30), Other = true });
        workflow.Capture(new Capturer(ask), other: true, limit: null, unclear: false);
        Is("another period teaches nothing", 2, new KnowledgeStore(folder.Events()).AsOf(null, true).Count);

        void Replay(bool other, bool rework = false) => workflow.Replay(new Replayer(ask, ask.Model), shop, ask.Model, other, rework, null, 60_000, [], estimate: false);
        calls = folder.Calls().Count;
        workflow.Replay(null, shop, "", false, false, null, 60_000, [], estimate: true);
        Is("an estimate calls nothing", calls, folder.Calls().Count);
        workflow.Replay(null, shop, "", false, false, null, 60_000, [], estimate: true, from: Shop.At(11, 5), to: Shop.At(11, 12));
        Is("replay can be limited to a period", true, output[^1].StartsWith("1 pull requests to replay", StringComparison.Ordinal));
        Replay(false);
        Replay(true);
        var before = folder.Replays().First(r => r is { PullRequest: 7, Run: Runs.Before });
        Is("the first pull request sees no knowledge before", "0 True", $"{before.Offered} {before.Reused}");
        Is("the second sees the first", 1, folder.Replays().First(r => r is { PullRequest: 9, Run: Runs.Before }).Offered);
        Is("the knowledge was opened, not only its head", "K-0001", string.Join(",", folder.Replays().First(r => r is { PullRequest: 9, Run: Runs.Before }).Read));
        Is("another period has no run from before", 2, folder.Replays().Count(r => r.PullRequest == 3));
        Is("the prompt without knowledge does not speak of it", false, model.Seen.Any(s => s.Step == Runs.None && s.Text.Contains("K-0001", StringComparison.Ordinal)));
        calls = folder.Calls().Count;
        Replay(false);
        Is("a second replay calls nothing", calls, folder.Calls().Count);

        workflow.Score(new Scorer(ask));
        calls = folder.Calls().Count;
        workflow.Score(new Scorer(ask));
        Is("a second scoring calls nothing", calls, folder.Calls().Count);

        var now = Shop.At(12, 1);
        var results = Report.Write(folder, now);
        Is("hits without, with all, from before", "0 3 1", $"{results.Row(Runs.None)?.Hits} {results.Row(Runs.All)?.Hits} {results.Row(Runs.Before)?.Hits}");
        Is("places", 3, results.Row(Runs.Before)?.Places);
        var counted = results.Row(Runs.All)!;
        Is("places shown to the review, and decisions: all, shown, hit", "3; 3 3 3", $"{counted.Shown}; {counted.Decisions} {counted.DecisionsShown} {counted.DecisionHits}");
        Is("with the knowledge from before the first pull request shows nothing new", "2 1", $"{results.Row(Runs.Before)!.DecisionsShown} {results.Row(Runs.Before)!.DecisionHits}");
        Is("other period: without and with", "0 1", $"{results.Row(Runs.None, true)?.Hits} {results.Row(Runs.All, true)?.Hits}");
        Is("a finding where nobody commented is unchecked", true, results.Row(Runs.None)?.Unchecked > 0);
        Is("one evidence in another component", 1, results.Support.First(s => s.Label == Results.SupportLabels[1]).Hits);
        Is("cost per extra hit counts capture", (results.Capture.Tokens + results.Row(Runs.Before)!.Cost.Tokens - results.Row(Runs.None)!.Cost.Tokens) / 1, results.TokensPerExtraHit);

        var page = File.ReadAllText(Path.Join(folder.PathOf("review"), "9.html"));
        Is("the review view names the origin", true, page.Contains("generalised from pull request 7", StringComparison.Ordinal));
        Is("and the support", true, page.Contains("One evidence", StringComparison.Ordinal));
        Is("the comment stands beside it", true, page.Contains("Trusted person", StringComparison.Ordinal));
        Is("in its own pull request it says so", true, File.ReadAllText(Path.Join(folder.PathOf("review"), "7.html")).Contains("captured from this same pull request", StringComparison.Ordinal));
        Is("text of a comment is never markup", false, Directory.GetFiles(folder.PathOf("review")).Any(f => File.ReadAllText(f).Contains("<img", StringComparison.Ordinal)));
        var pages = Directory.GetFiles(folder.Root, "*.html", SearchOption.AllDirectories).Select(File.ReadAllText).ToList();
        Is("the pages load nothing", false, pages.Any(p => p.Contains("http://", StringComparison.Ordinal) || p.Contains("https://", StringComparison.Ordinal)));
        Is("no file names a person", false, Directory.GetFiles(folder.Root, "*", SearchOption.AllDirectories).Select(File.ReadAllText)
            .Any(t => t.Contains(Trusted, StringComparison.OrdinalIgnoreCase) || t.Contains("Trusted Person", StringComparison.Ordinal)));

        var open = File.ReadAllText(folder.PathOf("report-public.md"));
        string[] secrets = ["Tariff", "src/", "K-0", "Shipping", "Invoice", "pull request 7", "country"];
        Is("the public report holds numbers only", "", string.Join(",", secrets.Where(s => open.Contains(s, StringComparison.OrdinalIgnoreCase))));

        Rework(shop, folder, workflow, ask, november, people, output);

        folder.Save("marks.json", (List<Mark>)[new("entry", "K-0001", "right"), new("unchecked", results.Samples.Unchecked[0], "wrong"), new("judge", results.Samples.Judge[0], "yes")]);
        var marked = Report.Write(folder, now);
        Is("marks are counted", "1 1", $"{marked.JudgeMarked} {marked.Support.Sum(s => s.Wrong)}");
        Is("what was drawn for the sample stays in it", true, results.Samples.Judge.All(marked.Samples.Judge.Contains) && results.Samples.Unchecked.All(marked.Samples.Unchecked.Contains));

        Is("another model in the same folder is refused", true, Throws(() => workflow.Model("replay", "other-model", null)));
    }

    /// <summary>The second step, on a folder in which capture, replay and score have run already: what was changed after the review where no
    /// captured comment stands. Nothing that was done is done again.</summary>
    private static void Rework(Shop shop, DataFolder folder, Workflow workflow, CountedModel ask, CollectRequest november, IReadOnlyList<DiscoveryReviewer> people, List<string> printed)
    {
        string output_(Workflow _) => printed[^1];
        var first = Report.Write(folder, Shop.At(12, 1));
        int Calls(Func<ModelCall, bool> which) => folder.Calls().Count(which);
        bool Replayed(ModelCall c) => c.Step is "replay-none" or "replay-all" or "replay-before" && c.PullRequest is 7 or 9;
        var (capture, replayed, events) = (Calls(c => c.Step == "capture"), Calls(Replayed), File.ReadAllLines(folder.PathOf("events.jsonl")));

        workflow.Rework(new Collector(shop), new ReworkCollector(shop), shop, november, new ReworkRequest(people));
        var rework = folder.Rework().ToDictionary(r => r.Id);
        Is("a vote of a trusted person is enough", "True False", $"{rework[17].Involved} {rework[17].Comments.Count > 0}");
        Is("rework at a captured comment is not read again", "covered", string.Join(",", rework[7].Pieces.Concat(rework[9].Pieces).Select(p => p.State).Distinct()));
        Is("rework where YAAR commented is left out", "yaar,covered", string.Join(",", rework[12].Pieces.Select(p => p.State)));
        Is("what the target branch brought in between is no rework", "src/Shop/Mail/Sender.cs", string.Join(",", rework[17].Pieces.Select(p => p.File)));
        Is("without a commit before the first comment: cannot tell", null, rework[15].InputCommit);
        Is("a pull request nobody commented gets the commit it was opened with", "opened True", $"{rework[19].InputFrom} {folder.PullRequests().First(p => p.Id == 19).ReviewedCommit is not null}");

        workflow.CaptureRework(new ReworkCapturer(ask), other: false, limit: null);
        workflow.CaptureRework(new ReworkCapturer(ask), other: false, limit: null);
        Is("only rework without a captured comment goes to the model, once", "2 " + capture, $"{Calls(c => c.Step == "capture-rework")} {Calls(c => c.Step == "capture")}");
        Is("what the first capture wrote is untouched", true, File.ReadAllLines(folder.PathOf("events.jsonl")).Take(events.Length).SequenceEqual(events));
        var store = new KnowledgeStore(folder.Events());
        Is("the rework adds an entry and confirms it", "K-0001:2,K-0002:1,K-0003:2", string.Join(",", store.AsOf(null, true).Select(e => $"{e.Id}:{e.PullRequests}")));
        Is("without the rework the knowledge is what it was", "K-0001,K-0002", string.Join(",", store.AsOf(null, false).Select(e => e.Id)));

        workflow.Replay(new Replayer(ask, ask.Model), shop, ask.Model, false, true, null, 60_000, [], estimate: false);
        Is("the runs that were done are not run again", replayed, Calls(Replayed));
        Is("the same knowledge is not asked twice", "before", folder.Replays().First(r => r is { PullRequest: 9, Run: Runs.BeforeRework }).ReusedFrom);
        workflow.Score(new Scorer(ask));
        var judged = Calls(c => c.Step == "judge");
        workflow.Score(new Scorer(ask));
        Is("a second scoring calls nothing", judged, Calls(c => c.Step == "judge"));

        var results = Report.Write(folder, Shop.At(12, 1));
        Is("the first numbers stay", $"{first.Row(Runs.None)?.Hits} {first.Row(Runs.All)?.Hits} {first.Row(Runs.Before)?.Hits} of {first.Row(Runs.Before)?.Places}",
            $"{results.Row(Runs.None)?.Hits} {results.Row(Runs.All)?.Hits} {results.Row(Runs.Before)?.Hits} of {results.Row(Runs.Before)?.Places}");
        Is("rework places, and their hits without, from before, from before + rework, all + rework", "2: 0 0 1 2",
            $"{results.Row(Runs.None)?.ReworkPlaces}: {results.Row(Runs.None)?.ReworkHits} {results.Row(Runs.Before)?.ReworkHits} {results.Row(Runs.BeforeRework)?.ReworkHits} {results.Row(Runs.AllRework)?.ReworkHits}");
        Is("with the rework the comments are hit as before", results.Row(Runs.Before)?.Hits, results.Row(Runs.BeforeRework)?.Hits);
        var page = File.ReadAllText(Path.Join(folder.PathOf("review"), "19.html"));
        Is("the review view shows what was changed after the review", true, page.Contains("Changed after the review", StringComparison.Ordinal) && page.Contains("mailer.Send", StringComparison.Ordinal));
        Is("and that the knowledge was seen in rework", true, page.Contains("generalised from pull request 17", StringComparison.Ordinal) && page.Contains("seen in the rework", StringComparison.Ordinal));
        Is("input against output for every place", true, page.Contains("Input and output", StringComparison.Ordinal));
        var mail = results.Use!.First(e => e.Id == "K-0003");
        Is("an entry comes back at its own places and elsewhere", "17,19: 2 of 2", $"{string.Join(",", mail.LearnedFrom)}: {mail.OwnHits} of {mail.OwnPlaces}");
        var done = Calls(Replayed);
        workflow.Replay(null, shop, "", false, true, null, 60_000, [], estimate: true, unreviewed: true);
        Is("one replay takes all pull requests: those to compare and those with output only", true, output_(workflow).Contains("0 with a decision of the trusted people to compare with, 3 without", StringComparison.Ordinal));
        workflow.Replay(new Replayer(ask, ask.Model), shop, ask.Model, false, true, null, 60_000, [], estimate: false, from: Shop.At(11, 28), unreviewed: true);
        Is("and runs nothing again that was done", done, Calls(Replayed));
        Is("it says why a pull request has a comparison or not", true, printed.Any(l => l.Contains("collected. A trusted person commented in", StringComparison.Ordinal)));
        var output = Report.Write(folder, Shop.At(12, 1));
        var label = output.PullRequests.First(p => p.Id == 23);
        Is("a pull request the trusted people never saw is replayed for its output, in two runs", "True none,before,before-rework", $"{label.OutputOnly} {string.Join(",", label.Runs!)}");
        Is("there the knowledge speaks, and nothing counts as a hit", "K-0001 0", $"{string.Join(",", label.Findings.Where(f => f.Run == Runs.Before).SelectMany(f => f.Sources.Select(x => x.Id)).Distinct())} {label.Findings.Count(f => f.Pot != "unchecked")}");
        Is("the numbers of the comparison stay", $"{results.Row(Runs.Before)?.Hits} of {results.Row(Runs.Before)?.Places} in {results.Row(Runs.Before)?.PullRequests}", $"{output.Row(Runs.Before)?.Hits} of {output.Row(Runs.Before)?.Places} in {output.Row(Runs.Before)?.PullRequests}");
        Is("and a period limits it", 1, output.PullRequests.Count(p => p.OutputOnly));
        Large(shop, folder, results);
        Is("a comment shows how the people decided", true, File.ReadAllText(Path.Join(folder.PathOf("review"), "9.html")).Contains("What was changed afterwards", StringComparison.Ordinal));
    }

    /// <summary>The same replay with a limit so low that every change is "too large": each is reviewed only where terms of the knowledge occur.</summary>
    private static void Large(Shop shop, DataFolder folder, Results whole)
    {
        var copy = new DataFolder(folder.Root + "-large");
        foreach (var file in Directory.GetFiles(folder.Root).Where(f => Path.GetFileName(f) is not ("replays.jsonl" or "scores.jsonl")))
        {
            File.Copy(file, copy.PathOf(Path.GetFileName(file)));
        }

        var ask = new CountedModel("made-up-model", new MadeUpModel().Answer, copy);
        var workflow = new Workflow(copy, _ => { });
        workflow.Replay(new Replayer(ask, ask.Model), shop, ask.Model, false, true, null, 20, [], estimate: false);
        workflow.Score(new Scorer(ask));
        var results = Report.Write(copy, Shop.At(12, 1));
        string Hits(Results r) => string.Join(" ", ((string[])[Runs.None, Runs.All, Runs.Before, Runs.BeforeRework]).Select(x => $"{r.Row(x)?.Hits}+{r.Row(x)?.ReworkHits}"));
        Is("a change above the limit is reviewed all the same, nothing is skipped", "True 0", $"{copy.Replays().All(r => r.Focused)} {results.Skipped.Count}");
        Is("and finds the same", Hits(whole), Hits(results));
        Is("the run without knowledge sees the same parts", true, copy.Replays().Where(r => r.Run == Runs.None).All(r => r.Parts > 0));
        Is("a term must stand alone, not inside a name", "True False", $"{Focus.Occurs("Order", "var x = order.Sum;")} {Focus.Occurs("Order", "var x = reorderList;")}");
        var everywhere = string.Concat(Enumerable.Range(1, 30).Select(i => $"--- a/f{i}.cs\n+++ b/f{i}.cs\n@@ -1 +1,2 @@\n using Common.Helpers;\n+{(i == 7 ? "var x = new RareThing();" : "var y = 1;")}\n"));
        Entry Of(string id, params string[] terms) => new(id, new EntryText("t", "w", terms, "d", null, null, null), [new Evidence(1, 1, Shop.At(11, 1), "a")], null, []);
        var (one, _) = Focus.Select(everywhere, [Of("K-1", "Common.Helpers", "RareThing")], [], 60_000);
        var (none, _) = Focus.Select(everywhere, [Of("K-2", "Common.Helpers")], [], 60_000);
        Is("a term that stands all over the change selects nothing alone", "True 0", $"{one.Count == 1 && one[0].Text.Contains("f7.cs", StringComparison.Ordinal) && !one[0].Text.Contains("f8.cs", StringComparison.Ordinal)} {none.Count}");
        Directory.Delete(copy.Root, recursive: true);
    }

    /// <summary>git marks its objects read-only, which stops a plain delete on Windows.</summary>
    private static void Remove(string root, bool all)
    {
        foreach (var folder in Directory.GetDirectories(root).Where(d => all || Path.GetFileName(d) != "data"))
        {
            foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(folder, recursive: true);
        }

        if (!Directory.EnumerateFileSystemEntries(root).Any())
        {
            Directory.Delete(root);
        }
    }

    /// <summary>An invented web shop in a real git repository, with commits on fixed days.</summary>
    private sealed class Shop : IPullRequestSource
    {
        private readonly string _folder;
        private readonly List<(CompletedPullRequest Pr, List<PullRequestThread> Threads)> _all = [];

        public Shop(string folder)
        {
            _folder = folder;
            Directory.CreateDirectory(folder);
            Git.Check(folder, "init", "--quiet", "--initial-branch=main");
            Commit(At(8, 1), ("src/Shop/Cart/Cart.cs", "class Cart { }\n"), ("README.md", "An invented shop.\n"));

            Add(3, "Shipping cost in the newsletter", 9, "src/Shop/Newsletter/Offer.cs", "Offer", [Said(31, "src/Shop/Newsletter/Offer.cs", 7, 9, "The shipping cost must come from the tariff table, not from the country.")]);
            Add(7, "Shipping cost in the cart", 2, "src/Shop/Cart/Shipping.cs", "Shipping",
            [
                Said(71, "src/Shop/Cart/Shipping.cs", 7, 2, "Please take this from the tariff table. The country says nothing about the cost, because contracts change it. <img src=x onerror=alert(1)>"),
                Said(72, "src/Shop/Cart/Shipping.cs", 3, 2, "There is a typo in this summary, please correct it."),
                Said(73, "src/Shop/Cart/Cart.cs", 1, 2, "We could think about making this class sealed one day."),
                Said(74, "src/Shop/Cart/Shipping.cs", 7, 2, "I would prefer a dictionary at this place here.", "Somebody Else", "somebody@example.invalid"),
            ]);
            Add(9, "Shipping cost on the invoice", 9, "src/Billing/Invoice/InvoiceLine.cs", "InvoiceLine",
            [
                Said(91, "src/Billing/Invoice/InvoiceLine.cs", 7, 9, "Same as in the cart: the tariff table decides, not the country."),
                Said(92, "src/Billing/Invoice/InvoiceLine.cs", 9, 9, "The invoice must not write to the order, it only reads it."),
            ]);
            Add(12, "Shipping cost in the export", 16, "src/Billing/Export/ExportRow.cs", "ExportRow",
            [
                Said(120, "src/Billing/Export/ExportRow.cs", 7, 16, "**Cost from country**\n\n_YAAR · rule DEMO-001 v1.0.0_", "Trusted Person", Trusted),
                Said(121, "src/Billing/Export/ExportRow.cs", 7, 16, "The tariff table decides here as well, not the country."),
                Said(122, "src/Shop/Cart/Cart.cs", 1, 16, "This has nothing to do with the export, please leave it."),
            ], extra: ("src/Shop/Cart/Cart.cs", "class Cart { int _unused; }\n", "class Cart { }\n"));
            Add(15, "Text on the start page", 23, "src/Shop/Start/Start.cs", "Start", [Said(151, "src/Shop/Start/Start.cs", 7, 1, "This was written before anything was pushed to the branch.")]);
            Quiet(17, "Mail after an order", 25, "src/Shop/Mail/Sender.cs", "Sender", mergeTarget: true);
            Quiet(19, "Reminder mail", 27, "src/Shop/Reminder/Reminder.cs", "Reminder", mergeTarget: false);
            Unreviewed(23, "Shipping cost on the label", 28, "src/Shop/Label/Label.cs", "Label");
        }

        /// <summary>A pull request none of the trusted people looked at, merged as it was handed in.</summary>
        private void Unreviewed(int id, string title, int day, string file, string name)
        {
            var branch = "feature/" + id.ToString(CultureInfo.InvariantCulture);
            Git.Check(_folder, "checkout", "--quiet", "-b", branch, "main");
            Commit(At(11, day, 8), (file, Code(name, false)));
            var source = Git.Check(_folder, "rev-parse", "HEAD");
            var target = Git.Check(_folder, "rev-parse", "main");
            Git.Check(_folder, "checkout", "--quiet", "main");
            On(At(11, day + 1)).Check(_folder, "merge", "--quiet", "--no-ff", "-m", "Merge", source);
            _all.Add((new CompletedPullRequest(new PullRequestInfo(id, title, "Some Developer", "refs/heads/" + branch, "refs/heads/main", source, target, At(11, day, 9), "https://shop.invalid/_git/shop"),
                At(11, day + 1), [new PullRequestVote("Somebody Else", 10, false, [])]), []));
        }

        /// <summary>A pull request nobody commented: a trusted person only voted, and the developer reworked it after a talk.</summary>
        private void Quiet(int id, string title, int day, string file, string name, bool mergeTarget)
        {
            string Mail(bool reworked) => reworked
                ? $"namespace Shop;\n\nclass {name}(IMailer mailer)\n{{\n    public void Send(Mail mail) => mailer.Send(mail);\n}}\n"
                : $"namespace Shop;\n\nclass {name}\n{{\n    public void Send(Mail mail) => new SmtpClient().Send(mail);\n}}\n";
            var branch = "feature/" + id.ToString(CultureInfo.InvariantCulture);
            Git.Check(_folder, "checkout", "--quiet", "-b", branch, "main");
            Commit(At(11, day, 8), (file, Mail(false)));
            if (mergeTarget)
            {
                Git.Check(_folder, "checkout", "--quiet", "main");
                Commit(At(11, day, 10), ("docs/notes.md", "Somebody else changed this on the target branch.\n"));
                Git.Check(_folder, "checkout", "--quiet", branch);
                On(At(11, day, 13)).Check(_folder, "merge", "--quiet", "--no-ff", "-m", "Merge main", "main");
            }

            Commit(At(11, day, 18), (file, Mail(true)));
            var source = Git.Check(_folder, "rev-parse", "HEAD");
            var target = Git.Check(_folder, "rev-parse", "main");
            Git.Check(_folder, "checkout", "--quiet", "main");
            On(At(11, day + 1)).Check(_folder, "merge", "--quiet", "--no-ff", "-m", "Merge", source);
            _all.Add((new CompletedPullRequest(new PullRequestInfo(id, title, "Some Developer", "refs/heads/" + branch, "refs/heads/main", source, target, At(11, day, 9), "https://shop.invalid/_git/shop"),
                At(11, day + 1), [new PullRequestVote("Trusted Person", 10, false, [])]), []));
        }

        public GitRunner Git { get; } = new();

        public static DateTimeOffset At(int month, int day, int hour = 12) => new(2026, month, day, hour, 0, 0, TimeSpan.Zero);

        public IReadOnlyList<CompletedPullRequest> Completed(DateTimeOffset from, DateTimeOffset to) => [.. _all.Select(a => a.Pr).Where(p => p.Closed >= from && p.Closed <= to).OrderByDescending(p => p.Closed)];

        public IReadOnlyList<PullRequestThread> Threads(int pullRequest) => _all.First(a => a.Pr.PullRequest.Id == pullRequest).Threads;

        public string Repository(PullRequestInfo pullRequest) => _folder;

        public void Dispose()
        {
        }

        private static (int Id, string File, int Line, int Day, string Text, string Author, string AuthorId) Said(
            int id, string file, int line, int day, string text, string author = "Trusted Person", string authorId = Trusted) => (id, file, line, day, text, author, authorId);

        private static string Code(string name, bool reworked) => reworked
            ? $"namespace Shop;\n\n/// <summary>Shipping cost.</summary>\nclass {name}(Tariffs _tariffs)\n{{\n    public decimal Cost(Order order) =>\n        _tariffs.For(order);\n\n    public decimal Total(Order order) => order.Sum + Cost(order);\n}}\n"
            : $"namespace Shop;\n\n/// <summary>Shiping cost.</summary>\nclass {name}\n{{\n    public decimal Cost(string country) =>\n        country switch {{ \"A\" => 5m, _ => 9m }};\n\n    public void Total(Order order) => order.Sum += Cost(order.Country);\n}}\n";

        /// <summary>Pushed on the day before the comments at 8, commented at 12, reworked at 18, closed a day later.</summary>
        private void Add(int id, string title, int day, string file, string name, (int Id, string File, int Line, int Day, string Text, string Author, string AuthorId)[] threads,
            (string File, string First, string Last)? extra = null)
        {
            var month = id == 3 ? 9 : 11;
            Git.Check(_folder, "checkout", "--quiet", "-b", "feature/" + id.ToString(CultureInfo.InvariantCulture), "main");
            Commit(At(month, day, 8), [(file, Code(name, false)), .. extra is { } first ? [(first.File, first.First)] : ((string, string)[])[]]);
            Commit(At(month, day, 18), [(file, Code(name, true)), .. extra is { } last ? [(last.File, last.Last)] : ((string, string)[])[]]);
            var source = Git.Check(_folder, "rev-parse", "HEAD");
            var target = Git.Check(_folder, "rev-parse", "main");
            Git.Check(_folder, "checkout", "--quiet", "main");
            On(At(month, day + 1)).Check(_folder, "merge", "--quiet", "--no-ff", "-m", "Merge", source);
            _all.Add((
                new CompletedPullRequest(new PullRequestInfo(id, title, "Some Developer", "refs/heads/feature/" + id.ToString(CultureInfo.InvariantCulture), "refs/heads/main", source, target, At(month, day, 9), "https://shop.invalid/_git/shop"), At(month, day + 1), []),
                [.. threads.Select(t => new PullRequestThread(t.Id, "fixed", t.Text, t.File, t.Line, t.Author, t.AuthorId, At(month, t.Day)))]));
        }

        private void Commit(DateTimeOffset at, params (string File, string Text)[] files)
        {
            foreach (var (file, text) in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Join(_folder, file))!);
                File.WriteAllText(Path.Join(_folder, file), text);
            }

            Git.Check(_folder, "add", "--all");
            On(at).Check(_folder, "commit", "--quiet", "-m", "Work");
        }

        private static GitRunner On(DateTimeOffset at) => new()
        {
            Environment = new Dictionary<string, string>
            {
                ["GIT_AUTHOR_DATE"] = at.ToString("o", CultureInfo.InvariantCulture), ["GIT_COMMITTER_DATE"] = at.ToString("o", CultureInfo.InvariantCulture),
                ["GIT_AUTHOR_NAME"] = "Test", ["GIT_AUTHOR_EMAIL"] = "test@example.invalid", ["GIT_COMMITTER_NAME"] = "Test", ["GIT_COMMITTER_EMAIL"] = "test@example.invalid",
            },
        };
    }

    private sealed class Fixed(string json) : IAsk
    {
        public Answer Ask(string step, int pullRequest, string system, string user, IReadOnlyList<IReadTool>? tools = null) =>
            new(JsonSerializer.Deserialize<JsonElement>(json), 0, 0, 0m, 0);
    }

    /// <summary>Answers like a model would, from the words in the prompt.</summary>
    private sealed class MadeUpModel
    {
        public List<(string Step, string Text)> Seen { get; } = [];

        public GatewayResult Answer(string system, string user, IReadOnlyList<IReadTool> tools)
        {
            var json = system.StartsWith("You read the rework", StringComparison.Ordinal) ? Rework(user)
                : system.StartsWith("You capture", StringComparison.Ordinal) ? Capture(user)
                : system.StartsWith("You review", StringComparison.Ordinal) ? Review(user, tools) : Judge(user);
            return new GatewayResult(JsonSerializer.SerializeToElement(json), "", user.Length / 4, 50, null, false, 1);
        }

        private static object Capture(string user)
        {
            var known = user.Contains("K-0001 |", StringComparison.Ordinal);
            var threads = new List<object>();
            foreach (var part in user.Split("<thread id=\"")[1..])
            {
                var id = int.Parse(part[..part.IndexOf('"', StringComparison.Ordinal)], CultureInfo.InvariantCulture);
                threads.Add(part switch
                {
                    _ when part.Contains("typo", StringComparison.Ordinal) || part.Contains("nothing to do", StringComparison.Ordinal) =>
                        new { thread = id, outcome = "asked", general = false, @event = "none", id = (string?)null, entry = (object?)null },
                    _ when part.Contains("must not write", StringComparison.Ordinal) => new
                    {
                        thread = id, outcome = "asked", general = true, @event = "new", id = (string?)null,
                        entry = (object?)new { title = "Billing only reads orders", when = "Code in billing changes an order", terms = (string[])["Order"], decision = "Billing computes from the order and returns the result.", why = (string?)null, doesNotApply = (string?)null, added = (string?)null },
                    },
                    _ when known => new { thread = id, outcome = "asked", general = true, @event = "confirm", id = (string?)"K-0001", entry = (object?)null },
                    _ => new
                    {
                        thread = id, outcome = "asked", general = true, @event = "new", id = (string?)null,
                        entry = (object?)new { title = "Shipping cost comes from the tariff table", when = "A cost is derived from the country of an order", terms = (string[])["Tariffs", "country"], decision = "Read the cost from Tariffs.For(order).", why = (string?)"Contracts change the cost.", doesNotApply = (string?)null, added = (string?)null },
                    },
                });
            }

            return new { threads };
        }

        private const string MailTitle = "Mail goes through the mailer";

        /// <summary>The id of the entry about mail in the heads of a prompt.</summary>
        private static string? MailEntry(string user) => user.Split('\n').FirstOrDefault(l => l.Contains("| " + MailTitle + " |", StringComparison.Ordinal))?[..6];

        private static object Rework(string user)
        {
            var changes = new List<object>();
            foreach (var part in user.Split("<piece id=\"")[1..])
            {
                var id = part[..part.IndexOf('"', StringComparison.Ordinal)];
                var mail = part.Contains("-    public void Send(Mail mail) => new SmtpClient()", StringComparison.Ordinal);
                var known = MailEntry(user);
                changes.Add(new
                {
                    pieces = (string[])[id], what = mail ? "Mail is now sent through the injected mailer instead of an own SmtpClient." : "Something small.",
                    kind = mail ? "design" : "other", general = mail, comment = (int?)null, @event = !mail ? "none" : known is null ? "new" : "confirm", id = mail ? known : null,
                    entry = mail && known is null
                        ? new { title = MailTitle, when = "Code creates an SmtpClient itself", terms = (string[])["IMailer", "SmtpClient"], decision = "Send mail through the injected IMailer.", why = (string?)null, doesNotApply = (string?)null, added = (string?)null }
                        : null,
                });
            }

            return new { changes };
        }

        private object Review(string user, IReadOnlyList<IReadTool> tools)
        {
            var file = user.Split("=== ")[1].Split('\n')[0];
            var findings = new List<object> { new { file, line = 4, message = "The class has no interface.", fix = "Add one.", entries = (string[])[] } };
            var knowledge = tools.FirstOrDefault(t => t.Name == "read_knowledge");
            Seen.Add((knowledge is null ? Runs.None : "with", user));
            if (MailEntry(user) is { } mail && user.Contains("new SmtpClient", StringComparison.Ordinal))
            {
                findings.Add(new { file, line = 5, message = "Mail is sent with an own SmtpClient; this project sends through the mailer.", fix = "Inject IMailer.", entries = (string[])[mail] });
            }

            if (user.Contains("K-0001 |", StringComparison.Ordinal) && user.Contains("country switch", StringComparison.Ordinal))
            {
                knowledge?.Execute(JsonSerializer.SerializeToElement(new { id = "K-0001" }));
                findings.Add(new { file = "/" + file, line = 7, message = "The cost is derived from the country; in this project it comes from the tariff table.", fix = "Use Tariffs.For(order).", entries = (string[])["K-0001", "K-9999"] });
            }

            if (user.Contains("K-0002 |", StringComparison.Ordinal) && file.Contains("Billing", StringComparison.Ordinal))
            {
                findings.Add(new { file, line = 9, message = "Billing must not write to the order.", fix = "Return the total.", entries = (string[])["K-0002"] });
            }

            return new { findings };
        }

        private static object Judge(string user)
        {
            var parts = user.Split('<').Where(p => p.StartsWith("comment ", StringComparison.Ordinal) || p.StartsWith("changed_after_review ", StringComparison.Ordinal) || p.StartsWith("finding ", StringComparison.Ordinal))
                .Select(p => (Id: p.Split('"')[1], Text: p)).ToList();
            bool About(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);
            return new
            {
                pairs = parts.Where(p => p.Id[0] == 'C').SelectMany(p => parts.Where(f => f.Id[0] == 'A').Select(f => (Comment: p, Finding: f)))
                    .Where(p => ((string[])["tariff", "must not write", "mailer"]).Any(w => About(p.Comment.Text, w) && About(p.Finding.Text, w)))
                    .Select(p => new { place = p.Comment.Id, finding = p.Finding.Id, verdict = "yes" }).ToList(),
            };
        }
    }
}
