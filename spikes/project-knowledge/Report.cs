using System.Globalization;
using System.Text;

namespace Yaar.Spike.Knowledge;

/// <summary>Writes the pages, <c>results.json</c> and <c>report-public.md</c> (design D10, D12).</summary>
internal static class Report
{
    public static Results Write(DataFolder folder, DateTimeOffset now)
    {
        var results = Results.Build(folder, now);
        folder.Save("samples.json", results.Samples);
        folder.Save("results.json", results);
        KnowledgeStore.WriteFiles(new KnowledgeStore(folder.Events()).AsOf(null, true), folder.PathOf("knowledge"));
        var reviews = folder.PathOf("review");
        Directory.CreateDirectory(reviews);
        foreach (var pr in results.PullRequests)
        {
            File.WriteAllText(Path.Join(reviews, pr.Id.ToString(CultureInfo.InvariantCulture) + ".html"), ReviewPage.Render(pr, folder.Diff(pr.Id)));
        }

        File.WriteAllText(folder.PathOf("overview.html"), OverviewPage.Render(results));
        File.WriteAllText(folder.PathOf("check.html"), CheckPage.Render(results));
        File.WriteAllText(folder.PathOf("report-public.md"), Public(results));
        return results;
    }

    /// <summary>Numbers and model ids only: the one file that may go into the public repository.</summary>
    public static string Public(Results r)
    {
        var c = CultureInfo.InvariantCulture;
        var t = r.Training;
        var text = new StringBuilder();
        text.Append(c, $"Models: capture and judge `{r.Settings.CaptureModel ?? "-"}`, replay `{r.Settings.ReplayModel ?? "-"}`. As of {r.At:yyyy-MM-dd}.\n\n");
        text.Append("### Collected\n\n| | Capture period | Other period |\n|---|---|---|\n");
        void Line(string name, Func<Counts, object> value) => text.Append(c, $"| {name} | {value(t)} | {value(r.OtherPeriod)} |\n");
        Line("Completed pull requests", x => x.PullRequests);
        Line("… with a thread of a trusted reviewer at a code line", x => x.WithThread);
        Line("Threads at a code line", x => x.Threads);
        Line("Threads without a code line (left out)", x => x.WithoutPlace);
        Line("Code changed afterwards", x => x.Changed);
        Line("Not changed", x => x.NotChanged);
        Line("Cannot tell", x => x.CannotTell);
        Line("YAAR commented there too (left out)", x => x.YaarToo);
        Line("Target places", x => x.Targets);
        text.Append("\n### Knowledge\n\n| | |\n|---|---|\n");
        text.Append(c, $"| Entries | {t.Entries} |\n| … replaced by a newer one | {t.EntriesReplaced} |\n| … without a reason | {t.WithoutReason} |\n| … where the model added something | {t.WithAdded} |\n");
        text.Append(c, $"| Threads: new / confirm / replace / contradict | {t.New} / {t.Confirm} / {t.Replace} / {t.Contradict} |\n");
        text.Append(c, $"| New entries per quarter of the pull requests | {string.Join(" / ", t.NewPerQuarter)} |\n");
        text.Append(c, $"| Entries marked right / wrong / too local | {Marks("entry", "right")} / {Marks("entry", "wrong")} / {Marks("entry", "too local")} |\n");
        if (r.Rework is { } w)
        {
            text.Append("\n### Rework after the review, where no captured comment stands (step \"rework\")\n\n| | |\n|---|---|\n");
            text.Append(c, $"| Pull requests a trusted person reviewed | {w.Reviewed} |\n| … with rework / without / cannot tell | {w.WithRework} / {w.NoRework} / {w.CannotTell} |\n");
            text.Append(c, $"| Pieces of rework | {w.Pieces} |\n| … at a captured comment / where YAAR commented / new / cut off | {w.Covered} / {w.Yaar} / {w.Open} / {w.Cut} |\n");
            text.Append(c, $"| Target places from rework | {w.Targets} |\n| … explained by a comment elsewhere | {w.TargetsWithComment} |\n");
            text.Append(c, $"| Changes: new / confirm / replace / contradict | {w.New} / {w.Confirm} / {w.Replace} / {w.Contradict} |\n| Entries that rest on rework alone | {w.EntriesOnlyFromRework} |\n");
        }

        text.Append("\n### Capture\n\n| Pull requests | Calls | Input tokens | Output tokens | USD | Per pull request, USD | Per new entry, USD |\n|---|---|---|---|---|---|---|\n");
        text.Append(c, $"| {r.CapturePullRequests} | {r.Capture.Calls} | {r.Capture.InputTokens} | {r.Capture.OutputTokens} | {Usd(r.Capture.Usd)} | {Usd(r.Capture.Usd, r.CapturePullRequests)} | {Usd(r.Capture.Usd, t.Entries)} |\n");
        text.Append("\n### Replay\n\n| Run | Pull requests | Target places | shown | Hits | Decisions | shown | hit | Rework places | Rework hits | Partly | Unchecked | Input tokens | Output tokens | USD | Per pull request, USD |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var row in r.Runs)
        {
            text.Append(c, $"| {row.Label} | {row.PullRequests} | {row.Places} | {row.Shown} | {row.Hits} | {row.Decisions} | {row.DecisionsShown} | {row.DecisionHits} | {row.ReworkPlaces} | {row.ReworkHits} | {row.Partly} | {row.Unchecked} | {row.Cost.InputTokens} | {row.Cost.OutputTokens} | {Usd(row.Cost.Usd)} | {Usd(row.Cost.Usd, row.PullRequests)} |\n");
        }

        text.Append(c, $"\nAn extra hit costs: {Usd(r.UsdPerExtraHit, 1, "cannot be computed (no extra hit or no price)")}, {(r.TokensPerExtraHit is { } tokens ? tokens.ToString(c) + " tokens" : "no extra hit")}.");
        text.Append(c, $"\nFindings that offered alternatives (run \"before\"): {r.Row(Runs.Before)?.Alternatives ?? 0}.");
        text.Append(c, $"\nNot measured: {(r.Skipped.Count == 0 ? "none" : string.Join(", ", r.Skipped.Select(s => string.Create(c, $"{s.Value} {s.Key}"))))}; not scored yet: {r.NotScored}.\n");
        if (r.Output is { Count: > 0 } rows)
        {
            text.Append("\n### Pull requests the trusted people did not decide on (output only)\n\n| Run | Pull requests | Findings | of these from an entry | Input tokens | Output tokens | USD | Per pull request, USD |\n|---|---|---|---|---|---|---|---|\n");
            foreach (var row in rows)
            {
                text.Append(c, $"| {(row.Other ? "other period, " : "")}{row.Run} | {row.PullRequests} | {row.Findings} | {row.FromEntries} | {row.Cost.InputTokens} | {row.Cost.OutputTokens} | {Usd(row.Cost.Usd)} | {Usd(row.Cost.Usd, row.PullRequests)} |\n");
            }
        }

        text.Append("\n### One evidence or several (run \"before\")\n\n| Entry the finding rests on | Findings | Hits | In the sample: justified | wrong | does not matter |\n|---|---|---|---|---|---|\n");
        foreach (var row in r.Support)
        {
            text.Append(c, $"| {row.Label} | {row.Findings} | {row.Hits} | {row.Justified} | {row.Wrong} | {row.DoesNotMatter} |\n");
        }

        text.Append(c, $"\nJudge model and owner agree: {r.JudgeAgreed} of {r.JudgeMarked} marked pairs.\n");
        text.Append("\n### Everything that was called, also twice or failed\n\n| Step | Calls | Input tokens | Output tokens | USD |\n|---|---|---|---|---|\n");
        foreach (var (step, cost) in r.Spent)
        {
            text.Append(c, $"| {step} | {cost.Calls} | {cost.InputTokens} | {cost.OutputTokens} | {Usd(cost.Usd)} |\n");
        }

        return text.ToString();

        int Marks(string kind, string value) => r.Marks.Count(m => m.Kind == kind && m.Value == value);
    }

    public static string Usd(decimal? usd, int per = 1, string none = "no price") =>
        usd is null ? none : per == 0 ? "-" : (usd.Value / per).ToString("0.0000", CultureInfo.InvariantCulture);
}
