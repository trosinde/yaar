using System.Globalization;
using System.Net;
using System.Text;

namespace Yaar.Spike.Knowledge;

/// <summary>Frame and style of the three pages. No external resource; every text is encoded.</summary>
internal static class Page
{
    public static string E(string? text) => WebUtility.HtmlEncode(text ?? "");

    public static string Render(string title, string body, string script = "", string attributes = "") =>
        "<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n"
        + "<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'\">\n"
        + "<title>" + E(title) + "</title>\n<style>\n" + Style + "</style>\n</head>\n<body" + attributes + ">\n" + body
        + (script.Length > 0 ? "<script>\n" + script + "</script>\n" : "") + "</body>\n</html>\n";

    private const string Style = """
        :root{color-scheme:light dark;--bg:#f6f7f9;--card:#fff;--head:#f9fafb;--line:#e4e7ec;--text:#101828;--soft:#475467;--link:#175cd3;--add:#e9f9ee;--del:#fdeeee;--hit:#067647;--hitbg:#d5f5e1;--part:#7a4b00;--partbg:#fdeec4;--open:#344054;--openbg:#e4e7ec;--man:#175cd3;--manbg:#eaf2ff;--bar:#5b8def;--none:#98a2b3}
        @media (prefers-color-scheme:dark){:root{--bg:#0f1318;--card:#171c23;--head:#1d232b;--line:#2c343e;--text:#eef1f5;--soft:#b6bfca;--link:#84b6ff;--add:#12301e;--del:#3a1a1c;--hit:#8be3ae;--hitbg:#153d27;--part:#f5cf7a;--partbg:#43330f;--open:#d0d5dd;--openbg:#333c47;--man:#a9ccff;--manbg:#172a45;--bar:#5b8def;--none:#667085}}
        *{box-sizing:border-box}
        body{margin:0 auto;max-width:1240px;padding:28px 24px 60px;background:var(--bg);color:var(--text);font:15px/1.5 "Segoe UI",system-ui,sans-serif}
        h1{margin:0 0 4px;font-size:25px}h2{margin:32px 0 8px;font-size:19px}h3{margin:0 0 4px;font-size:15px}p{margin:0 0 8px;overflow-wrap:anywhere}
        a{color:var(--link)}.soft{color:var(--soft)}.small{font-size:13px}
        .scroll{overflow-x:auto;border:1px solid var(--line);border-radius:10px;background:var(--card)}
        table{border-collapse:collapse;width:100%}th,td{padding:8px 11px;border-bottom:1px solid var(--line);text-align:left;vertical-align:top}
        thead th{background:var(--head);font-size:13px;color:var(--soft)}tbody tr:last-child td{border-bottom:0}.n{text-align:right;white-space:nowrap;font-variant-numeric:tabular-nums}
        .bars{display:grid;grid-template-columns:max-content 1fr max-content;gap:7px 12px;align-items:center;margin:12px 0 4px}
        .track{height:18px;border-radius:4px;background:var(--openbg);overflow:hidden}.fill{height:100%;background:var(--bar)}.fill.none{background:var(--none)}
        .badge{display:inline-block;border-radius:5px;padding:1px 8px;font-size:13px;font-weight:600;background:var(--openbg);color:var(--open)}
        .badge.hit{background:var(--hitbg);color:var(--hit)}.badge.partly{background:var(--partbg);color:var(--part)}
        .switch{position:sticky;top:0;z-index:2;display:flex;flex-wrap:wrap;gap:8px;align-items:center;padding:10px 0;background:var(--bg)}
        button{border:1px solid var(--line);border-radius:7px;padding:6px 13px;background:var(--card);color:var(--text);font:inherit;cursor:pointer}
        button[aria-pressed=true]{border-color:var(--link);background:var(--manbg);font-weight:600}:focus-visible{outline:2px solid var(--link);outline-offset:1px}
        details.file{margin:14px 0;border:1px solid var(--line);border-radius:10px;background:var(--card);overflow:hidden}
        details.file>summary{padding:9px 13px;background:var(--head);cursor:pointer;font-family:Consolas,ui-monospace,monospace;font-size:13.5px;overflow-wrap:anywhere}
        .code{overflow-x:auto}.code table{font:13px/1.45 Consolas,ui-monospace,monospace}.code td{border:0;padding:0 8px;white-space:pre}
        .code .no{width:1%;text-align:right;color:var(--soft);user-select:none}.code .add td{background:var(--add)}.code .del td{background:var(--del)}.code .hunk td{color:var(--soft);background:var(--head)}
        .code td.note{white-space:normal;padding:8px 12px;font:15px/1.5 "Segoe UI",system-ui,sans-serif}
        .card{max-width:900px;border:1px solid var(--line);border-left:4px solid var(--none);border-radius:8px;padding:11px 14px;margin:4px 0;background:var(--card)}
        .card.hit{border-left-color:var(--hit)}.card.partly{border-left-color:var(--part)}.card.human{border-left-color:var(--man);background:var(--manbg)}
        .source{border-top:1px solid var(--line);margin-top:9px;padding-top:8px;font-size:14px}.nw{white-space:nowrap}.two{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:0 18px}
        .files .card{margin:8px 12px}fieldset{border:0;margin:8px 0 0;padding:0;display:flex;flex-wrap:wrap;gap:6px 18px}label{display:inline-flex;gap:6px;align-items:center;cursor:pointer}
        details.after{margin-top:6px}details.after summary{cursor:pointer;color:var(--link)}
        pre{margin:6px 0 0;padding:8px 10px;overflow-x:auto;border-radius:6px;background:var(--head);font:13px/1.45 Consolas,ui-monospace,monospace}
        """;
}

