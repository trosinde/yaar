using System.Globalization;
using System.Text;
using Yaar.Core;
using Yaar.Core.Docs;
using Yaar.Core.Review;
using Yaar.Core.Stats;

namespace Yaar.Application;

/// <summary>A period of a report; <see cref="Contains"/> includes both days.</summary>
public sealed record ReportPeriod(DateOnly From, DateOnly To)
{
    public static ReportPeriod LastDays(int days, DateOnly today) => new(today.AddDays(-days), today);

    public bool Contains(DateTimeOffset at)
    {
        var day = DateOnly.FromDateTime(at.UtcDateTime);
        return day >= From && day <= To;
    }

    public DateTimeOffset Start => new(From.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    public override string ToString() => From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " – " + To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

/// <summary>A pull request of a report: open, or completed with its close date and reviewers.</summary>
public sealed record ReportPullRequest(PullRequestInfo PullRequest, bool Completed, DateTimeOffset At, IReadOnlyList<PullRequestVote> Reviewers);

/// <summary>Which rules the quality report counts (change fix-quality-report-rule-scope).</summary>
public enum QualityScope
{
    /// <summary>Only released rules: what the pipeline gate would say.</summary>
    Released,

    /// <summary>Released and observe rules: where the project stands before rules are released.</summary>
    ReleasedAndObserve,
}

/// <summary>What a quality report would review: pull requests of the period, those not covered by the rules in scope
/// at their current commit, and the model calls for them.</summary>
/// <param name="Scope">The rules the report counts.</param>
/// <param name="HasReleased">The project has an enabled released rule; without one the default scope takes observe too.</param>
/// <param name="RulesInScope">Enabled rules of the scope; empty means nothing is reviewed and no number is shown.</param>
/// <param name="Older">Pull requests with a saved review at an older commit only.</param>
public sealed record QualityPlan(ReportPeriod Period, IReadOnlyList<ReportPullRequest> PullRequests, IReadOnlyList<ReportPullRequest> New, int Calls, decimal? EstimatedUsd,
    QualityScope Scope = QualityScope.Released, bool HasReleased = true, IReadOnlyList<string>? RulesInScope = null, IReadOnlyList<int>? Older = null)
{
    /// <summary>No enabled rule in the scope: nothing to review, nothing to count.</summary>
    public bool NoRuleInScope => RulesInScope is { Count: 0 };

    /// <summary>Pull requests covered by the rules in scope at their current commit.</summary>
    public int Covered => PullRequests.Count - New.Count;

    public int OlderCount => Older?.Count ?? 0;

    /// <summary>"released" or "released and observe".</summary>
    public string ScopeText => Scope == QualityScope.Released ? "released" : "released and observe";
}

public sealed record MonthRow(string Month, int Critical, int Major, int Minor, int Clean, bool Partial)
{
    public int Total => Critical + Major + Minor + Clean;

    public double SevereShare => Total == 0 ? 0 : (double)(Critical + Major) / Total;
}

public sealed record CountRow(string Name, int Count, int PullRequests = 0);

public sealed record QualityRuleRow(string RuleId, string Title, string Level, Severity Severity, int PrsWithFinding, int PrsApplicable, double? Confirmed, decimal CostUsd)
{
    /// <summary>"▼ 31 → 12 %" against the period before; null without a comparison (change add-report-period-compare).</summary>
    public string? Trend { get; init; }

    /// <summary>Findings of the rule in earlier commits and how many were gone at the merge; null without history.</summary>
    public FixedCount? Fixed { get; init; }

    /// <summary>The rule is in observe: its findings are never posted (change fix-quality-report-rule-scope).</summary>
    public bool Observe { get; init; }

    /// <summary>"DEMO-003 · observe" for an observe rule.</summary>
    public string Label => Observe ? RuleId + " · observe" : RuleId;
}

/// <summary>Findings seen in an earlier commit of a pull request and how many of them were gone at the merge.</summary>
public sealed record FixedCount(int Earlier, int Gone)
{
    public double? Share => Earlier == 0 ? null : (double)Gone / Earlier;

    public override string ToString() => Share is { } share
        ? string.Create(CultureInfo.InvariantCulture, $"{share:P0} ({Gone} of {Earlier})")
        : "–";
}

/// <summary>"Fixed before merge" (change add-report-fixed-before-merge): over the completed pull requests that were
/// reviewed at an earlier commit too, the findings of the earlier reviews and how many were gone at the merge.</summary>
public sealed record FixedBeforeMerge(int PullRequests, FixedCount Total, IReadOnlyDictionary<string, FixedCount> Rules)
{
    public static FixedBeforeMerge None { get; } = new(0, new FixedCount(0, 0), new Dictionary<string, FixedCount>(StringComparer.Ordinal));
}

public sealed record NotablePullRequest(int PullRequest, string Title, bool Completed, int Critical, int Major)
{
    /// <summary>Some of its critical or major findings come from observe rules.</summary>
    public bool Observe { get; init; }

    /// <summary>"observe" when some of its critical or major findings come from observe rules.</summary>
    public string Mark => Observe ? "observe" : "";
}

/// <summary>The quality report (design board "Quality report"): findings of the rules in scope (released, or released and
/// observe), no comments, no gate.</summary>
public sealed record QualityReport(
    string Project, ReportPeriod Period, int PullRequests, int Reviewed, int Critical, int Major, int Minor, int WithSevere,
    decimal CostUsd, int NotDone, IReadOnlyList<MonthRow> Months, IReadOnlyList<CountRow> Levels, IReadOnlyList<CountRow> Hotspots,
    IReadOnlyList<QualityRuleRow> Rules, IReadOnlyList<NotablePullRequest> Notable)
{
    public double SevereShare => Reviewed == 0 ? 0 : (double)WithSevere / Reviewed;

    /// <summary>The rules counted (change fix-quality-report-rule-scope).</summary>
    public QualityScope Scope { get; init; } = QualityScope.Released;

    /// <summary>No enabled rule in the scope: no number is shown.</summary>
    public bool NoRuleInScope { get; init; }

    /// <summary>Findings of observe rules among <see cref="Critical"/>, <see cref="Major"/> and <see cref="Minor"/>.</summary>
    public int ObserveFindings { get; init; }

    /// <summary>Pull requests with a saved review at an older commit only, left out of the numbers.</summary>
    public int OlderCommit { get; init; }

    /// <summary>"released" or "released and observe".</summary>
    public string ScopeText => Scope == QualityScope.Released ? "released" : "released and observe";

    /// <summary>Why an empty section is empty.</summary>
    public string EmptyText => NoRuleInScope ? "No rule in scope" : "No finding of the rules in scope in this period";

    /// <summary>Calls of the reviewed pull requests without a price; <see cref="CostUsd"/> is the priced part.</summary>
    public int CostUnpriced { get; init; }

    /// <summary>"4.21 USD" or "4.21 USD + 3 calls without price".</summary>
    public string CostText => Yaar.Core.Stats.CostText.Of(CostUsd, CostUnpriced);

    public double FindingsPerPullRequest => Reviewed == 0 ? 0 : (double)(Critical + Major + Minor) / Reviewed;

    /// <summary>Findings and pull requests per team of <c>reporting.teams</c>, files of no team as "no team"; empty
    /// without teams (change add-report-grouping).</summary>
    public IReadOnlyList<CountRow> Teams { get; init; } = [];

    /// <summary>Findings gone before the merge; <see cref="FixedBeforeMerge.None"/> when no pull request has an earlier review.</summary>
    public FixedBeforeMerge Fixed { get; init; } = FixedBeforeMerge.None;

    /// <summary>"74 % · 52 PRs with an earlier review", or why there is no number.</summary>
    public string FixedText => Fixed.Total.Share is { } share
        ? string.Create(CultureInfo.InvariantCulture, $"{share:P0} · {Fixed.Total.Gone} of {Fixed.Total.Earlier} findings · {Fixed.PullRequests} PRs with an earlier review")
        : "no completed PR was reviewed at an earlier commit";

    /// <summary>The report as Markdown for export.</summary>
    public string ToMarkdown()
    {
        var c = CultureInfo.InvariantCulture;
        var md = new StringBuilder();
        md.Append(c, $"# Quality report · {Project}\n\n{Period} · {PullRequests} pull requests · {Reviewed} reviewed · {ScopeText} rules{(ObserveFindings > 0 ? $" · {ObserveFindings} findings from observe rules" : "")}{(NoRuleInScope ? " · no rule in scope" : "")}\n\n");
        md.Append(c, $"| PRs with critical or major | Findings per reviewed PR | Fixed before merge | Cost |\n|---|---|---|---|\n| {SevereShare:P0} | {FindingsPerPullRequest:0.0} (critical {Critical} · major {Major} · minor {Minor}) | {FixedText} | {CostText}{(NotDone > 0 ? $" · {NotDone} runs not done" : "")} |\n\n");
        md.Append("## Pull requests per month by worst finding\n\n| Month | critical | major | minor | clean | critical or major |\n|---|---|---|---|---|---|\n");
        foreach (var m in Months)
        {
            md.Append(c, $"| {m.Month}{(m.Partial ? "*" : "")} | {m.Critical} | {m.Major} | {m.Minor} | {m.Clean} | {m.SevereShare:P0} |\n");
        }

        md.Append("\n## Findings by level\n\n");
        foreach (var l in Levels)
        {
            md.Append(c, $"- {l.Name}: {l.Count}\n");
        }

        md.Append("\n## Hotspots by path\n\n");
        foreach (var h in Hotspots)
        {
            md.Append(c, $"- `{h.Name}`: {h.Count} findings in {h.PullRequests} PRs\n");
        }

        if (Teams.Count > 0)
        {
            md.Append("\n## By team\n\n");
            foreach (var t in Teams)
            {
                md.Append(c, $"- {t.Name}: {t.Count} findings in {t.PullRequests} PRs\n");
            }
        }

        md.Append("\n## By rule\n\n| Rule | Title | Level | PRs with finding | Confirmed | Fixed before merge | USD |\n|---|---|---|---|---|---|---|\n");
        foreach (var r in Rules)
        {
            md.Append(c, $"| {r.Label} | {r.Title} | {r.Level} · {GymClassifyName(r.Severity)} | {r.PrsWithFinding} / {r.PrsApplicable} | {(r.Confirmed is { } p ? p.ToString("P0", c) : "–")} | {r.Fixed?.ToString() ?? "–"} | {r.CostUsd:0.00} |\n");
        }

        md.Append("\n## Most notable pull requests\n\n| PR | Title | State | critical | major |\n|---|---|---|---|---|\n");
        foreach (var n in Notable)
        {
            md.Append(c, $"| #{n.PullRequest} | {n.Title}{(n.Observe ? " (observe)" : "")} | {(n.Completed ? "merged" : "open")} | {n.Critical} | {n.Major} |\n");
        }

        return md.ToString();
    }

    /// <summary>The report as one HTML page for the browser and for printing to PDF (change polish-reporting).</summary>
    public string ToHtml()
    {
        var c = CultureInfo.InvariantCulture;
        // Only the characters HTML needs; "·" and "–" stay readable (WebUtility.HtmlEncode writes them as entities).
        static string E(string text) => text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal);
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><title>").Append(E("Quality report · " + Project)).Append("</title>\n")
            .Append("<style>body{font-family:Inter,Segoe UI,sans-serif;margin:32px;color:#1d2024}h1{font-size:22px}h2{font-size:16px;margin-top:24px}")
            .Append("table{border-collapse:collapse;margin:8px 0}th,td{border:1px solid #c9ccd1;padding:4px 8px;text-align:left;font-size:13px}")
            .Append("th{background:#eef0f2}.note{color:#5b6068;font-size:13px}code{font-family:JetBrains Mono,Consolas,monospace}</style></head><body>\n");
        html.Append(c, $"<h1>{E("Quality report · " + Project)}</h1>\n<p class=\"note\">{E(Period.ToString())} · {PullRequests} pull requests · {Reviewed} reviewed · {ScopeText} rules{(NoRuleInScope ? " · no rule in scope" : "")}</p>\n");
        html.Append("<table><tr><th>PRs with critical or major</th><th>Findings per reviewed PR</th><th>Fixed before merge</th><th>Cost</th></tr>")
            .Append(c, $"<tr><td>{SevereShare:P0}</td><td>{FindingsPerPullRequest:0.0} (critical {Critical} · major {Major} · minor {Minor})</td><td>{E(FixedText)}</td><td>{E(CostText)}</td></tr></table>\n");
        html.Append("<h2>Pull requests per month by worst finding</h2><table><tr><th>Month</th><th>critical</th><th>major</th><th>minor</th><th>clean</th><th>critical or major</th></tr>");
        foreach (var m in Months)
        {
            html.Append(c, $"<tr><td>{E(m.Month)}{(m.Partial ? "*" : "")}</td><td>{m.Critical}</td><td>{m.Major}</td><td>{m.Minor}</td><td>{m.Clean}</td><td>{m.SevereShare:P0}</td></tr>");
        }

        html.Append("</table>\n<h2>Findings by level</h2><table>");
        foreach (var l in Levels)
        {
            html.Append(c, $"<tr><td>{E(l.Name)}</td><td>{l.Count}</td></tr>");
        }

        html.Append("</table>\n<h2>Hotspots by path</h2><table>");
        foreach (var h in Hotspots)
        {
            html.Append(c, $"<tr><td><code>{E(h.Name)}</code></td><td>{h.Count} findings in {h.PullRequests} PRs</td></tr>");
        }

        html.Append("</table>\n<h2>By rule</h2><table><tr><th>Rule</th><th>Title</th><th>Level</th><th>PRs with finding</th><th>Confirmed</th><th>Fixed before merge</th><th>USD</th></tr>");
        foreach (var r in Rules)
        {
            html.Append(c, $"<tr><td>{E(r.RuleId)}</td><td>{E(r.Title)}</td><td>{E(r.Level)} · {GymClassifyName(r.Severity)}</td><td>{r.PrsWithFinding} / {r.PrsApplicable}</td><td>{(r.Confirmed is { } p ? p.ToString("P0", c) : "–")}</td><td>{E(r.Fixed?.ToString() ?? "–")}</td><td>{r.CostUsd:0.00}</td></tr>");
        }

        html.Append("</table>\n<h2>Most notable pull requests</h2><table><tr><th>PR</th><th>Title</th><th>State</th><th>critical</th><th>major</th></tr>");
        foreach (var n in Notable)
        {
            html.Append(c, $"<tr><td>#{n.PullRequest}</td><td>{E(n.Title)}</td><td>{(n.Completed ? "merged" : "open")}</td><td>{n.Critical}</td><td>{n.Major}</td></tr>");
        }

        html.Append("</table>\n<p class=\"note\">YAAR · a report only: no comments, no gate.</p>\n</body></html>\n");
        return html.ToString();
    }

    private static string GymClassifyName(Severity severity) => severity.ToString().ToLowerInvariant();
}

/// <summary>Share of applicable pull requests with a finding of a rule, before and in the period.</summary>
public sealed record RuleTrend(string RuleId, double? Before, double? Now)
{
    /// <summary>"▼ 31 → 12 %", "▲ 8 → 19 %", "= 10 %", "new" or "–".</summary>
    public override string ToString()
    {
        var c = CultureInfo.InvariantCulture;
        if (Now is not { } now)
        {
            return "–";
        }

        if (Before is not { } before)
        {
            return "new";
        }

        var (b, n) = ((int)Math.Round(before * 100), (int)Math.Round(now * 100));
        return b == n ? string.Create(c, $"= {n} %") : string.Create(c, $"{(n < b ? "▼" : "▲")} {b} → {n} %");
    }
}

/// <summary>A commit of the rule repository that changed a rule (marker of the monthly chart).</summary>
public sealed record RuleChange(DateOnly Day, string RuleId, string Subject);

/// <summary>The quality report against the period before (change add-report-period-compare).</summary>
public sealed record QualityComparison(QualityReport Before, IReadOnlyList<RuleTrend> Trends, IReadOnlyList<RuleChange> Changes)
{
    /// <summary>Change of the share of pull requests with critical or major, in percentage points.</summary>
    public static int Points(QualityReport now, QualityReport before)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(before);
        return (int)Math.Round((now.SevereShare - before.SevereShare) * 100);
    }

