using System.Globalization;
using System.Net;
using System.Text;

namespace Yade.Core.Review;

/// <summary>The review overview as one HTML page (change change-overview-by-category, decision 47): one matrix per rule
/// category with every rule as a column, the findings of a cell on click. No external resource, so the page works
/// offline and sends nothing anywhere; every text from a review is encoded.</summary>
internal static class ReviewOverviewPage
{
    public static string Render(ReviewOverview.Data data, IReadOnlyDictionary<string, OverviewRule> rules)
    {
        var html = new StringBuilder(64 * 1024);
        html.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'\">\n")
            .Append("<title>Review overview</title>\n<style>\n").Append(Style).Append("</style>\n</head>\n<body>\n");

        html.Append("<header><h1>Review overview</h1><p class=\"mono\">").Append(Text(data.Header["Review overview · ".Length..])).Append("</p></header>\n");
        Pills(html, data);
        Toolbar(html, data);
        foreach (var category in data.Categories)
        {
            Category(html, category, rules);
        }

        Legend(html);
        foreach (var row in data.Rows.Where(r => r.Findings.Count > 0))
        {
            Details(html, row);
        }

        return html.Append("<script>\n").Append(Script).Append("</script>\n</body>\n</html>\n").ToString();
    }

    private static void Pills(StringBuilder html, ReviewOverview.Data data)
    {
        html.Append("<p class=\"pills\">");
        Pill(html, data.Rows.Count(r => r.Group <= ReviewOverview.Group.Minor), "with findings", "bad");
        Pill(html, data.Rows.Count(r => r.Group == ReviewOverview.Group.Clean), "clean", "good");
        Pill(html, data.Rows.Count(r => r.Group == ReviewOverview.Group.NoRuleApplies), "no rule applies", "");
        Pill(html, data.Rows.Count(r => r.Group == ReviewOverview.Group.Error), "not run", "warn");
        Pill(html, data.Rows.Count(r => r.Group == ReviewOverview.Group.NotReviewed), "not reviewed", "");
        html.Append("</p>\n");
    }

    private static void Pill(StringBuilder html, int count, string text, string kind)
    {
        if (count > 0)
        {
            html.Append("<span class=\"pill ").Append(kind).Append("\">").Append(Number(count)).Append(' ').Append(text).Append("</span>");
        }
    }

    private static void Toolbar(StringBuilder html, ReviewOverview.Data data)
    {
        html.Append("<div class=\"tools\"><label><input type=\"checkbox\" id=\"minor\" checked> Minor findings</label>")
            .Append("<label><input type=\"checkbox\" id=\"full\"> Full matrix</label>");
        if (data.Categories.Count > 1)
        {
            html.Append("<nav aria-label=\"Categories\">");
            foreach (var category in data.Categories)
            {
                html.Append("<a href=\"#c-").Append(Text(category.Name)).Append("\">").Append(Text(category.Name))
                    .Append(" <b>").Append(Number(category.Rows.Sum(r => r.Findings.Count))).Append("</b></a>");
            }

            html.Append("</nav>");
        }

        html.Append("</div>\n");
    }