/// <summary>The first page: what the runs found and what they cost.</summary>
internal static class OverviewPage
{
    public static string Render(Results r)
    {
        var c = CultureInfo.InvariantCulture;
        var html = new StringBuilder("<h1>Capture and Replay</h1>\n");
        html.Append(c, $"<p class=\"soft\">As of {r.At:yyyy-MM-dd HH:mm} · capture and judge: {Page.E(r.Settings.CaptureModel ?? "not run yet")} · replay: {Page.E(r.Settings.ReplayModel ?? "not run yet")} · <a href=\"check.html\">Entries and samples to check by hand</a></p>\n");
        var none = r.Row(Runs.None);
        html.Append("<h2>Does it say what the people said?</h2>\n");
        if (none is null)
        {
            html.Append("<p>No replay is scored yet.</p>\n");
        }
        else
        {
            html.Append(c, $"<p>{none.Places} places where a trusted person's comment led to the rework asked for, in {none.PullRequests} pull requests. A hit is the same concern, in whatever words.</p>\n<div class=\"bars\">\n");
            foreach (var row in r.Runs.Where(x => !x.Run.EndsWith("-half", StringComparison.Ordinal) && !x.Run.EndsWith("-large", StringComparison.Ordinal)))
            {
                html.Append(c, $"<span>{Name(row)}</span><div class=\"track\"><div class=\"fill {row.Run}\" style=\"width:{Percent(row.Hits, row.Places)}%\"></div></div><span class=\"n\">{row.Hits} of {row.Places}</span>\n");
            }

            html.Append("</div>\n");
            if (r.Runs.Any(x => x.ReworkPlaces > 0))
            {
                html.Append(c, $"<p>Rework places: {r.Row(Runs.None)?.ReworkPlaces} places where the code was changed after the review and no captured comment stands. A hit: the review asks for that change.</p>\n<div class=\"bars\">\n");
                foreach (var row in r.Runs.Where(x => !x.Run.EndsWith("-half", StringComparison.Ordinal) && !x.Run.EndsWith("-large", StringComparison.Ordinal) && x.ReworkPlaces > 0))
                {
                    html.Append(c, $"<span>{Name(row)}</span><div class=\"track\"><div class=\"fill {row.Run}\" style=\"width:{Percent(row.ReworkHits, row.ReworkPlaces)}%\"></div></div><span class=\"n\">{row.ReworkHits} of {row.ReworkPlaces}</span>\n");
                }

                html.Append("</div>\n");
            }

            html.Append("<div class=\"scroll\"><table><thead><tr><th>Run</th><th class=\"n\">Pull requests</th><th class=\"n\">Places</th><th class=\"n\">shown</th><th class=\"n\">Hits</th><th class=\"n\">Decisions</th><th class=\"n\">shown</th><th class=\"n\">hit</th><th class=\"n\">Rework places</th><th class=\"n\">Rework hits</th><th class=\"n\">Partly</th><th class=\"n\">Unchecked</th><th class=\"n\">Alternatives</th><th class=\"n\">Tokens per review</th><th class=\"n\">USD per review</th></tr></thead><tbody>\n");
            foreach (var row in r.Runs)
            {
                html.Append(c, $"<tr><td>{Name(row)}</td><td class=\"n\">{row.PullRequests}</td><td class=\"n\">{row.Places}</td><td class=\"n\">{row.Shown}</td><td class=\"n\">{row.Hits}</td><td class=\"n\">{row.Decisions}</td><td class=\"n\">{row.DecisionsShown}</td><td class=\"n\">{row.DecisionHits}</td><td class=\"n\">{row.ReworkPlaces}</td><td class=\"n\">{row.ReworkHits}</td><td class=\"n\">{row.Partly}</td><td class=\"n\">{row.Unchecked}</td><td class=\"n\">{row.Alternatives}</td><td class=\"n\">{row.Cost.Tokens / Math.Max(1, row.PullRequests):N0}</td><td class=\"n\">{Report.Usd(row.Cost.Usd, row.PullRequests)}</td></tr>\n");
            }

            html.Append("</tbody></table></div>\n<p class=\"soft small\">A decision: the comments of one pull request that gave the same entry, so one finding can answer them all. Shown: in a part of the change the review got to see – what was not shown cannot be found, and that is a matter of the key words, not of the model. Unchecked is not wrong: people do not comment everything. \"All knowledge\" is flattered, because it knows the comments of the same pull requests; \"knowledge from before\" is what the system would have brought in operation.</p>\n");
            html.Append("<h2>What the findings rest on (knowledge from before)</h2>\n<div class=\"scroll\"><table><thead><tr><th>Entry behind the finding</th><th class=\"n\">Findings</th><th class=\"n\">Hits</th><th class=\"n\">Sample: justified</th><th class=\"n\">wrong</th><th class=\"n\">does not matter</th></tr></thead><tbody>\n");
            foreach (var row in r.Support)
            {
                html.Append(c, $"<tr><td>{row.Label}</td><td class=\"n\">{row.Findings}</td><td class=\"n\">{row.Hits}</td><td class=\"n\">{row.Justified}</td><td class=\"n\">{row.Wrong}</td><td class=\"n\">{row.DoesNotMatter}</td></tr>\n");
            }

            html.Append(c, $"</tbody></table></div>\n<p class=\"soft small\">{(r.JudgeMarked == 0 ? "The judge model is not checked yet; mark the pairs under \"Entries and samples\"." : string.Create(c, $"You agreed with the judge model in {r.JudgeAgreed} of {r.JudgeMarked} pairs."))}{(r.NotScored > 0 ? string.Create(c, $" {r.NotScored} pull requests are not scored yet.") : "")}{(r.Skipped.Count > 0 ? " Not measured: " + Page.E(string.Join(", ", r.Skipped.Select(s => string.Create(c, $"{s.Value} {s.Key}")))) + "." : "")}</p>\n");
        }