    /// <summary>"▼ 9 pts since 2026-09-01 – 2026-11-30", or "no reviewed PR before" when the period before has none.</summary>
    public string SevereText(QualityReport now)
    {
        ArgumentNullException.ThrowIfNull(now);
        if (Before.Reviewed == 0)
        {
            return "no reviewed PR in " + Before.Period;
        }

        var points = Points(now, Before);
        return string.Create(CultureInfo.InvariantCulture, $"{(points < 0 ? "▼" : points > 0 ? "▲" : "=")} {Math.Abs(points)} pts against {Before.Period}");
    }

    public string? TrendOf(string ruleId) => Trends.FirstOrDefault(t => t.RuleId == ruleId)?.ToString();

    /// <summary>The comparison as Markdown, appended to the export of the report.</summary>
    public string ToMarkdown(QualityReport now)
    {
        ArgumentNullException.ThrowIfNull(now);
        var c = CultureInfo.InvariantCulture;
        var md = new StringBuilder();
        md.Append(c, $"\n## Compared with {Before.Period}\n\n| | {Before.Period} | {now.Period} |\n|---|---|---|\n");
        md.Append(c, $"| PRs with critical or major | {Before.SevereShare:P0} | {now.SevereShare:P0} ({SevereText(now)}) |\n");
        md.Append(c, $"| Findings per reviewed PR | {Before.FindingsPerPullRequest:0.0} | {now.FindingsPerPullRequest:0.0} |\n");
        md.Append(c, $"| Reviewed pull requests | {Before.Reviewed} | {now.Reviewed} |\n\n");
        md.Append("| Rule | Trend |\n|---|---|\n");
        foreach (var t in Trends)
        {
            md.Append(c, $"| {t.RuleId} | {t} |\n");
        }

        if (Changes.Count > 0)
        {
            md.Append("\n## Rule changes in the period\n\n");
            foreach (var change in Changes)
            {
                md.Append(c, $"- {change.Day:yyyy-MM-dd} {change.RuleId}: {change.Subject}\n");
            }
        }

        return md.ToString();
    }
}