    private static void Category(StringBuilder html, ReviewOverview.CategoryData category, IReadOnlyDictionary<string, OverviewRule> rules)
    {
        html.Append("<section id=\"c-").Append(Text(category.Name)).Append("\"><h2>").Append(Text(category.Name)).Append("</h2><p class=\"sub\">")
            .Append(Text(ReviewOverview.Title(category)[(category.Name.Length + 3)..]));
        if (category.Prefix.Length > 0)
        {
            html.Append(" · rule ids start with <span class=\"mono\">").Append(Text(category.Prefix)).Append("</span>");
        }

        html.Append("</p>\n<div class=\"scroll").Append(category.RulesWithHit.Count == 0 ? " quiet" : "").Append("\" tabindex=\"0\" role=\"region\" aria-label=\"").Append(Text(category.Name)).Append("\"><table>\n<thead><tr>")
            .Append("<th scope=\"col\"><span class=\"sr\">Most severe finding</span></th><th scope=\"col\" class=\"pr\">PR</th><th scope=\"col\">Title</th><th scope=\"col\">Author</th>");
        var columnClass = category.Rules.ToDictionary(id => id, id => ColumnClass(category, id), StringComparer.Ordinal);
        foreach (var id in category.Rules)
        {
            html.Append("<th scope=\"col\" class=\"c mono").Append(columnClass[id]).Append("\" title=\"").Append(Text(id));
            if (rules.TryGetValue(id, out var rule))
            {
                html.Append(' ').Append(Text(rule.Title));
            }

            html.Append("\">").Append(Text(category.ShortIds[id] + ReviewOverview.Mark(rules, id))).Append("</th>");
        }

        html.Append("<th scope=\"col\">Findings</th><th scope=\"col\" class=\"n\">USD</th></tr></thead>\n<tbody>\n");
        foreach (var row in category.Rows)
        {
            BodyRow(html, category, row, columnClass);
        }

        html.Append("</tbody>\n<tfoot><tr><td></td><th scope=\"row\" class=\"pr\">Hits</th><td></td><td></td>");
        foreach (var id in category.Rules)
        {
            html.Append("<td class=\"c mono").Append(columnClass[id]).Append("\">").Append(ReviewOverview.Hit(category.Rows, id).Replace(" ", "", StringComparison.Ordinal)).Append("</td>");
        }

        var totals = ReviewOverview.Totals(category.Rows);
        html.Append("<td class=\"nw\">").Append(Text(totals[0])).Append("</td><td class=\"n mono\">").Append(Text(totals[1])).Append("</td></tr></tfoot>\n</table></div>\n");
        if (category.RulesWithHit.Count == 0)
        {
            html.Append("<p class=\"none\">No findings in this category.</p>\n");
        }

        html.Append("</section>\n");
    }

    /// <summary>Columns and rows are always in the page; classes hide them: <c>quiet</c> without a hit, <c>mo</c> with
    /// minor findings only.</summary>
    private static string ColumnClass(ReviewOverview.CategoryData category, string ruleId)
    {
        var findings = category.Rows.SelectMany(r => r.Cells[ruleId].Findings).ToList();
        return findings.Count == 0 ? " quiet" : findings.All(f => f.Severity == Severity.Minor) ? " mo" : "";
    }

    private static void BodyRow(StringBuilder html, ReviewOverview.CategoryData category, ReviewOverview.Row row, Dictionary<string, string> columnClass)
    {
        var rowClass = row.Findings.Count == 0 ? "quiet" : row.Group == ReviewOverview.Group.Minor ? "mo" : "";
        html.Append("<tr class=\"").Append(rowClass).Append("\"><td class=\"c\">");
        if (row.Findings.Count > 0)
        {
            Dot(html, row.Findings.Min(f => f.Severity), "big");
        }

        html.Append("</td><th scope=\"row\" class=\"pr mono\">");
        PullRequest(html, row);
        html.Append("</th><td class=\"title\">").Append(Text(row.Review?.Title ?? ""));
        if (row.IsNew)
        {
            html.Append("<span class=\"new\">new</span>");
        }

        html.Append("</td><td class=\"nw\">").Append(Text(row.Review?.Author ?? "")).Append("</td>");
        foreach (var id in category.Rules)
        {
            html.Append("<td class=\"c").Append(columnClass[id]).Append("\">");
            Cell(html, row, id);
            html.Append("</td>");
        }

        html.Append("<td class=\"nw\">");
        if (ReviewOverview.Outcome(row) is { } outcome)
        {
            html.Append("<span class=\"muted\">").Append(Text(outcome)).Append("</span>");
        }
        else
        {
            html.Append("<button data-pr=\"").Append(ReviewOverview.Id(row.Id)).Append("\" data-rules=\"").Append(Text(string.Join(' ', category.Rules))).Append("\">");
            foreach (var severity in row.Findings.GroupBy(f => f.Severity).OrderBy(g => g.Key))
            {
                html.Append("<span class=\"sev").Append(severity.Key == Severity.Minor ? " m" : "").Append("\">");
                Dot(html, severity.Key, "");
                html.Append(Number(severity.Count())).Append("</span>");
            }

            html.Append("</button>");
        }

        html.Append("</td><td class=\"n mono\">").Append(row.Review is null ? "" : ReviewOverview.Usd(row.CostUsd)).Append("</td></tr>\n");
    }