        html.Append("<h2>What does it cost?</h2>\n");
        var most = Math.Max(1, r.Spent.Count == 0 ? 1 : r.Spent.Max(s => s.Value.Tokens));
        html.Append("<div class=\"bars\">\n");
        foreach (var (step, cost) in r.Spent)
        {
            html.Append(c, $"<span>{Step(step)}</span><div class=\"track\"><div class=\"fill{(step is "judge" or "targets" or "targets-rework" ? " none" : "")}\" style=\"width:{Percent(cost.Tokens, most)}%\"></div></div><span class=\"n\">{cost.Tokens:N0} tokens · {cost.Calls} calls · {Usd(cost.Usd)}</span>\n");
        }

        html.Append("</div>\n<div class=\"scroll\"><table><tbody>\n");
        Fact("Capture per pull request", r.CapturePullRequests == 0 ? "-" : string.Create(c, $"{r.Capture.Tokens / r.CapturePullRequests:N0} tokens · {Usd(r.Capture.Usd / r.CapturePullRequests)}"));
        Fact("Capture per new entry", r.Training.Entries == 0 ? "-" : string.Create(c, $"{r.Capture.Tokens / r.Training.Entries:N0} tokens · {Usd(r.Capture.Usd / r.Training.Entries)}"));
        if (none is not null && r.Row(Runs.Before) is { } before)
        {
            Fact("Knowledge makes a review dearer by", string.Create(c, $"{(before.Cost.Tokens - none.Cost.Tokens) / Math.Max(1, before.PullRequests):N0} tokens · {Usd((before.Cost.Usd - none.Cost.Usd) / Math.Max(1, before.PullRequests))}"));
            Fact("An extra hit costs, capture included", r.TokensPerExtraHit is { } tokens ? string.Create(c, $"{tokens:N0} tokens · {Usd(r.UsdPerExtraHit)}") : "no extra hit so far");
        }

        html.Append("</tbody></table></div>\n<p class=\"soft small\">Grey bars are the cost of measuring; they would not exist in operation. \"no price\": the model has none in YAAR's settings.</p>\n");

        var t = r.Training;
        html.Append("<h2>What was captured?</h2>\n<div class=\"scroll\"><table><tbody>\n");
        Fact("Completed pull requests read", string.Create(c, $"{t.PullRequests}, {t.WithThread} of them with a comment of a trusted person at a code line"));
        Fact("Comments at a code line", string.Create(c, $"{t.Threads}: code changed {t.Changed}, not changed {t.NotChanged}, cannot tell {t.CannotTell}, YAAR commented there too {t.YaarToo}"));
        Fact("Entries", string.Create(c, $"{t.Entries}, {t.WithoutReason} of them without a reason"));
        Fact("New · confirmed · replaced · contradicted", string.Create(c, $"{t.New} · {t.Confirm} · {t.Replace} · {t.Contradict}"));
        Fact("New entries per quarter of the pull requests", string.Join(" · ", t.NewPerQuarter));
        if (r.Rework is { } w)
        {
            Fact("Rework: pull requests a trusted person reviewed", string.Create(c, $"{w.Reviewed}: with rework {w.WithRework}, without {w.NoRework}, cannot tell {w.CannotTell}"));
            Fact("Rework: pieces", string.Create(c, $"{w.Pieces}: at a captured comment {w.Covered}, where YAAR commented {w.Yaar}, new {w.Open}; cut off {w.Cut}"));
            Fact("Rework: places that count", string.Create(c, $"{w.Targets}, {w.TargetsWithComment} of them explained by a comment elsewhere"));
            Fact("Rework: new · confirmed · replaced · contradicted", string.Create(c, $"{w.New} · {w.Confirm} · {w.Replace} · {w.Contradict}; {w.EntriesOnlyFromRework} entries rest on rework alone"));
        }