/// <summary>The two numbers on To do (change add-todo-report-tiles): the share of reviewed pull requests with critical or
/// major findings of released rules in the last 8 weeks and in the 8 weeks before, and what reviews cost today.</summary>
public sealed record ReviewPulse(double? Severe, double? SevereBefore, int Reviewed, decimal TodayUsd, int TodayCalls, int TodayUnpriced = 0)
{
    /// <summary>"23 %", or "–" without a reviewed pull request.</summary>
    public string SevereText => Severe is { } s ? s.ToString("P0", CultureInfo.InvariantCulture) : "–";

    /// <summary>"▼ 8 pts against the 8 weeks before · 31 PRs", "31 PRs", or "no reviewed PR in the last 8 weeks".</summary>
    public string SevereNote
    {
        get
        {
            var c = CultureInfo.InvariantCulture;
            if (Severe is not { } now)
            {
                return "no reviewed PR in the last 8 weeks";
            }

            var prs = string.Create(c, $"{Reviewed} PRs");
            if (SevereBefore is not { } before)
            {
                return prs;
            }

            var points = (int)Math.Round((now - before) * 100);
            return string.Create(c, $"{(points < 0 ? "▼" : points > 0 ? "▲" : "=")} {Math.Abs(points)} pts against the 8 weeks before · {prs}");
        }
    }

    public string TodayText => CostText.Of(TodayUsd, TodayUnpriced);

    public string TodayNote => TodayCalls == 1 ? "1 model call in reviews" : string.Create(CultureInfo.InvariantCulture, $"{TodayCalls} model calls in reviews");
}

/// <summary>Counts of the comment threads YAAR posted for a rule.</summary>
public sealed record ThreadCounts(int Fixed, int WontFix, int Active, int Other)
{
    public override string ToString() => string.Join(" · ", new[]
    {
        Fixed > 0 ? Fixed.ToString(CultureInfo.InvariantCulture) + " fixed" : null,
        WontFix > 0 ? WontFix.ToString(CultureInfo.InvariantCulture) + " won't fix" : null,
        Active > 0 ? Active.ToString(CultureInfo.InvariantCulture) + " active" : null,
        Other > 0 ? Other.ToString(CultureInfo.InvariantCulture) + " closed" : null,
    }.OfType<string>());
}

/// <summary>One point of the readiness checklist observe → released.</summary>
public sealed record ReadinessCheck(bool Met, string Text);

/// <summary>One rule in "Rule effectiveness".</summary>
public sealed record EffectivenessRow(
    string RuleId, string Title, RuleStatus Status, int Reviews, int Applicable, int Findings, int Posted, int Wrong, int Skipped,
    decimal CostUsd, string? Mark, IReadOnlyList<ReadinessCheck> Readiness, ThreadCounts? Threads)
{
    /// <summary>Posted of posted + wrong; null without a decision.</summary>
    public double? Precision => Posted + Wrong == 0 ? null : (double)Posted / (Posted + Wrong);

    public bool Ready => Status == RuleStatus.Observe && Readiness.Count > 0 && Readiness.Take(2).All(r => r.Met);

    /// <summary>What "ready for released" needs for this rule; null for a released one.</summary>
    public ReleaseThreshold? Threshold { get; init; }

    /// <summary>"ready for released · checked on 12 pull requests · precision 92 %", or how far an observe rule is; empty for
    /// a released one (change show-ready-for-released).</summary>
    public string ReadinessText
    {
        get
        {
            if (Threshold is not { } needed)
            {
                return "";
            }

            var c = CultureInfo.InvariantCulture;
            var pullRequests = string.Create(c, $"checked on {Applicable} {(Applicable == 1 ? "pull request" : "pull requests")}");
            return Ready
                ? string.Create(c, $"ready for released · {pullRequests} · precision {Precision:P0}")
                : string.Create(c, $"not ready for released yet · {pullRequests} ({needed.MinPullRequests} needed) · {(Precision is { } p ? "precision " + p.ToString("P0", c) : "no decision yet")} ({needed.MinPrecision:P0} needed)");
        }
    }
}