    private static void Cell(StringBuilder html, ReviewOverview.Row row, string ruleId)
    {
        var cell = row.Cells[ruleId];
        switch (cell.Kind)
        {
            case ReviewOverview.CellKind.NotInRun:
                return;
            case ReviewOverview.CellKind.NotApplicable:
                html.Append("<span class=\"muted\" title=\"no file for this rule\">–</span>");
                return;
            case ReviewOverview.CellKind.Checked:
                html.Append("<span class=\"ok\" title=\"nothing found\">✓</span>");
                return;
            case ReviewOverview.CellKind.Error:
                html.Append("<span class=\"err\" title=\"not run\">×</span>");
                return;
        }

        // With minor findings switched off the cell counts only the others.
        var severe = cell.Findings.Count(f => f.Severity != Severity.Minor);
        html.Append("<button class=\"").Append(severe == 0 ? "m" : "").Append("\" data-pr=\"").Append(ReviewOverview.Id(row.Id)).Append("\" data-rules=\"").Append(Text(ruleId)).Append("\">");
        Dot(html, cell.Worst ?? Severity.Minor, "");
        if (severe > 0 && severe < cell.Findings.Count)
        {
            html.Append("<span class=\"m\">").Append(Number(cell.Findings.Count)).Append("</span><span class=\"s\">").Append(Number(severe)).Append("</span>");
        }
        else
        {
            html.Append(Number(cell.Findings.Count));
        }

        // A new pull request is marked as a whole.
        if (cell.New > 0 && !row.IsNew)
        {
            html.Append("<span class=\"new\">+").Append(Number(cell.New)).Append("</span>");
        }

        html.Append("</button>");
    }

    private static void Details(StringBuilder html, ReviewOverview.Row row)
    {
        html.Append("<dialog id=\"pr-").Append(ReviewOverview.Id(row.Id)).Append("\" aria-labelledby=\"t-").Append(ReviewOverview.Id(row.Id)).Append("\">")
            .Append("<form method=\"dialog\"><button aria-label=\"Close\">✕</button></form><h2 id=\"t-").Append(ReviewOverview.Id(row.Id)).Append("\">");
        PullRequest(html, row);
        html.Append(' ').Append(Text(row.Review!.Title)).Append("</h2><p class=\"sub\">").Append(Text(row.Review.Author ?? "")).Append("</p>\n");
        foreach (var finding in row.Findings.OrderBy(f => f.Severity).ThenBy(f => f.RuleId, StringComparer.Ordinal).ThenBy(f => f.Number))
        {
            html.Append("<article data-rule=\"").Append(Text(finding.RuleId)).Append("\" class=\"").Append(finding.Severity == Severity.Minor ? "m" : "").Append("\"><h3>");
            Dot(html, finding.Severity, "");
            html.Append("<span class=\"sr\">").Append(Name(finding.Severity)).Append(" </span>");
            var title = Text(finding.RuleId + " " + finding.RuleTitle);
            if (Web(finding.RuleUrl) is { } url)
            {
                html.Append("<a href=\"").Append(Text(url)).Append("\" target=\"_blank\" rel=\"noopener noreferrer\">").Append(title).Append("</a>");
            }
            else
            {
                html.Append(title);
            }

            html.Append("<span class=\"tag\">").Append(Text(finding.Level)).Append("</span></h3>");
            if (finding.File is not null)
            {
                html.Append("<p class=\"mono sub\">").Append(Text(finding.File + (finding.Line is { } line ? ":" + Number(line) : ""))).Append("</p>");
            }

            if (finding.Code is { Length: > 0 } code)
            {
                html.Append("<p class=\"mono\">").Append(Text(code)).Append("</p>");
            }

            html.Append("<p>").Append(Text(finding.Message)).Append("</p>");
            if (!string.IsNullOrWhiteSpace(finding.Fix))
            {
                html.Append("<p><b>Fix:</b> ").Append(Text(finding.Fix)).Append("</p>");
            }

            html.Append("<p class=\"sub\">finding ").Append(Number(finding.Number)).Append("</p></article>\n");
        }

        html.Append("</dialog>\n");
    }