        html.Append("</tbody></table></div>\n");
        if (r.Use is { Count: > 0 } use)
        {
            html.Append("<h2>Does an entry come back?</h2>\n<p class=\"soft\">Input against output. \"Own places\": where the entry was learned, reviewed with all knowledge – if it is not hit there, the entry is worded badly or its terms do not fit. \"Elsewhere\": findings in pull requests it was not learned from (knowledge from before).</p>\n<div class=\"scroll\"><table><thead><tr><th>Entry</th><th>Learned from pull requests</th><th class=\"n\">Own places hit</th><th class=\"n\">Elsewhere: findings</th><th class=\"n\">of these hits</th></tr></thead><tbody>\n");
            foreach (var e in use)
            {
                html.Append(c, $"<tr><td>{Page.E(e.Id)} · {Page.E(e.Title)}</td><td>{string.Join(", ", e.LearnedFrom.Select(p => string.Create(c, $"<a href=\"review/{p}.html\">{p}</a>")))}</td><td class=\"n\">{(e.OwnPlaces == 0 ? "not replayed" : string.Create(c, $"{e.OwnHits} of {e.OwnPlaces}"))}</td><td class=\"n\">{e.Cited}</td><td class=\"n\">{e.CitedHits}</td></tr>\n");
            }

            html.Append("</tbody></table></div>\n");
        }

        Table("Pull requests the knowledge was learned from", "Input: what the people decided there. Output: whether the review says the same – with all knowledge (it knows this pull request) and with the knowledge from before.", r.PullRequests.Where(p => !p.Other && !p.OutputOnly).ToList());
        Table("Pull requests that were never input", "Another period: here the knowledge has to carry over.", r.PullRequests.Where(p => p.Other && !p.OutputOnly).ToList());
        var only = r.PullRequests.Where(p => p.OutputOnly).ToList();
        if (only.Count > 0)
        {
            html.Append("<h2>Pull requests the trusted people did not decide on: output only</h2>\n<p class=\"soft\">Nobody of them commented here, or nothing they said counted. So there is nothing to compare with: you see what the review says, without knowledge and with it. Open a pull request and judge by reading.</p>\n<div class=\"scroll\"><table><thead><tr><th>Run</th><th class=\"n\">Pull requests</th><th class=\"n\">Findings</th><th class=\"n\">of these from an entry</th><th class=\"n\">Tokens per review</th><th class=\"n\">USD per review</th></tr></thead><tbody>\n");
            foreach (var row in r.Output ?? [])
            {
                html.Append(c, $"<tr><td>{(row.Other ? "Other period: " : "")}{RunName(row.Run)}</td><td class=\"n\">{row.PullRequests}</td><td class=\"n\">{row.Findings}</td><td class=\"n\">{row.FromEntries}</td><td class=\"n\">{row.Cost.Tokens / Math.Max(1, row.PullRequests):N0}</td><td class=\"n\">{Report.Usd(row.Cost.Usd, row.PullRequests)}</td></tr>\n");
            }

            html.Append("</tbody></table></div>\n<div class=\"scroll\" style=\"margin-top:12px\"><table><thead><tr><th>Pull request</th><th>Closed</th><th class=\"n\">Findings without knowledge</th><th class=\"n\">Findings with knowledge</th><th class=\"n\">of these from an entry</th><th>Entries used</th></tr></thead><tbody>\n");
            foreach (var pr in only)
            {
                var with = pr.Findings.Where(f => pr.Runs is { Count: > 0 } runs && f.Run == runs[^1]).ToList();
                html.Append(c, $"<tr><td><a href=\"review/{pr.Id}.html\">{pr.Id} · {Page.E(pr.Title)}</a>{(pr.Other ? " <span class=\"soft small\">other period</span>" : "")}</td><td>{pr.Closed:yyyy-MM-dd}</td><td class=\"n\">{pr.Findings.Count(f => f.Run == Runs.None)}</td><td class=\"n\">{with.Count}</td><td class=\"n\">{with.Count(f => f.Sources.Count > 0)}</td><td>{Page.E(string.Join(", ", with.SelectMany(f => f.Sources.Select(x => x.Id)).Distinct().Order(StringComparer.Ordinal)))}</td></tr>\n");
            }

            html.Append("</tbody></table></div>\n");
        }

        void Table(string title, string about, List<PullRequestView> list)
        {
            if (list.Count == 0)
            {
                return;
            }

            var more = list.Any(p => (p.Runs ?? []).Any(Runs.IsRework));
            html.Append(c, $"<h2>{title}</h2>\n<p class=\"soft\">{about}</p>\n<div class=\"scroll\"><table><thead><tr><th>Pull request</th><th>Closed</th><th>Entries learned here</th><th class=\"n\">Places</th><th class=\"n\">Hits without</th><th class=\"n\">Hits all</th><th class=\"n\">Hits before</th>{(more ? "<th class=\"n\">Hits all + rework</th><th class=\"n\">Hits before + rework</th>" : "")}<th class=\"n\">Unchecked</th></tr></thead><tbody>\n");
            foreach (var pr in list)
            {
                var changes = (pr.Changes ?? []).DistinctBy(x => x.Id).ToList();
                string Hits(string run) => !(pr.Runs ?? []).Contains(run) ? "-" : pr.Findings.Count(f => f.Run == run && f.Pot == "hit").ToString(c);
                var entries = pr.Places.Select(p => p.Entry).Concat(changes.Select(x => x.Entry)).OfType<string>().Distinct().Order(StringComparer.Ordinal);
                var last = (pr.Runs ?? []).LastOrDefault(x => !Runs.IsRework(x));
                html.Append(c, $"<tr><td><a href=\"review/{pr.Id}.html\">{pr.Id} · {Page.E(pr.Title)}</a></td><td>{pr.Closed:yyyy-MM-dd}</td><td>{Page.E(string.Join(", ", entries))}</td><td class=\"n\">{pr.Places.Count(p => p.Target) + changes.Count(x => x.Target)}</td><td class=\"n\">{Hits(Runs.None)}</td><td class=\"n\">{Hits(Runs.All)}</td><td class=\"n\">{Hits(Runs.Before)}</td>{(more ? string.Create(c, $"<td class=\"n\">{Hits(Runs.AllRework)}</td><td class=\"n\">{Hits(Runs.BeforeRework)}</td>") : "")}<td class=\"n\">{(last is null ? "-" : pr.Findings.Count(f => f.Run == last && f.Pot == "unchecked").ToString(c))}</td></tr>\n");
            }

            html.Append("</tbody></table></div>\n");
        }

        html.Append("<p class=\"soft small\">How a change is reviewed: the program goes through the changed code and looks where key words of a decision occur. Only these parts are reviewed, with the heads of these decisions; the run without knowledge sees the same parts.</p>\n");

        return Page.Render("Capture and Replay", html.ToString());

        void Fact(string name, string value) => html.Append("<tr><td>").Append(name).Append("</td><td>").Append(Page.E(value)).Append("</td></tr>\n");
    }

    internal static string RunName(string run) => run switch
    {
        Runs.None => "Without knowledge",
        Runs.All => "All knowledge",
        Runs.AllRework => "All knowledge + rework",
        Runs.BeforeRework => "From before + rework",
        _ => "Knowledge from before",
    };

    private static string Name(RunRow row) => row.Run switch
    {
        "before-half" => "Knowledge from before, second half",
        "none-half" => "Without knowledge, second half",
        _ when row.Run.EndsWith("-large", StringComparison.Ordinal) => RunName(row.Run[..^6]) + ", large pull requests only",
        _ => (row.Other ? "Other period: " + RunName(row.Run).ToLowerInvariant() : RunName(row.Run)),
    };

    private static string Step(string step) => step switch
    {
        "capture" => "Capture",
        "targets" => "Finding the places of the other period",
        "judge" => "Judging hits",
        "replay-none" => "Replay without knowledge",
        "replay-all" => "Replay, all knowledge",
        "replay-before" => "Replay, knowledge from before",
        "replay-all-rework" => "Replay, all knowledge + rework",
        "replay-before-rework" => "Replay, from before + rework",
        "capture-rework" => "Capture of the rework",
        "targets-rework" => "Finding the rework of the other period",
        _ => Page.E(step),
    };

    private static string Usd(decimal? usd) => usd is null ? "no price" : usd.Value.ToString("0.0000", CultureInfo.InvariantCulture) + " USD";

    private static string Percent(long part, long whole) => (whole == 0 ? 0 : 100.0 * part / whole).ToString("0.#", CultureInfo.InvariantCulture);
}