/// <summary>"Rule effectiveness" (design board): from the reviews and decisions on this computer and, when loaded, the
/// states of the posted comment threads.</summary>
/// <param name="Shared">The decisions of the team count, not only those on this computer (change add-shared-triage).</param>
public sealed record EffectivenessReport(string Project, DateTimeOffset? Since, int Reviews, IReadOnlyList<EffectivenessRow> Rules, int MinReviews, bool Shared = false)
{
    /// <summary>The report as Markdown (change add-report-cli).</summary>
    public string ToMarkdown()
    {
        var c = CultureInfo.InvariantCulture;
        var md = new StringBuilder();
        md.Append(c, $"# Rule effectiveness · {Project}\n\n{(Since is { } since ? "since " + since.ToString("yyyy-MM-dd", c) : "all saved reviews")} · {Reviews} reviews · decisions {(Shared ? "of the team" : "of this computer")}\n\n");
        md.Append("| Rule | Status | Reviews | Applicable | Findings | Posted | Wrong | Skipped | Precision | Threads | USD | Mark |\n|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var r in Rules)
        {
            md.Append(c, $"| {r.RuleId} | {r.Status.ToString().ToLowerInvariant()} | {r.Reviews} | {r.Applicable} | {r.Findings} | {r.Posted} | {r.Wrong} | {r.Skipped} | {(r.Precision is { } p ? p.ToString("P0", c) : "–")} | {(r.Threads?.ToString() is { Length: > 0 } t ? t : "–")} | {r.CostUsd:0.00} | {r.Mark ?? ""} |\n");
        }

        foreach (var r in Rules.Where(r => r.Status == RuleStatus.Observe && r.Readiness.Count > 0))
        {
            md.Append(c, $"\n## {r.RuleId} · {r.ReadinessText}\n\n");
            foreach (var check in r.Readiness)
            {
                md.Append(c, $"- [{(check.Met ? "x" : " ")}] {check.Text}\n");
            }
        }

        return md.ToString();
    }
}

public sealed record CoverageRow(int PullRequest, string Title, string RuleId, Severity Severity, string Path)
{
    /// <summary>Team of the finding's file from <c>reporting.teams</c>; null without teams or outside every team.</summary>
    public string? Team { get; init; }
}

public sealed record CoverageMonth(string Month, int WithReview, int YaarOnly, bool Partial);

/// <summary>"Review coverage" (design board): completed pull requests with and without a review by the reviewer
/// group, and what YAAR found where nobody of the group looked. Grouped by path, no ranking of persons.</summary>
public sealed record CoverageReport(
    string Project, ReportPeriod Period, string? Group, int Completed, int ReviewedByYaar, int WithGroupReview,
    IReadOnlyList<CoverageRow> WithoutReview, IReadOnlyList<CoverageMonth> Months)
{
    public double GroupShare => Completed == 0 ? 0 : (double)WithGroupReview / Completed;

    /// <summary>Severe findings without a review of the group per team; empty without teams (change add-report-grouping).</summary>
    public IReadOnlyList<CountRow> Teams { get; init; } = [];

    /// <summary>Reviewer groups that voted on the completed pull requests, to choose from.</summary>
    public IReadOnlyList<string> Groups { get; init; } = [];

    public int WithoutReviewPullRequests => WithoutReview.Select(r => r.PullRequest).Distinct().Count();

    /// <summary>The report as Markdown (change add-report-cli).</summary>
    public string ToMarkdown()
    {
        var c = CultureInfo.InvariantCulture;
        var md = new StringBuilder();
        md.Append(c, $"# Review coverage · {Project}\n\n{Period} · reviewer group: {Group ?? "anyone but the author"}\n\n");
        md.Append(c, $"| Completed pull requests | Reviewed by YAAR | With a review of the group | Without, YAAR found critical or major |\n|---|---|---|---|\n| {Completed} | {ReviewedByYaar} | {GroupShare:P0} ({WithGroupReview}) | {WithoutReviewPullRequests} |\n\n");
        md.Append("## Per month\n\n| Month | with a review of the group | YAAR only |\n|---|---|---|\n");
        foreach (var m in Months)
        {
            md.Append(c, $"| {m.Month}{(m.Partial ? "*" : "")} | {m.WithReview} | {m.YaarOnly} |\n");
        }

        md.Append("\n## Merged without a review of the group, YAAR found critical or major\n\n| PR | Title | Rule | Severity | Path |\n|---|---|---|---|---|\n");
        foreach (var r in WithoutReview)
        {
            md.Append(c, $"| #{r.PullRequest} | {r.Title} | {r.RuleId} | {r.Severity.ToString().ToLowerInvariant()} | `{r.Path}` |\n");
        }

        return md.ToString();
    }
}

/// <summary>The three reports of the manager's "Reporting" area (change add-manager-reporting). Logic only here; the
/// manager shows the results.</summary>
public sealed class ReportingService(YaarEnvironment environment)
{
    private static readonly string[] LevelIds = ["L1", "L2", "L3", "L4"];

    /// <summary>Pull requests of the period (open ones by creation, completed ones by close date) and which of them are not
    /// covered by the rules of <paramref name="scope"/> at their current commit (change fix-quality-report-rule-scope).
    /// Without a scope: released, or released and observe when the project has no released rule.</summary>
    public QualityPlan PlanQuality(Project project, ReportPeriod period, bool includeOpen, QualityScope? scope = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(period);
        using var workflow = new ReviewWorkflow(environment, project);
        var list = PullRequests(workflow, period, includeOpen);
        var enabled = RuleLoader.Load(project.Rules).Rules.Where(r => r.Enabled).ToList();
        var hasReleased = enabled.Any(r => r.Status == RuleStatus.Released);
        var chosen = scope ?? (hasReleased ? QualityScope.Released : QualityScope.ReleasedAndObserve);
        List<string> inScope = [.. enabled.Where(r => InScope(r.Status, chosen)).Select(r => r.Id).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        var saved = workflow.SavedReviews().ToDictionary(s => s.Review.PullRequest, s => s.Review);
        List<int> older = [.. list.Where(p => saved.TryGetValue(p.PullRequest.Id, out var r) && !SameCommit(r, p)).Select(p => p.PullRequest.Id)];
        if (inScope.Count == 0)
        {
            return new QualityPlan(period, list, [], 0, null, chosen, hasReleased, inScope, older);
        }

        var fresh = list.Where(p => !saved.TryGetValue(p.PullRequest.Id, out var r) || !Covers(r, p, inScope)).ToList();
        var estimate = workflow.Estimate(Selection(chosen), fresh.Count);
        // The same estimate as before a review in YAAR Web (change add-web-cost-estimate).
        var usd = CostEstimate.FromMean(estimate.Calls, saved.Values.SelectMany(r => r.Runs ?? [])).Usd;
        return new QualityPlan(period, list, fresh, estimate.Calls, usd, chosen, hasReleased, inScope, older);
    }

    /// <summary>True when the status counts in <paramref name="scope"/>.</summary>
    public static bool InScope(RuleStatus status, QualityScope scope) =>
        status == RuleStatus.Released || (scope == QualityScope.ReleasedAndObserve && status == RuleStatus.Observe);

    /// <summary>The review selection of a scope: released only, or observe and released.</summary>
    private static ReviewSelection Selection(QualityScope scope) => new(Status: scope == QualityScope.Released ? RuleStatus.Released : null);

    private static bool SameCommit(ReviewResult review, ReportPullRequest pr) =>
        ReviewSchedule.IsCurrent(review, pr.PullRequest);

    /// <summary>The saved review is at the current commit and ran every rule of the scope (or found it not applicable).</summary>
    private static bool Covers(ReviewResult review, ReportPullRequest pr, IReadOnlyList<string> rules)
    {
        if (!SameCommit(review, pr))
        {
            return false;
        }

        var ran = review.Rules.Concat(review.Runs?.Select(r => r.RuleId) ?? []).ToHashSet(StringComparer.Ordinal);
        return rules.All(ran.Contains);
    }

    /// <summary>The person signed in to Azure DevOps (the Windows user when the server names none), whose pull requests
    /// "Mine" keeps (change add-report-mine).</summary>
    public string Me(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        using var workflow = new ReviewWorkflow(environment, project);
        return workflow.Me().Name;
    }

    /// <summary>Only the pull requests of <paramref name="author"/> ("Mine"): authors see their own pull requests, nobody
    /// else's are named (change add-report-mine).</summary>
    public static QualityPlan Mine(QualityPlan plan, string author)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(author);
        bool Own(ReportPullRequest p) => string.Equals(p.PullRequest.Author, author, StringComparison.OrdinalIgnoreCase);
        var own = plan.PullRequests.Where(Own).ToList();
        var fresh = plan.New.Where(Own).ToList();
        var calls = plan.New.Count == 0 ? 0 : plan.Calls * fresh.Count / plan.New.Count;
        decimal? usd = plan.EstimatedUsd is { } all && plan.New.Count > 0 ? all * fresh.Count / plan.New.Count : null;
        var ids = own.Select(p => p.PullRequest.Id).ToHashSet();
        return plan with { PullRequests = own, New = fresh, Calls = calls, EstimatedUsd = usd, Older = [.. (plan.Older ?? []).Where(ids.Contains)] };
    }