    private static void PullRequest(StringBuilder html, ReviewOverview.Row row)
    {
        var id = ReviewOverview.Id(row.Id);
        if (row.Review is { } review && Web(review.RepositoryUrl) is { } repository)
        {
            html.Append("<a href=\"").Append(Text(repository.TrimEnd('/') + "/pullrequest/" + id)).Append("\" target=\"_blank\" rel=\"noopener noreferrer\">#").Append(id).Append("</a>");
        }
        else
        {
            html.Append('#').Append(id);
        }
    }

    private static void Legend(StringBuilder html)
    {
        html.Append("<footer><span>");
        Dot(html, Severity.Critical, "");
        html.Append("critical</span><span>");
        Dot(html, Severity.Major, "");
        html.Append("major</span><span>");
        Dot(html, Severity.Minor, "");
        html.Append("minor</span><span><span class=\"ok\">✓</span> nothing found</span><span><span class=\"muted\">–</span> no file for the rule</span>")
            .Append("<span><span class=\"err\">×</span> not run</span><span>ᵒ rule in observe, posted only with approval</span>")
            .Append("<span><b>Hits</b> pull requests with a finding / pull requests checked</span><span><span class=\"new\">new</span> since the last overview</span></footer>\n");
    }

    private static void Dot(StringBuilder html, Severity severity, string size) =>
        html.Append("<span class=\"dot ").Append(Name(severity)).Append(' ').Append(size).Append("\" title=\"").Append(Name(severity)).Append("\"></span>");

    private static string Name(Severity severity) => severity switch
    {
        Severity.Critical => "critical",
        Severity.Major => "major",
        _ => "minor",
    };

    private static string? Web(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) ? url : null;

    private static string Text(string text) => WebUtility.HtmlEncode(text);

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