/// <summary>One pull request like in a code review: the change, the comments of the people, and the findings of a run at their lines.</summary>
internal static class ReviewPage
{
    private const string Script = """
        const buttons=[...document.querySelectorAll('[data-show]')];
        function show(run){for(const b of buttons)b.setAttribute('aria-pressed',b.dataset.show===run);for(const f of document.querySelectorAll('.f'))f.hidden=!f.classList.contains('r-'+run)}
        for(const b of buttons)b.addEventListener('click',()=>show(b.dataset.show));
        show(document.body.dataset.run);
        """;

    public static string Render(PullRequestView pr, string? diff)
    {
        var c = CultureInfo.InvariantCulture;
        var runs = pr.Runs is { Count: > 0 } present ? present : Runs.Of(pr.Other);
        var changes = pr.Changes ?? [];
        var start = runs.LastOrDefault(r => !Runs.IsRework(r)) ?? runs[^1];
        var html = new StringBuilder("<p><a href=\"../overview.html\">Overview</a></p>\n");
        html.Append(c, $"<h1>{pr.Id} · {Page.E(pr.Title)}</h1>\n<p class=\"soft\">Closed {pr.Closed:yyyy-MM-dd}. The code as the reviewers first saw it. Blue: what the people said and what was changed afterwards. White: what the review of the chosen run says.</p>\n<div class=\"switch\" role=\"group\" aria-label=\"Run\">");
        foreach (var run in runs)
        {
            var some = pr.Findings.Where(f => f.Run == run).ToList();
            html.Append(c, $"<button type=\"button\" data-show=\"{run}\" aria-pressed=\"{(run == start ? "true" : "false")}\">{OverviewPage.RunName(run)} · findings: {some.Count}, hits: {some.Count(f => f.Pot == "hit")}</button>");
        }

        html.Append("</div>\n");
        var targets = pr.Places.Where(p => p.Target).Select(p => (Key: p.Thread.ToString(c), What: p.Text, Where: string.Create(c, $"{p.File}, line {p.Line}"), p.Entry, Kind: "Comment"))
            .Concat(changes.Where(x => x.Target).DistinctBy(x => x.Id).Select(x => (Key: x.Id, x.What, Where: string.Create(c, $"{x.File}, line {x.Line}"), x.Entry, Kind: "Changed after the review"))).ToList();
        if (targets.Count > 0)
        {
            html.Append("<h2>Input and output</h2>\n<div class=\"scroll\"><table><thead><tr><th>What the people decided</th><th>Entry</th>").Append(string.Concat(runs.Select(x => "<th>" + OverviewPage.RunName(x) + "</th>"))).Append("</tr></thead><tbody>\n");
            foreach (var place in targets)
            {
                html.Append(c, $"<tr><td><span class=\"soft small\">{place.Kind} · {Page.E(place.Where)}</span><br>{Text(place.What.Length > 300 ? place.What[..300] + " …" : place.What)}</td><td class=\"nw\">{Page.E(place.Entry ?? "-")}</td>");
                foreach (var run in runs)
                {
                    var met = pr.Findings.FirstOrDefault(f => f.Run == run && (f.Change ?? f.Thread?.ToString(c)) == place.Key);
                    var hidden = pr.Places.FirstOrDefault(p => p.Thread.ToString(c) == place.Key) is { ShownIn: { } runsShown } && !runsShown.Contains(run);
                    html.Append(met is not null ? string.Create(c, $"<td><span class=\"badge {met.Pot}\">{(met.Pot == "hit" ? "Hit" : "Partly")}</span></td>")
                        : hidden ? "<td class=\"soft\">not shown to the review</td>" : "<td class=\"soft\">shown, not found</td>");
                }

                html.Append("</tr>\n");
            }

            html.Append("</tbody></table></div>\n");
        }

        if (pr.Focused)
        {
            html.Append("<p class=\"soft\">The review saw only the parts of this change in which key words of a decision occur.</p>\n");
        }

        var files = Diffs.Parse(diff ?? "");
        if (files.Count == 0)
        {
            html.Append("<p>This pull request was not replayed; you see only what the people said and changed.</p>\n");
        }
        else if (pr.OutputOnly)
        {
            html.Append("<p class=\"soft\">The trusted people decided nothing here, so there is nothing to compare with: every finding is \"unchecked\". Where no state they saw is known, this is the change as it was merged.</p>\n");
        }

        // Files with a comment or a finding first and open.
        bool Marked(string path) => pr.Places.Any(p => Scorer.SameFile(p.File, path)) || pr.Findings.Any(f => Scorer.SameFile(f.File, path)) || changes.Any(x => Scorer.SameFile(x.File, path));
        foreach (var file in files.OrderBy(f => Marked(f.Path) ? 0 : 1))
        {
            html.Append("<details class=\"file\"").Append(Marked(file.Path) ? " open" : "").Append("><summary>").Append(Page.E(file.Path)).Append("</summary>\n<div class=\"code\"><table><tbody>\n");
            var places = pr.Places.Where(p => Scorer.SameFile(p.File, file.Path)).ToList();
            var findings = pr.Findings.Where(f => Scorer.SameFile(f.File, file.Path)).ToList();
            var reworked = changes.Where(x => Scorer.SameFile(x.File, file.Path)).ToList();
            foreach (var line in file.Lines)
            {
                var kind = line.Kind switch { '+' => " class=\"add\"", '-' => " class=\"del\"", '@' => " class=\"hunk\"", _ => "" };
                html.Append(c, $"<tr{kind}><td class=\"no\">{(line.Kind is '@' or '+' ? "" : line.Old)}</td><td class=\"no\">{(line.Kind is '@' or '-' ? "" : line.New)}</td><td>{(line.Kind == '@' ? "…" : line.Kind + Page.E(line.Text))}</td></tr>\n");
                if (line.Kind is ' ' or '+')
                {
                    foreach (var place in places.Where(p => p.Line == line.New).ToList())
                    {
                        html.Append("<tr><td class=\"note\" colspan=\"3\">").Append(Comment(place)).Append("</td></tr>\n");
                        places.Remove(place);
                    }

                    foreach (var change in reworked.Where(x => x.Line == line.New).ToList())
                    {
                        html.Append("<tr><td class=\"note\" colspan=\"3\">").Append(Change(change)).Append("</td></tr>\n");
                        reworked.Remove(change);
                    }

                    foreach (var finding in findings.Where(f => f.Line == line.New).ToList())
                    {
                        html.Append("<tr class=\"f r-").Append(finding.Run).Append("\"><td class=\"note\" colspan=\"3\">").Append(Finding(finding, pr)).Append("</td></tr>\n");
                        findings.Remove(finding);
                    }
                }
            }

            html.Append("</tbody></table></div>\n<div class=\"files\">");
            Rest(html, places, reworked, findings, pr);
            html.Append("</div></details>\n");
        }

        var missing = pr.Places.Where(p => !files.Any(f => Scorer.SameFile(f.Path, p.File))).ToList();
        var elsewhere = pr.Findings.Where(f => !files.Any(x => Scorer.SameFile(x.Path, f.File))).ToList();
        var later = changes.Where(f => !files.Any(x => Scorer.SameFile(x.Path, f.File))).ToList();
        if (missing.Count + elsewhere.Count + later.Count > 0)
        {
            html.Append("<h2>In files outside the shown change</h2>\n");
            Rest(html, missing, later, elsewhere, pr);
        }

        return Page.Render(pr.Id.ToString(c) + " · " + pr.Title, html.ToString(), Script, " data-run=\"" + start + "\"");
    }