    /// <summary>Reviews the pull requests of <paramref name="plan"/> not covered by its scope: completed ones with the rules
    /// of the scope, open ones with observe and released (so the finding queue keeps its observe findings). Covered ones
    /// are not in the plan, so an interrupted run continues where it stopped. A scope without rules reviews nothing.</summary>
    public IReadOnlyList<ReviewRunLine> RunQuality(Project project, QualityPlan plan, int parallel, string version,
        IProgress<ReviewStep>? steps = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(plan);
        using var workflow = new ReviewWorkflow(environment, project) { Parallel = parallel };
        var lines = new List<ReviewRunLine>();
        if (plan.NoRuleInScope)
        {
            return lines;
        }

        var count = plan.New.Count;
        foreach (var (pr, index) in plan.New.Select((p, i) => (p, i)))
        {
            cancel.ThrowIfCancellationRequested();
            var selection = pr.Completed ? Selection(plan.Scope) : new ReviewSelection();
            var placed = steps is null ? null : new Placed(s => steps.Report(s with { Index = index, Count = count }));
            // A review at the same commit that lacks rules of the scope gets only these (change rerun-missing-rules).
            lines.AddRange(workflow.Run([pr.PullRequest], selection, onlyMissing: true, version, null, placed, cancel: cancel));
        }

        return lines;
    }