    private const string Style = """
        :root{color-scheme:light dark;--bg:#f6f7f9;--card:#fff;--head:#f9fafb;--line:#e4e7ec;--text:#101828;--soft:#475467;--muted:#667085;--link:#175cd3;--ok:#15803d;--err:#b42318;--newbg:#eff8ff;--hover:#eef2f6}
        @media (prefers-color-scheme:dark){:root{--bg:#0f1318;--card:#171c23;--head:#1d232b;--line:#2c343e;--text:#eef1f5;--soft:#b6bfca;--muted:#98a2b3;--link:#84b6ff;--ok:#5fcf85;--err:#ff8d80;--newbg:#1b3150;--hover:#252d37}}
        *{box-sizing:border-box}
        body{margin:0;padding:32px 40px;background:var(--bg);color:var(--text);font:14px/1.45 "Segoe UI",system-ui,sans-serif}
        h1{margin:0;font-size:26px}h2{margin:0;font-size:18px}h3{margin:0 0 4px;font-size:14px}
        a{color:var(--link);text-decoration:none}a:hover{text-decoration:underline}
        .mono{font-family:Consolas,ui-monospace,monospace}
        .sr{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%)}
        header p{margin:6px 0 0;color:var(--soft);font-size:13px}
        .pills{display:flex;flex-wrap:wrap;gap:8px;margin:18px 0}
        .pill{border-radius:999px;padding:5px 13px;font-weight:600;background:var(--hover);color:var(--soft)}
        .pill.bad{background:#fef3f2;color:#b42318}.pill.good{background:#ecfdf3;color:#067647}.pill.warn{background:#fffaeb;color:#93370d}
        .tools{display:flex;flex-wrap:wrap;align-items:center;gap:8px 20px}
        .tools label{display:inline-flex;align-items:center;gap:6px;cursor:pointer}
        nav{display:flex;flex-wrap:wrap;gap:6px 16px}
        section{margin-top:26px}
        .sub{margin:2px 0 10px;color:var(--muted);font-size:13px}
        .scroll{overflow-x:auto;border:1px solid var(--line);border-radius:10px;background:var(--card)}
        table{border-collapse:separate;border-spacing:0;width:100%}
        th,td{padding:8px 9px;border-bottom:1px solid var(--line);text-align:left;background:var(--card)}
        thead th{background:var(--head);font-size:12px;font-weight:600;color:var(--soft);white-space:nowrap}
        tfoot th,tfoot td{background:var(--head);border-bottom:0;font-weight:600;white-space:nowrap}
        tbody tr:last-child th,tbody tr:last-child td{border-bottom:1px solid var(--line)}
        .pr{position:sticky;left:0;z-index:1;font-weight:600}
        .c{text-align:center;white-space:nowrap;padding-left:4px;padding-right:4px}tfoot .c{font-size:12px}.n{text-align:right}.nw{white-space:nowrap}
        .title{min-width:200px;max-width:320px}
        .muted{color:var(--muted)}.ok{color:var(--ok)}.err{color:var(--err);font-weight:700}
        .dot{display:inline-block;width:10px;height:10px;border-radius:50%;margin-right:5px;vertical-align:-1px}
        .dot.big{width:14px;height:14px;margin:0;vertical-align:-2px}
        .critical{background:#d92d20}.major{background:#eab308}.minor{background:#98a2b3}
        .new{display:inline-block;margin-left:5px;padding:0 5px;border-radius:4px;background:var(--newbg);color:var(--link);font-size:11px;font-weight:600}
        .sev+.sev{margin-left:8px}.s{display:none}
        td button{border:0;border-radius:6px;padding:3px 4px;background:none;color:inherit;font:inherit;cursor:pointer}
        td button:hover{background:var(--hover)}
        :focus-visible{outline:2px solid var(--link);outline-offset:1px}
        footer{display:flex;flex-wrap:wrap;gap:6px 20px;margin-top:22px;color:var(--soft);font-size:13px}
        body:not(.full) .quiet{display:none}
        body.full .none{display:none}
        body.severe .mo,body.severe .m{display:none}
        body.severe .s{display:inline}
        body.severe.full tr.mo{display:table-row}
        body.severe.full .mo:not(tr){display:table-cell}
        dialog{width:min(720px,calc(100vw - 32px));max-height:86vh;overflow:auto;border:1px solid var(--line);border-radius:12px;padding:22px 24px;background:var(--card);color:var(--text)}
        dialog::backdrop{background:rgb(16 24 40/.45)}
        dialog form{float:right;margin:0}
        dialog form button{border:0;background:none;color:var(--muted);font-size:18px;cursor:pointer;padding:2px 6px}
        article{border-top:1px solid var(--line);padding:12px 0 2px}
        article p{margin:0 0 6px;overflow-wrap:anywhere}
        .tag{margin-left:8px;color:var(--muted);font-size:12px;font-weight:400}
        @media print{body{padding:0;background:#fff}.tools{display:none}.scroll{overflow:visible}}

        """;

    private const string Script = """
        const toggle = (id, name, on) => {
          const box = document.getElementById(id);
          const apply = () => document.body.classList.toggle(name, box.checked === on);
          box.addEventListener('change', apply);
          apply();
        };
        toggle('minor', 'severe', false);
        toggle('full', 'full', true);
        document.addEventListener('click', event => {
          const button = event.target.closest('button[data-pr]');
          if (button) {
            const dialog = document.getElementById('pr-' + button.dataset.pr);
            const rules = button.dataset.rules.split(' ');
            for (const article of dialog.querySelectorAll('article')) article.hidden = !rules.includes(article.dataset.rule);
            dialog.showModal();
            dialog.scrollTop = 0;
          } else if (event.target.matches('dialog')) {
            event.target.close();
          }
        });

        """;
}