    /// <summary>What has no line in the shown change.</summary>
    private static void Rest(StringBuilder html, List<PlaceView> places, List<ChangeView> changes, List<FindingView> findings, PullRequestView pr)
    {
        foreach (var place in places)
        {
            html.Append(Comment(place, away: true));
        }

        foreach (var change in changes)
        {
            html.Append(Change(change, away: true));
        }

        foreach (var finding in findings)
        {
            html.Append("<div class=\"f r-").Append(finding.Run).Append("\">").Append(Finding(finding, pr, away: true)).Append("</div>\n");
        }
    }

    private static string Comment(PlaceView place, bool away = false) =>
        "<div class=\"card human\"><p><span class=\"badge\">Trusted person</span> <span class=\"soft small\">"
        + Page.E(place.Target ? "changed as asked – a place that counts" : place.State != ThreadState.Changed ? place.State
            : place.Outcome switch { "asked" => "changed as asked, but it only matters here", "differently" => "changed in another way", null => "code changed afterwards", _ => "cannot tell what the change answers" })
        + (away ? string.Create(CultureInfo.InvariantCulture, $" · {Page.E(place.File)}, line {place.Line}") : "") + "</span></p><p>" + Text(place.Text) + "</p>" + After(place.After) + "</div>\n";

    /// <summary>Rework nobody commented at the place: what the developer changed after the review.</summary>
    private static string Change(ChangeView change, bool away = false) =>
        "<div class=\"card human\"><p><span class=\"badge\">Changed after the review</span> <span class=\"soft small\">"
        + (change.Target ? "no comment at this place – a place that counts" : change.Design ? "only matters here" : "a fix, a typo or the like – does not count")
        + (away ? string.Create(CultureInfo.InvariantCulture, $" · {Page.E(change.File)}, line {change.Line}") : "") + "</span></p><p>" + Text(change.What) + "</p>"
        + (change.Comment is null ? "" : "<p class=\"soft\">A trusted person wrote: " + Text(change.Comment) + "</p>") + After(change.Diff) + "</div>\n";