    /// <summary>The quality report over the saved reviews of the plan's pull requests that the rules of its scope cover at
    /// the current commit; findings of the scope only (change fix-quality-report-rule-scope).</summary>
    public QualityReport Quality(Project project, QualityPlan plan, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(plan);
        using var workflow = new ReviewWorkflow(environment, project);
        workflow.Sync();
        var saved = workflow.SavedReviews().ToDictionary(s => s.Review.PullRequest, s => s.Review);
        var rules = RuleLoader.Load(project.Rules).Rules.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var scope = plan.Scope;
        var released = rules.Values.Where(r => r.Enabled && InScope(r.Status, scope)).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        var newIds = plan.New.Select(p => p.PullRequest.Id).ToHashSet();
        var reviewed = plan.NoRuleInScope ? []
            : plan.PullRequests
                .Where(p => saved.ContainsKey(p.PullRequest.Id) && !newIds.Contains(p.PullRequest.Id))
                .Select(p => (Pr: p, Review: saved[p.PullRequest.Id], Findings: saved[p.PullRequest.Id].Findings.Where(f => InScope(f.Status, scope)).ToList()))
                .ToList();

        var months = reviewed
            .GroupBy(r => r.Pr.At.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture))
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new MonthRow(g.Key,
                g.Count(r => Worst(r.Findings) == Severity.Critical),
                g.Count(r => Worst(r.Findings) == Severity.Major),
                g.Count(r => Worst(r.Findings) == Severity.Minor),
                g.Count(r => r.Findings.Count == 0),
                g.Key == today.ToString("yyyy-MM", CultureInfo.InvariantCulture)))
            .ToList();
        var all = reviewed.SelectMany(r => r.Findings.Select(f => (r.Pr, f))).ToList();
        var levels = LevelIds
            .Select(l => new CountRow(LevelName(l), all.Count(x => x.f.Level == l)))
            .ToList();
        var hotspots = all.Where(x => x.f.File is not null)
            .GroupBy(x => Folder(x.f.File!))
            .Select(g => new CountRow(g.Key, g.Count(), g.Select(x => x.Pr.PullRequest.Id).Distinct().Count()))
            .OrderByDescending(h => h.Count).ThenBy(h => h.Name, StringComparer.Ordinal)
            .Take(5)
            .ToList();
        var teams = RuleLoader.Load(project.Rules).Config.Reporting;
        IReadOnlyList<CountRow> byTeam = teams.Teams.Count == 0 ? [] : ByTeam(all.Select(x => (x.f.File, PullRequest: x.Pr.PullRequest.Id)), teams);
        var tolerance = FindingDecisions.ToleranceOf(project.Rules);
        var byRule = released.Order(StringComparer.Ordinal).Select(id =>
        {
            var rule = rules[id];
            var runs = reviewed.Select(r => r.Review.Runs?.FirstOrDefault(x => x.RuleId == id)).OfType<RuleRun>().ToList();
            var decisions = reviewed.SelectMany(r => TriageMatch.OncePerGroup(r.Review, workflow.Decisions(r.Pr.PullRequest.Id), tolerance)).Where(d => d.RuleId == id).ToList();
            var posted = decisions.Count(d => d.Decision == TriageDecision.Post);
            var wrong = decisions.Count(d => d.Decision == TriageDecision.Wrong);
            return new QualityRuleRow(id, rule.Title, rule.Level, rule.Severity,
                reviewed.Count(r => r.Findings.Any(f => f.RuleId == id)),
                runs.Count(r => r.Outcome != RuleOutcome.NotApplicable),
                posted + wrong == 0 ? null : (double)posted / (posted + wrong),
                runs.Sum(r => r.CostUsd ?? 0m)) { Observe = rule.Status == RuleStatus.Observe };
        }).ToList();
        var notable = reviewed
            .Select(r => new NotablePullRequest(r.Pr.PullRequest.Id, r.Pr.PullRequest.Title, r.Pr.Completed,
                r.Findings.Count(f => f.Severity == Severity.Critical), r.Findings.Count(f => f.Severity == Severity.Major))
            {
                Observe = r.Findings.Any(f => f.Status == RuleStatus.Observe && f.Severity is Severity.Critical or Severity.Major),
            })
            .Where(n => n.Critical + n.Major > 0)
            .OrderByDescending(n => n.Critical).ThenByDescending(n => n.Major).ThenByDescending(n => n.PullRequest)
            .Take(5)
            .ToList();
        var fixedBefore = CountFixed(
            reviewed.Where(r => r.Pr.Completed).Select(r => (r.Review, workflow.History(r.Pr.PullRequest.Id))),
            released);
        byRule = [.. byRule.Select(r => fixedBefore.Rules.TryGetValue(r.RuleId, out var count) ? r with { Fixed = count } : r)];
        return new QualityReport(project.Name, plan.Period, plan.PullRequests.Count, reviewed.Count,
            all.Count(x => x.f.Severity == Severity.Critical), all.Count(x => x.f.Severity == Severity.Major), all.Count(x => x.f.Severity == Severity.Minor),
            reviewed.Count(r => r.Findings.Any(f => f.Severity is Severity.Critical or Severity.Major)),
            reviewed.Sum(r => ReviewCost.Priced(r.Review)), reviewed.Count(r => r.Review.Errors.Count > 0),
            months, levels, hotspots, byRule, notable)
        {
            CostUnpriced = reviewed.Sum(r => ReviewCost.Unpriced(r.Review)),
            Scope = scope,
            NoRuleInScope = plan.NoRuleInScope,
            ObserveFindings = all.Count(x => x.f.Status == RuleStatus.Observe),
            OlderCommit = plan.OlderCount,
            Teams = byTeam,
            Fixed = fixedBefore,
        };
    }

    /// <summary>The numbers on To do from the saved reviews of the open <paramref name="workflow"/>, without a call to Azure
    /// DevOps (change add-todo-report-tiles).</summary>
    public static ReviewPulse Pulse(ReviewWorkflow workflow, Project project, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(project);
        IReadOnlySet<string> released = Directory.Exists(project.Rules)
            ? RuleLoader.Load(project.Rules).Rules.Where(r => r.Enabled && r.Status == RuleStatus.Released).Select(r => r.Id).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        return Pulse(workflow.SavedReviews(), released, now);
    }

    /// <summary>See <see cref="Pulse(ReviewWorkflow, Project, DateTimeOffset)"/>; the saved reviews with the time they were saved.</summary>
    public static ReviewPulse Pulse(IReadOnlyList<(ReviewResult Review, DateTimeOffset Saved)> saved, IReadOnlySet<string> released, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(released);
        var start = now.AddDays(-56);
        var before = start.AddDays(-56);
        bool Severe((ReviewResult Review, DateTimeOffset Saved) s) =>
            s.Review.Findings.Any(f => released.Contains(f.RuleId) && f.Severity is Severity.Critical or Severity.Major);
        static double? Share(List<(ReviewResult Review, DateTimeOffset Saved)> list, Func<(ReviewResult Review, DateTimeOffset Saved), bool> severe) =>
            list.Count == 0 ? null : (double)list.Count(severe) / list.Count;
        var recent = saved.Where(s => s.Saved > start && s.Saved <= now).ToList();
        var earlier = saved.Where(s => s.Saved > before && s.Saved <= start).ToList();
        // An imported review was paid on the computer that ran it (change add-review-transfer): no cost and no call today.
        var today = saved.Where(s => s.Saved.ToOffset(now.Offset).Date == now.Date && s.Review.Imported is null).ToList();
        // Results kept from another day were paid then (change rerun-missing-rules); reviews saved before have no time per rule.
        ReviewResult OfToday(ReviewResult review) => review.Runs is { } runs && runs.Any(r => r.At is not null)
            ? review with { CostUsd = null, Runs = [.. runs.Where(r => r.At is { } at && at.ToOffset(now.Offset).Date == now.Date)] }
            : review;
        var paid = today.Select(s => OfToday(s.Review)).ToList();
        return new ReviewPulse(Share(recent, Severe), Share(earlier, Severe), recent.Count,
            paid.Sum(r => ReviewCost.Priced(r)),
            paid.Sum(r => r.Runs?.Count(x => x.Outcome != RuleOutcome.NotApplicable) ?? 0),
            paid.Sum(r => ReviewCost.Unpriced(r)));
    }

    /// <summary>The period of the same length directly before <paramref name="period"/>.</summary>
    public static ReportPeriod Before(ReportPeriod period)
    {
        ArgumentNullException.ThrowIfNull(period);
        var days = period.To.DayNumber - period.From.DayNumber;
        var to = period.From.AddDays(-1);
        return new ReportPeriod(to.AddDays(-days), to);
    }

    /// <summary>The quality report of the period before <paramref name="now"/>'s, from the saved reviews only (nothing is
    /// reviewed), the trend per rule and the commits of the rule repository that changed a rule in the period.</summary>
    public QualityComparison Compare(Project project, QualityReport now, bool includeOpen, DateOnly today, string? author = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(now);
        var plan = PlanQuality(project, Before(now.Period), includeOpen, now.Scope);
        var before = Quality(project, author is null ? plan : Mine(plan, author), today);
        return new QualityComparison(before, Trends(now, before), RuleChanges(project, now.Period));
    }

    /// <summary>Trend per rule of <paramref name="now"/>: share of applicable pull requests with a finding, before and now.</summary>
    public static IReadOnlyList<RuleTrend> Trends(QualityReport now, QualityReport before)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(before);
        static double? Share(QualityRuleRow? row) => row is { PrsApplicable: > 0 } r ? (double)r.PrsWithFinding / r.PrsApplicable : null;
        return [.. now.Rules.Select(r => new RuleTrend(r.RuleId, Share(before.Rules.FirstOrDefault(b => b.RuleId == r.RuleId)), Share(r)))];
    }

    /// <summary>Commits of the rule repository in <paramref name="period"/> that changed a rule file, newest first; empty
    /// when the rule folder is no git work tree.</summary>
    public IReadOnlyList<RuleChange> RuleChanges(Project project, ReportPeriod period)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(period);
        if (!Directory.Exists(project.Rules))
        {
            return [];
        }

        var byPath = RuleLoader.Load(project.Rules).Rules.ToDictionary(r => r.RelativePath, r => r.Id, StringComparer.OrdinalIgnoreCase);
        var log = environment.Git.Run(project.Rules, "log", "--no-merges", "--format=@%cs%x09%s", "--name-only",
            "--since=" + period.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            "--until=" + period.To.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "--", "rules");
        return log.Succeeded ? ParseRuleChanges(log.Output, byPath) : [];
    }

    /// <summary>Reads <c>git log --format=@%cs%x09%s --name-only</c>: one change per commit and rule.</summary>
    public static IReadOnlyList<RuleChange> ParseRuleChanges(string log, IReadOnlyDictionary<string, string> rulesByPath)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(rulesByPath);
        var changes = new List<RuleChange>();
        (DateOnly Day, string Subject)? commit = null;
        foreach (var raw in log.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith('@') && line.IndexOf('\t', StringComparison.Ordinal) is var tab and > 0
                && DateOnly.TryParseExact(line[1..tab], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                commit = (day, line[(tab + 1)..]);
            }
            else if (commit is { } c && line.Length > 0 && rulesByPath.TryGetValue(line.Replace('\\', '/'), out var id)
                && !changes.Any(x => x.Day == c.Day && x.RuleId == id && x.Subject == c.Subject))
            {
                changes.Add(new RuleChange(c.Day, id, c.Subject));
            }
        }

        return changes;
    }

    /// <summary>Counts the findings of the earlier reviews of each pull request (other source commits than the final
    /// review) of the given rules, and how many are gone in the final review: no finding of the same rule in the same
    /// file within <paramref name="tolerance"/> lines. The same finding seen in several earlier commits counts once.</summary>
    public static FixedBeforeMerge CountFixed(
        IEnumerable<(ReviewResult Final, IReadOnlyList<ReviewResult> History)> pullRequests, IReadOnlySet<string> rules, int tolerance = 3)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        ArgumentNullException.ThrowIfNull(rules);
        var withHistory = 0;
        var earlier = 0;
        var gone = 0;
        var perRule = new Dictionary<string, (int Earlier, int Gone)>(StringComparer.Ordinal);
        foreach (var (final, history) in pullRequests)
        {
            var before = history.Where(h => !string.Equals(h.SourceCommit, final.SourceCommit, StringComparison.OrdinalIgnoreCase)).ToList();
            if (before.Count == 0)
            {
                continue;
            }

            withHistory++;
            var seen = new List<ReviewFinding>();
            foreach (var finding in before.SelectMany(h => h.Findings).Where(f => rules.Contains(f.RuleId)))
            {
                if (!seen.Any(s => Same(s, finding, tolerance)))
                {
                    seen.Add(finding);
                }
            }

            foreach (var finding in seen)
            {
                var isGone = !final.Findings.Any(f => Same(f, finding, tolerance));
                earlier++;
                gone += isGone ? 1 : 0;
                var (e, g) = perRule.GetValueOrDefault(finding.RuleId);
                perRule[finding.RuleId] = (e + 1, g + (isGone ? 1 : 0));
            }
        }

        return new FixedBeforeMerge(withHistory, new FixedCount(earlier, gone),
            perRule.ToDictionary(p => p.Key, p => new FixedCount(p.Value.Earlier, p.Value.Gone), StringComparer.Ordinal));
    }

    private static bool Same(ReviewFinding a, ReviewFinding b, int tolerance) =>
        string.Equals(a.RuleId, b.RuleId, StringComparison.Ordinal)
        && string.Equals(a.File?.Replace('\\', '/'), b.File?.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)
        && (a.Line is null || b.Line is null ? a.Line == b.Line : Math.Abs(a.Line.Value - b.Line.Value) <= tolerance);

    /// <summary>"Rule effectiveness" over the saved reviews since <paramref name="since"/>; with
    /// <paramref name="threads"/> the states of the posted comment threads are read from Azure DevOps.</summary>
    public EffectivenessReport Effectiveness(Project project, DateTimeOffset? since, bool threads = false, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        using var workflow = new ReviewWorkflow(environment, project);
        return Effectiveness(workflow, project, since, threads, cancel);
    }

    /// <summary>The observe rules by id with their readiness over all saved reviews – the numbers of the release question
    /// (change show-ready-for-released). Uses the open <paramref name="workflow"/>, which reads the decisions of the team at
    /// most once a minute.</summary>
    public static IReadOnlyDictionary<string, EffectivenessRow> Observed(ReviewWorkflow workflow, Project project)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(project);
        return Effectiveness(workflow, project, null, threads: false, CancellationToken.None).Rules
            .Where(r => r.Status == RuleStatus.Observe).ToDictionary(r => r.RuleId, StringComparer.Ordinal);
    }

    private static EffectivenessReport Effectiveness(ReviewWorkflow workflow, Project project, DateTimeOffset? since, bool threads, CancellationToken cancel)
    {
        workflow.Sync();
        var loaded = RuleLoader.Load(project.Rules);
        var config = loaded.Config;
        var reviews = workflow.SavedReviews().Where(s => since is null || s.Saved >= since).Select(s => s.Review).ToList();
        var decisions = reviews.ToDictionary(r => r.PullRequest, r => TriageMatch.OncePerGroup(r, [.. workflow.Decisions(r.PullRequest).Where(d => d.SourceCommit == r.SourceCommit)], config.Triage.LineTolerance).ToList());
        var states = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (threads)
        {
            foreach (var pr in decisions.Where(d => d.Value.Any(x => x.Decision == TriageDecision.Post)).Select(d => d.Key))
            {
                cancel.ThrowIfCancellationRequested();
                var marked = workflow.Threads(pr)
                    .Select(thread => (Rule: RuleOfComment(thread.FirstComment), thread.Status))
                    .Where(t => t.Rule is not null);
                foreach (var (rule, status) in marked)
                {
                    (states.TryGetValue(rule!, out var list) ? list : states[rule!] = []).Add(status);
                }
            }
        }

        var rows = loaded.Rules
            .Where(r => r.Enabled && r.Status is RuleStatus.Observe or RuleStatus.Released)
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .Select(rule =>
            {
                var runs = reviews.Select(r => r.Runs?.FirstOrDefault(x => x.RuleId == rule.Id)).OfType<RuleRun>().ToList();
                var mine = decisions.Values.SelectMany(d => d).Where(d => d.RuleId == rule.Id).ToList();
                var applicable = runs.Count(r => r.Outcome is RuleOutcome.Checked or RuleOutcome.Finding);
                var row = new EffectivenessRow(rule.Id, rule.Title, rule.Status, runs.Count, applicable, runs.Sum(r => r.Findings),
                    mine.Count(d => d.Decision == TriageDecision.Post), mine.Count(d => d.Decision == TriageDecision.Wrong),
                    mine.Count(d => d.Decision == TriageDecision.Skip), runs.Sum(r => r.CostUsd ?? 0m), null, [],
                    states.TryGetValue(rule.Id, out var s) ? Count(s) : null);
                if (rule.Status == RuleStatus.Observe)
                {
                    var threshold = config.Release.For(rule.Id);
                    row = row with { Readiness = Readiness(row, threshold, rule), Threshold = threshold };
                }

                return row with { Mark = Mark(row, config.Release, config.Stats.MinReviews) };
            })
            .ToList();
        return new EffectivenessReport(project.Name, since, reviews.Count, rows, config.Stats.MinReviews, config.Triage.Shared && workflow.SharingProblem is null);
    }

    /// <summary>Readiness of one observe rule for the release question "release anyway?" (decision 16: the hint is no gate).</summary>
    public EffectivenessRow? Row(Project project, string ruleId) =>
        Effectiveness(project, null).Rules.FirstOrDefault(r => r.RuleId == ruleId);

    /// <summary>"Review coverage" over the pull requests completed in <paramref name="period"/>; a pull request has a
    /// review when <paramref name="group"/> (or, without a group, anyone but the author) voted. With
    /// <paramref name="author"/> only that person's pull requests count ("Mine").</summary>
    public CoverageReport Coverage(Project project, ReportPeriod period, string? group, DateOnly today, string? author = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(period);
        using var workflow = new ReviewWorkflow(environment, project);
        var completed = workflow.Completed(period.Start)
            .Where(p => period.Contains(p.Closed) && (author is null || string.Equals(p.PullRequest.Author, author, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        var saved = workflow.SavedReviews().ToDictionary(s => s.Review.PullRequest, s => s.Review);
        bool Reviewed(CompletedPullRequest pr) => pr.Reviewers.Any(v => v.Vote != 0 && (string.IsNullOrWhiteSpace(group)
            ? !string.Equals(v.Name, pr.PullRequest.Author, StringComparison.OrdinalIgnoreCase) && !v.IsGroup
            : string.Equals(v.Name, group, StringComparison.OrdinalIgnoreCase) || v.VotedFor.Contains(group, StringComparer.OrdinalIgnoreCase)));
        var teams = Directory.Exists(project.Rules) ? RuleLoader.Load(project.Rules).Config.Reporting : ReportingSettings.Default;
        var without = completed
            .Where(p => !Reviewed(p) && saved.ContainsKey(p.PullRequest.Id))
            .SelectMany(p => saved[p.PullRequest.Id].Findings
                .Where(f => f.Severity is Severity.Critical or Severity.Major)
                .Select(f => new CoverageRow(p.PullRequest.Id, p.PullRequest.Title, f.RuleId, f.Severity, f.File is null ? "" : Folder(f.File))
                {
                    Team = teams.TeamOf(f.File),
                }))
            .DistinctBy(r => (r.PullRequest, r.RuleId, r.Path))
            .OrderByDescending(r => r.Severity == Severity.Critical).ThenByDescending(r => r.PullRequest)
            .ToList();
        var months = completed
            .GroupBy(p => p.Closed.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture))
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new CoverageMonth(g.Key, g.Count(Reviewed), g.Count(p => !Reviewed(p)), g.Key == today.ToString("yyyy-MM", CultureInfo.InvariantCulture)))
            .ToList();
        return new CoverageReport(project.Name, period, string.IsNullOrWhiteSpace(group) ? null : group, completed.Count,
            completed.Count(p => saved.ContainsKey(p.PullRequest.Id)), completed.Count(Reviewed), without, months)
        {
            Teams = teams.Teams.Count == 0 ? [] : [.. without.GroupBy(r => r.Team ?? NoTeam)
                .Select(g => new CountRow(g.Key, g.Count(), g.Select(r => r.PullRequest).Distinct().Count()))
                .OrderByDescending(r => r.Count).ThenBy(r => r.Name, StringComparer.Ordinal)],
            Groups = [.. completed.SelectMany(p => p.Reviewers).Where(v => v.IsGroup).Select(v => v.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)],
        };
    }

    /// <summary>The rule id of a YAAR comment: the first line is <c>🟠 **[major | L2] DEMO-001 Title**</c>.</summary>
    public static string? RuleOfComment(string comment)
    {
        ArgumentNullException.ThrowIfNull(comment);
        var start = comment.IndexOf("**[", StringComparison.Ordinal);
        var close = start < 0 ? -1 : comment.IndexOf("] ", start, StringComparison.Ordinal);
        if (close < 0)
        {
            return null;
        }

        var rest = comment[(close + 2)..];
        var end = rest.IndexOfAny([' ', '*', '\n']);
        var id = end < 0 ? rest : rest[..end];
        return id.Length > 0 ? id : null;
    }

    /// <summary>Name of the group of files that belong to no team.</summary>
    public const string NoTeam = "no team";

    /// <summary>Findings and pull requests per team; files of no team count as <see cref="NoTeam"/>.</summary>
    public static IReadOnlyList<CountRow> ByTeam(IEnumerable<(string? File, int PullRequest)> findings, ReportingSettings teams)
    {
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(teams);
        return [.. findings
            .GroupBy(f => teams.TeamOf(f.File) ?? NoTeam)
            .Select(g => new CountRow(g.Key, g.Count(), g.Select(f => f.PullRequest).Distinct().Count()))
            .OrderByDescending(r => r.Count).ThenBy(r => r.Name, StringComparer.Ordinal)];
    }

    /// <summary>"src/Demo/Orders/OrderWorker.cs" → "src/Demo/Orders/".</summary>
    public static string Folder(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var parts = file.Replace('\\', '/').TrimStart('/').Split('/');
        return parts.Length <= 1 ? "/" : string.Join('/', parts.Take(Math.Min(parts.Length - 1, 3))) + "/";
    }

    private static List<ReportPullRequest> PullRequests(ReviewWorkflow workflow, ReportPeriod period, bool includeOpen)
    {
        var list = workflow.Completed(period.Start)
            .Where(p => period.Contains(p.Closed))
            .Select(p => new ReportPullRequest(p.PullRequest, true, p.Closed, p.Reviewers))
            .ToList();
        if (includeOpen)
        {
            list.AddRange(workflow.Open().Where(p => period.Contains(p.Created)).Select(p => new ReportPullRequest(p, false, p.Created, [])));
        }

        return [.. list.OrderByDescending(p => p.At)];
    }

    private static Severity? Worst(List<ReviewFinding> findings) =>
        findings.Count == 0 ? null : findings.Min(f => f.Severity);

    private static string LevelName(string level) => level switch
    {
        "L1" => "L1 Mechanical",
        "L2" => "L2 Convention",
        "L3" => "L3 Design",
        "L4" => "L4 Systemic",
        _ => level,
    };

    private static ThreadCounts Count(List<string> states) => new(
        states.Count(s => s.Equals("fixed", StringComparison.OrdinalIgnoreCase)),
        states.Count(s => s.Equals("wontFix", StringComparison.OrdinalIgnoreCase)),
        states.Count(s => s.Equals("active", StringComparison.OrdinalIgnoreCase) || s.Equals("pending", StringComparison.OrdinalIgnoreCase)),
        states.Count(s => !(s.Equals("fixed", StringComparison.OrdinalIgnoreCase) || s.Equals("wontFix", StringComparison.OrdinalIgnoreCase)
            || s.Equals("active", StringComparison.OrdinalIgnoreCase) || s.Equals("pending", StringComparison.OrdinalIgnoreCase))));

    private static List<ReadinessCheck> Readiness(EffectivenessRow row, ReleaseThreshold threshold, Rule rule)
    {
        var c = CultureInfo.InvariantCulture;
        var precision = row.Precision;
        var checks = new List<ReadinessCheck>
        {
            new(row.Applicable >= threshold.MinPullRequests, string.Create(c, $"checked on at least {threshold.MinPullRequests} pull requests · {row.Applicable}")),
            new(precision is { } p && p >= threshold.MinPrecision, string.Create(c, $"precision at least {threshold.MinPrecision:P0} · {(precision is { } q ? q.ToString("P0", c) : "no decision yet")}")),
            new(true, row.Wrong == 0 ? "no wrong finding" : string.Create(c, $"{row.Wrong} wrong findings went into the gym as good cases")),
            new(rule.Sections.ContainsKey(RuleExamples.Section), "synthetic bad and good example with code"),
        };
        if (row.Threads is { WontFix: > 0 } threads)
        {
            checks.Add(new(false, string.Create(c, $"{threads.WontFix} threads \"won't fix\" · read them before you decide")));
        }

        if (row.Threads is { Active: > 0 } open)
        {
            checks.Add(new(false, string.Create(c, $"{open.Active} threads still active · read them before you decide")));
        }

        return checks;
    }

    private static string? Mark(EffectivenessRow row, ReleaseSettings release, int minReviews)
    {
        if (row.Ready)
        {
            return "ready for released";
        }

        if (row.Precision is { } p && row.Posted + row.Wrong >= 3 && p < release.NoisyPrecision)
        {
            return "noisy · back to gym";
        }

        if (row.Reviews >= minReviews && row.Applicable == 0)
        {
            return "never applicable";
        }

        if (row.Reviews >= minReviews && row.Findings == 0)
        {
            return "no finding";
        }

        return row.Status == RuleStatus.Released && row.Precision is { } q && q >= release.Global.MinPrecision ? "works" : null;
    }

    private sealed class Placed(Action<ReviewStep> report) : IProgress<ReviewStep>
    {
        public void Report(ReviewStep value) => report(value);
    }
}