    private static string After(string? diff) => string.IsNullOrEmpty(diff) ? ""
        : "<details class=\"after\"><summary>What was changed afterwards</summary><pre>" + Page.E(diff) + "</pre></details>";

    private static string Finding(FindingView f, PullRequestView pr, bool away = false)
    {
        var c = CultureInfo.InvariantCulture;
        var html = new StringBuilder();
        html.Append(c, $"<div class=\"card {f.Pot}\"><p><span class=\"badge {f.Pot}\">{(f.Pot == "hit" ? "Hit" : f.Pot == "partly" ? "Partly" : "Unchecked")}</span>");
        if (f.Thread is { } thread && pr.Places.FirstOrDefault(p => p.Thread == thread) is { } met)
        {
            html.Append(c, $" <span class=\"soft small\">{(f.Pot == "hit" ? "same concern as" : "related to")} the comment at line {met.Line}</span>");
        }
        else if (f.Change is { } change && (pr.Changes ?? []).FirstOrDefault(x => x.Id == change) is { } reworked)
        {
            html.Append(c, $" <span class=\"soft small\">{(f.Pot == "hit" ? "the same as" : "related to")} what was changed after the review at line {reworked.Line}</span>");
        }

        if (away)
        {
            html.Append(c, $" <span class=\"soft small\">{Page.E(f.File)}, line {f.Line}</span>");
        }

        html.Append("</p><p>").Append(Text(f.Message)).Append("</p>");
        if (f.Fix is not null)
        {
            html.Append("<p><strong>Fix:</strong> ").Append(Text(f.Fix)).Append("</p>");
        }

        if (f.Sources.Count == 0)
        {
            return html.Append("<div class=\"source soft\">Rests on no entry of the project knowledge.</div></div>\n").ToString();
        }

        if (f.Alternatives)
        {
            html.Append("<p><strong>Two decisions of the project contradict each other here. Both are offered as alternatives:</strong></p>");
        }

        html.Append(f.Sources.Count > 1 ? "<div class=\"two\">" : "<div>");
        foreach (var source in f.Sources)
        {
            html.Append("<div class=\"source\">").Append(Source(source, true)).Append("</div>");
        }

        return html.Append("</div></div>\n").ToString();
    }

    /// <summary>Where an entry comes from and how well it is supported; never a probability.</summary>
    internal static string Source(SourceView s, bool place)
    {
        var c = CultureInfo.InvariantCulture;
        var origins = s.Evidence.GroupBy(e => e.PullRequest).Select(g => g.First())
            .Select(e => e.SamePullRequest ? "<strong>captured from this same pull request</strong>"
                : string.Create(c, $"generalised from pull request {e.PullRequest} ({e.At:yyyy-MM-dd}, {Page.E(e.Component)}{(e.FromRework ? ", seen in the rework, nobody commented" : "")})"));
        var html = new StringBuilder();
        html.Append(c, $"<p><strong>{Page.E(s.Id)} · {Page.E(s.Title)}</strong></p><p>{string.Join("; ", origins)}</p>");
        html.Append(c, $"<p class=\"soft\">{(s.PullRequests == 1 ? "One evidence – a single case" : string.Create(c, $"{s.PullRequests} evidences from different pull requests"))}, last on {s.LastConfirmed:yyyy-MM-dd}{(place ? s.SameComponent ? " · same component" : " · other component" : "")}</p>");
        html.Append(c, $"<p>{Text(s.Decision)}</p><p class=\"soft\">Applies when: {Text(s.When)}</p><p class=\"soft\">Why: {(s.Why is null ? "not said in the comment" : Text(s.Why))}</p>");
        if (s.DoesNotApply is not null)
        {
            html.Append("<p class=\"soft\">Does not apply: ").Append(Text(s.DoesNotApply)).Append("</p>");
        }

        if (s.Added is not null)
        {
            html.Append("<p class=\"soft\">Added by the model: ").Append(Text(s.Added)).Append("</p>");
        }

        if (s.Contradicts.Count > 0)
        {
            html.Append("<p>Contradicts ").Append(Page.E(string.Join(", ", s.Contradicts))).Append("</p>");
        }

        return html.ToString();
    }

    internal static string Text(string text) => Page.E(text).ReplaceLineEndings("<br>");
}

/// <summary>What people check by hand: entries, judged pairs, unchecked findings. The marks are downloaded as a file.</summary>
internal static class CheckPage
{
    private const string Script = """
        const names=()=>[...document.querySelectorAll('input:checked')].map(i=>({kind:i.dataset.kind,key:i.dataset.key,value:i.value}));
        const count=document.getElementById('count');
        const update=()=>{count.textContent=names().length+' marked'};
        document.addEventListener('change',update);update();
        document.getElementById('save').addEventListener('click',()=>{const a=document.createElement('a');a.href=URL.createObjectURL(new Blob([JSON.stringify(names(),null,1)],{type:'application/json'}));a.download='marks.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),1000)});
        """;

    public static string Render(Results r)
    {
        var c = CultureInfo.InvariantCulture;
        var marks = r.Marks.GroupBy(m => (m.Kind, m.Key)).ToDictionary(g => g.Key, g => g.Last().Value);
        var group = 0;
        var html = new StringBuilder("<p><a href=\"overview.html\">Overview</a></p>\n<h1>Entries and samples to check</h1>\n<p class=\"soft\">Mark what you can judge, leave out the rest. Save the marks, then run the command <strong>marks</strong> and <strong>report</strong>. Nothing is sent anywhere.</p>\n<div class=\"switch\"><button type=\"button\" id=\"save\">Save marks</button><span id=\"count\" class=\"soft\"></span></div>\n");

        html.Append(c, $"<h2>Unchecked findings ({r.Samples.Unchecked.Count})</h2>\n<p class=\"soft\">For a trusted person: nobody commented these places. Would you have said it?</p>\n");
        foreach (var key in r.Samples.Unchecked)
        {
            var parts = key.Split('|');
            var pr = r.PullRequests.First(p => p.Id.ToString(c) == parts[0]);
            var f = pr.Findings.First(x => x.Run == parts[1] && x.Id == parts[2]);
            html.Append(c, $"<div class=\"card\"><p class=\"soft small\"><a href=\"review/{pr.Id}.html\">Pull request {pr.Id}</a> · {Page.E(f.File)}, line {f.Line} · {f.Support}</p><p>{ReviewPage.Text(f.Message)}</p><p><strong>Fix:</strong> {ReviewPage.Text(f.Fix ?? "-")}</p>");
            Choice("unchecked", key, "justified", "wrong", "does not matter");
            html.Append("</div>\n");
        }

        html.Append(c, $"<h2>Same concern? ({r.Samples.Judge.Count})</h2>\n<p class=\"soft\">Does the finding raise the same concern as the comment, or ask for what was changed? What the judge model said is not shown, so it does not lead you.</p>\n");
        foreach (var key in r.Samples.Judge.Order(StringComparer.Ordinal))
        {
            var parts = key.Split('|');
            var pr = r.PullRequests.First(p => p.Id.ToString(c) == parts[0]);
            var f = pr.Findings.First(x => x.Run == parts[1] && x.Id == parts[2]);
            var change = (pr.Changes ?? []).FirstOrDefault(x => x.Id == parts[3]);
            var place = pr.Places.FirstOrDefault(p => p.Thread.ToString(c) == parts[3]);
            var (head, said) = change is not null ? (string.Create(c, $"Changed after the review, line {change.Line}"), change.What + (change.Comment is null ? "" : "\n" + change.Comment))
                : (string.Create(c, $"Comment, line {place!.Line}"), place.Text);
            html.Append(c, $"<div class=\"card\"><p class=\"soft small\"><a href=\"review/{pr.Id}.html\">Pull request {pr.Id}</a> · {Page.E(f.File)}</p><div class=\"two\"><div><h3>{head}</h3><p>{ReviewPage.Text(said)}</p></div><div><h3>Finding, line {f.Line}</h3><p>{ReviewPage.Text(f.Message)}</p><p><strong>Fix:</strong> {ReviewPage.Text(f.Fix ?? "-")}</p></div></div>");
            Choice("judge", key, "yes", "partly", "no");
            html.Append("</div>\n");
        }

        html.Append(c, $"<h2>Entries of the project knowledge ({r.Entries.Count})</h2>\n<p class=\"soft\">Is it right, and does it hold beyond the place it came from?</p>\n");
        foreach (var entry in r.Entries)
        {
            html.Append("<div class=\"card\">").Append(ReviewPage.Source(entry, false));
            Choice("entry", entry.Id, "right", "wrong", "too local");
            html.Append("</div>\n");
        }

        return Page.Render("Entries and samples to check", html.ToString(), Script);

        void Choice(string kind, string key, params string[] values)
        {
            group++;
            html.Append("<fieldset>");
            foreach (var value in values)
            {
                html.Append(c, $"<label><input type=\"radio\" name=\"g{group}\" value=\"{value}\" data-kind=\"{kind}\" data-key=\"{Page.E(key)}\"{(marks.GetValueOrDefault((kind, key)) == value ? " checked" : "")}>{value}</label>");
            }

            html.Append("</fieldset>");
        }
    }
}
