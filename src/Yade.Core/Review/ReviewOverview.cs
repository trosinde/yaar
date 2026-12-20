using System.Globalization;
using System.Text.Json;
using Yade.Core.Cache;
using Yade.Core.Stats;

namespace Yade.Core.Review;

/// <summary>A rule as the overview needs it: title, category (folder below <c>rules/</c>) and status.</summary>
public sealed record OverviewRule(string Title, string Category, RuleStatus Status);

/// <summary>One table of an overview: the category it belongs to as title (empty when it continues the table before),
/// column titles, rows of cell texts and an optional line below it. A matrix also names the rule of each column
/// (<paramref name="RuleIds"/>, null for the other columns) and the pull request of each row (<paramref name="PullRequests"/>,
/// null for the hits row), so a client can show the findings of a cell.</summary>
public sealed record OverviewTable(
    string Title, IReadOnlyList<string> Columns, IReadOnlyList<string[]> Rows, string? Note = null,
    IReadOnlyList<string?>? RuleIds = null, IReadOnlyList<int?>? PullRequests = null);

/// <summary>What <c>yade review overview</c> prints: a header line, an optional status line, one table per rule category,
/// notes and a legend.</summary>
public sealed record OverviewView(
    string Header, string? Status, IReadOnlyList<OverviewTable> Tables, IReadOnlyList<string> Notes, string Legend);

/// <summary>The overview as Markdown, the same for every client (decision 43): the manager renders it, an agent shows
/// it as tables (owner test 19.12.2026: the manager showed the console text).</summary>
public static class OverviewMarkdown
{
    public static string Render(OverviewView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        var text = new System.Text.StringBuilder();
        text.Append("**").Append(Cell(view.Header)).Append("**\n\n");
        if (!string.IsNullOrEmpty(view.Status))
        {
            text.Append(view.Status).Append("\n\n");
        }

        foreach (var table in view.Tables)
        {
            if (table.Title.Length > 0)
            {
                text.Append("### ").Append(table.Title).Append("\n\n");
            }

            text.Append("| ").Append(string.Join(" | ", table.Columns.Select(Cell))).Append(" |\n");
            text.Append('|').Append(string.Concat(table.Columns.Select(_ => "---|"))).Append('\n');
            foreach (var row in table.Rows)
            {
                text.Append("| ").Append(string.Join(" | ", row.Select(Cell))).Append(" |\n");
            }

            text.Append('\n');
            if (table.Note is { } note)
            {
                text.Append(note).Append("\n\n");
            }
        }

        foreach (var note in view.Notes.Append(view.Legend))
        {
            text.Append(note).Append("\n\n");
        }

        return text.ToString().TrimEnd() + "\n";
    }

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");
}

/// <summary>Pull requests and findings of the last overview of one selection, to mark what is new.</summary>
public sealed record OverviewSnapshot(IReadOnlyList<int> PullRequests, IReadOnlyList<string> Findings);

/// <summary>Matrix of pull requests (rows) and rules (columns) from saved reviews, without a model call, one table per
/// rule category (changes add-review-batch-skill and change-overview-by-category, decisions 42 and 47). By default only
/// what needs attention, never wider than a chat shows; <c>all</c> the full matrix. <see cref="Page"/> is the same
/// overview as one HTML page.</summary>
public static class ReviewOverview
{
    /// <summary>Most rule columns of one table. A category with more rules with a hit gets the narrow table, which names
    /// the rules in one column; with <c>all</c> it is split into blocks of this many columns.</summary>
    public const int RuleColumnsPerTable = 8;

    private const int RulesNamedPerRow = 4;
    private const int NarrowTitleLength = 48;

    /// <summary>Category of rules that are no longer in the rule repository.</summary>
    private const string OtherCategory = "other";

    internal enum Group
    {
        Critical,
        Major,
        Minor,
        Clean,
        NoRuleApplies,
        Error,
        NotReviewed,
    }

    internal enum CellKind
    {
        NotInRun,
        NotApplicable,
        Checked,
        Finding,
        Error,
    }

    internal sealed record Cell(CellKind Kind, IReadOnlyList<ReviewFinding> Findings, int New)
    {
        public Severity? Worst => Findings.Count > 0 ? Findings.Min(f => f.Severity) : null;
    }

    /// <summary>One pull request, seen through some of the rules: all of them, or those of one category.</summary>
    /// <param name="CostUsd">Priced part of the calls in the row; null when the review is missing.</param>
    /// <param name="Unpriced">Calls in the row without a price; a review saved without runs and without cost counts as one.</param>
    internal sealed record Row(
        int Id, ReviewResult? Review, IReadOnlyList<ReviewFinding> Findings, IReadOnlyList<string> Errors, decimal? CostUsd,
        Dictionary<string, Cell> Cells, Group Group, bool IsNew, int Unpriced = 0);

    internal sealed record CategoryData(string Name, IReadOnlyList<string> Rules, IReadOnlyDictionary<string, string> ShortIds, string Prefix, IReadOnlyList<Row> Rows)
    {
        public IReadOnlyList<string> RulesWithHit { get; } =
            Rules.Where(id => Rows.Any(r => r.Cells[id].Kind == CellKind.Finding)).ToList();
    }

    internal sealed record Data(string Header, IReadOnlyList<Row> Rows, IReadOnlyList<string> Rules, IReadOnlyList<CategoryData> Categories);

    /// <summary>Builds the view. <paramref name="reviews"/> holds one entry per pull request asked for, null when it was
    /// never reviewed. <paramref name="rules"/> gives the category of each rule and marks observe rules with <c>ᵒ</c>.
    /// <paramref name="previous"/> is the last overview of the same selection (null: nothing is marked new). Returns the
    /// view and the snapshot to keep.</summary>
    public static (OverviewView View, OverviewSnapshot Snapshot) Build(
        string repositoryName,
        IReadOnlyList<(int PullRequest, ReviewResult? Review)> reviews,
        IReadOnlyDictionary<string, OverviewRule> rules,
        OverviewSnapshot? previous,
        bool all,
        DateTimeOffset now,
        bool wide = false)
    {
        var data = Read(repositoryName, reviews, rules, previous, now);
        var rows = data.Rows;
        var snapshot = new OverviewSnapshot(
            rows.Where(r => r.Review is not null).Select(r => r.Id).Order().ToList(),
            rows.SelectMany(r => r.Findings.Select(f => Key(r.Id, f))).Order(StringComparer.Ordinal).ToList());

        var tables = data.Categories.SelectMany(c => Tables(c, rules, all, wide)).ToList();
        var notes = new List<string>();
        string? status = null;
        if (!all)
        {
            status = Status(rows);
            if (!rows.Any(r => r.Group <= Group.Minor))
            {
                notes.Add("No findings.");
            }

            AddNote(notes, "✓ Clean:", rows.Where(r => r.Group == Group.Clean).Select(Name));
            AddNote(notes, "– No rule applies:", rows.Where(r => r.Group == Group.NoRuleApplies).Select(Name));

            // Also for pull requests with findings: the narrow table has no cell that shows a rule that did not run.
            foreach (var row in rows.Where(r => r.Errors.Count > 0))
            {
                notes.Add("× Error: " + Name(row) + " – " + string.Join("; ", row.Errors));
            }
        }

        AddNote(notes, "Not reviewed:", rows.Where(r => r.Group == Group.NotReviewed).Select(r => "#" + Id(r.Id)));
        if (!all)
        {
            var silent = data.Categories.SelectMany(c => c.Rules.Except(c.RulesWithHit, StringComparer.Ordinal)).Select(id => id + " " + Hit(rows, id)).ToList();
            if (silent.Count > 0)
            {
                notes.Add("○ Rules without a hit: " + string.Join(" · ", silent));
            }
        }

        var legend = "✓ nothing found · – no file for the rule · 🔴 critical 🟡 major ⚪ minor with the number of findings · × not run"
            + " · ᵒ observe, posted only with approval · hits = pull requests with a finding / pull requests checked"
            + (all ? "" : " · full matrix: --all");
        return (new OverviewView(data.Header, status, tables, notes, legend), snapshot);
    }

    /// <summary>The same overview as one HTML page without external resources: every rule a column, findings on click.
    /// Parameters as in <see cref="Build"/>.</summary>
    public static string Page(
        string repositoryName,
        IReadOnlyList<(int PullRequest, ReviewResult? Review)> reviews,
        IReadOnlyDictionary<string, OverviewRule> rules,
        OverviewSnapshot? previous,
        DateTimeOffset now) =>
        ReviewOverviewPage.Render(Read(repositoryName, reviews, rules, previous, now), rules);

    /// <summary>Key of a finding for "new": pull request, rule, file and message (lines move with every commit).</summary>
    public static string Key(int pullRequest, ReviewFinding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return string.Create(CultureInfo.InvariantCulture, $"{pullRequest}|{finding.RuleId}|{finding.File}|{finding.Message}");
    }

    public static string Symbol(Severity severity) => severity switch
    {
        Severity.Critical => "🔴",
        Severity.Major => "🟡",
        _ => "⚪",
    };

    private static Data Read(
        string repositoryName,
        IReadOnlyList<(int PullRequest, ReviewResult? Review)> reviews,
        IReadOnlyDictionary<string, OverviewRule> rules,
        OverviewSnapshot? previous,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(reviews);
        ArgumentNullException.ThrowIfNull(rules);
        var knownFindings = previous is null ? null : new HashSet<string>(previous.Findings, StringComparer.Ordinal);
        var knownPrs = previous?.PullRequests.ToHashSet();
        var ruleIds = reviews.Where(r => r.Review is not null).SelectMany(r => r.Review!.Rules)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var asked = reviews.DistinctBy(r => r.PullRequest).ToList();

        List<Row> Rows(List<string> ids, bool every) => asked
            .Select(r => ToRow(r.PullRequest, r.Review, ids, every, knownFindings, knownPrs))
            .OrderBy(r => r.Group)
            .ThenByDescending(r => r.Findings.Count(f => f.Severity == r.Findings.Min(x => x.Severity)))
            .ThenBy(r => r.Id)
            .ToList();

        var rows = Rows(ruleIds, true);
        var groups = ruleIds.GroupBy(id => rules.TryGetValue(id, out var rule) ? rule.Category : OtherCategory, StringComparer.Ordinal)
            .OrderBy(g => g.Key == OtherCategory).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
        var categories = groups.Select(g =>
        {
            var ids = g.ToList();
            var prefix = Prefix(ids);
            return new CategoryData(g.Key, ids, ids.ToDictionary(id => id, id => id[prefix.Length..], StringComparer.Ordinal), prefix,
                Rows(ids, groups.Count == 1));
        }).ToList();

        var reviewed = rows.Where(r => r.Review is not null).ToList();
        var selections = reviewed.Select(r => r.Review!.Selection).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        var header = string.Join(" · ", new[]
        {
            "Review overview",
            repositoryName,
            selections.Count switch { 0 => null, 1 => selections[0], _ => "mixed selections" },
            Count(rows.Count, "pull request"),
            Count(ruleIds.Count, "rule"),
            CostText.Of(Cost(rows), Unpriced(rows), "0.000"),
            now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        }.OfType<string>());
        return new Data(header, rows, ruleIds, categories);
    }

    /// <summary>What all ids have in common up to the last hyphen (<c>API-</c> of <c>API-001</c> and <c>API-002</c>), so
    /// column titles can be short; empty when they differ or there is only one.</summary>
    private static string Prefix(List<string> ids)
    {
        var prefix = ids[0][..(ids[0].LastIndexOf('-') + 1)];
        return ids.Count > 1 && prefix.Length > 0 && ids.All(id => id.LastIndexOf('-') + 1 == prefix.Length && id.Length > prefix.Length && id.StartsWith(prefix, StringComparison.Ordinal))
            ? prefix
            : "";
    }

    /// <param name="every"><paramref name="ruleIds"/> are all rules of the overview, so the cost is the review's.</param>
    private static Row ToRow(int id, ReviewResult? review, List<string> ruleIds, bool every, HashSet<string>? knownFindings, HashSet<int>? knownPrs)
    {
        if (review is null)
        {
            return new Row(id, null, [], [], null, ruleIds.ToDictionary(r => r, _ => new Cell(CellKind.NotInRun, [], 0), StringComparer.Ordinal),
                Group.NotReviewed, false);
        }

        var cells = ruleIds.ToDictionary(r => r, r => CellOf(id, review, r, knownFindings), StringComparer.Ordinal);
        var findings = every ? review.Findings : review.Findings.Where(f => cells.ContainsKey(f.RuleId)).ToList();
        // An error names its rule first ("API-001: timeout"); one without a rule concerns every category.
        var errors = every
            ? review.Errors
            : review.Errors.Where(e => review.Rules.FirstOrDefault(r => e.StartsWith(r + ":", StringComparison.Ordinal)) is not { } rule || cells.ContainsKey(rule)).ToList();
        var group = findings.Count > 0
            ? findings.Min(f => f.Severity) switch
            {
                Severity.Critical => Group.Critical,
                Severity.Major => Group.Major,
                _ => Group.Minor,
            }
            : errors.Count > 0 ? Group.Error
            : cells.Values.Any(c => c.Kind == CellKind.Checked) ? Group.Clean
            : Group.NoRuleApplies;
        IReadOnlySet<string>? scope = every ? null : cells.Keys.ToHashSet(StringComparer.Ordinal);
        return new Row(id, review, findings, errors, ReviewCost.Priced(review, scope), cells, group,
            knownPrs is not null && !knownPrs.Contains(id), ReviewCost.Unpriced(review, scope));
    }

    private static Cell CellOf(int id, ReviewResult review, string ruleId, HashSet<string>? knownFindings)
    {
        if (!review.Rules.Contains(ruleId, StringComparer.Ordinal))
        {
            return new Cell(CellKind.NotInRun, [], 0);
        }

        var findings = review.Findings.Where(f => f.RuleId == ruleId).ToList();
        var fresh = knownFindings is null ? 0 : findings.Count(f => !knownFindings.Contains(Key(id, f)));
        var outcome = review.Runs?.FirstOrDefault(r => r.RuleId == ruleId)?.Outcome;
        var kind = outcome switch
        {
            RuleOutcome.NotApplicable => CellKind.NotApplicable,
            RuleOutcome.Error => CellKind.Error,
            RuleOutcome.Finding => CellKind.Finding,
            RuleOutcome.Checked => CellKind.Checked,
            // Reviews saved before the usage statistics have no runs: read skipped rules, errors and findings.
            _ when findings.Count > 0 => CellKind.Finding,
            _ when review.Errors.Any(e => e.StartsWith(ruleId + ":", StringComparison.Ordinal)) => CellKind.Error,
            _ when review.Skipped.Any(s => s.StartsWith(ruleId + " ", StringComparison.Ordinal)) => CellKind.NotApplicable,
            _ => CellKind.Checked,
        };
        return new Cell(kind, findings, fresh);
    }

    /// <summary>With <paramref name="wide"/> (a client that scrolls, like the manager) every category is one matrix,
    /// however many rules it has: no narrow table, no blocks.</summary>
    private static List<OverviewTable> Tables(CategoryData category, IReadOnlyDictionary<string, OverviewRule> rules, bool all, bool wide)
    {
        var rows = all ? category.Rows : category.Rows.Where(r => r.Group <= Group.Minor).ToList();
        if (rows.Count == 0 || (!all && category.RulesWithHit.Count == 0))
        {
            return [];
        }

        return !all && !wide && category.RulesWithHit.Count > RuleColumnsPerTable
            ? [Narrow(category, rows, rules)]
            : Matrix(category, rows, all ? category.Rules : category.RulesWithHit, rules, all, wide ? Math.Max(1, (all ? category.Rules : category.RulesWithHit).Count) : RuleColumnsPerTable);
    }

    /// <summary>Six columns however many rules there are: the rules with the most severe findings are named in the last
    /// one. Chats break or cut wide Markdown tables; the matrix of such a category is on the page.</summary>
    private static OverviewTable Narrow(CategoryData category, IReadOnlyList<Row> rows, IReadOnlyDictionary<string, OverviewRule> rules)
    {
        string[] columns = ["", "PR", "Title", "Author", "Findings", category.Prefix.Length > 0 ? $"Rules ({category.Prefix}…)" : "Rules"];
        var cells = rows.Select(row => new[]
        {
            Symbol(row.Findings.Min(f => f.Severity)), "#" + Id(row.Id), Clip(row.Review!.Title) + (row.IsNew ? " (new)" : ""), row.Review.Author ?? "",
            Findings(row) + (row.IsNew ? "" : New(row.Cells.Values.Sum(c => c.New))), NamedRules(category, row),
        }).ToList();
        var hits = "Hits: " + string.Join(" · ", category.RulesWithHit.Select(id => category.ShortIds[id] + Mark(rules, id) + " " + Hit(category.Rows, id)));
        return new OverviewTable(Title(category), columns, cells, hits);
    }

    /// <summary>Critical and major rules by name, most findings first; the minor ones only counted, unless there is
    /// nothing worse: <c>🟡 003 ×4, 010 ×2 · ⚪ 5 rules</c>.</summary>
    private static string NamedRules(CategoryData category, Row row)
    {
        var worst = row.Findings.Min(f => f.Severity);
        return string.Join(" · ", row.Findings.GroupBy(f => f.Severity).OrderBy(g => g.Key).Select(severity =>
        {
            var perRule = severity.GroupBy(f => f.RuleId, StringComparer.Ordinal).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
            if (severity.Key == Severity.Minor && worst != Severity.Minor)
            {
                return Symbol(severity.Key) + " " + Count(perRule.Count, "rule");
            }

            var named = perRule.Take(RulesNamedPerRow)
                .Select(g => string.Create(CultureInfo.InvariantCulture, $"{category.ShortIds[g.Key]} ×{g.Count()}"));
            var more = perRule.Count - RulesNamedPerRow;
            return Symbol(severity.Key) + " " + string.Join(", ", named) + (more > 0 ? string.Create(CultureInfo.InvariantCulture, $", +{more} more") : "");
        }));
    }

    private static List<OverviewTable> Matrix(
        CategoryData category, IReadOnlyList<Row> rows, IReadOnlyList<string> ruleIds, IReadOnlyDictionary<string, OverviewRule> rules, bool all,
        int columnsPerTable)
    {
        var tables = new List<OverviewTable>();
        List<string[]> blocks = [.. ruleIds.Chunk(columnsPerTable)];
        for (var b = 0; b < blocks.Count; b++)
        {
            var last = b == blocks.Count - 1;
            var block = blocks[b];
            string[] light = all ? [] : [""];
            string[] columns = [.. light, "PR", "Title", "Author", .. block.Select(id => id + Mark(rules, id)), .. last ? new[] { "Findings", "USD" } : []];
            var cells = new List<string[]>();
            foreach (var row in rows)
            {
                cells.Add(
                [
                    .. all ? Array.Empty<string>() : [Symbol(row.Findings.Min(f => f.Severity))],
                    "#" + Id(row.Id), (row.Review?.Title ?? "") + (row.IsNew ? " (new)" : ""), row.Review?.Author ?? "",
                    .. block.Select(id => Text(row.Cells[id])),
                    .. last ? new[] { Findings(row), RowCost(row) } : [],
                ]);
            }

            cells.Add([.. light, "Hits", "", "", .. block.Select(id => Hit(category.Rows, id)), .. last ? Totals(category.Rows) : []]);
            string?[] lead = [.. light.Select(_ => (string?)null), null, null, null];
            string?[] ruleColumns = [.. lead, .. block, .. last ? new string?[] { null, null } : []];
            int?[] pullRequests = [.. rows.Select(r => (int?)r.Id), null];
            tables.Add(new OverviewTable(b == 0 ? Title(category) : "", columns, cells, null, ruleColumns, pullRequests));
        }

        return tables;
    }

    internal static string Title(CategoryData category)
    {
        var findings = category.Rows.Sum(r => r.Findings.Count);
        return category.Name + " · " + Count(category.Rules.Count, "rule") + " · " + Count(findings, "finding")
            + " in " + Count(category.Rows.Count(r => r.Group <= Group.Minor), "pull request");
    }

    internal static string Hit(IReadOnlyList<Row> rows, string ruleId)
    {
        var checkedRows = rows.Count(r => r.Cells[ruleId].Kind is CellKind.Checked or CellKind.Finding);
        var hit = rows.Count(r => r.Cells[ruleId].Kind == CellKind.Finding);
        return string.Create(CultureInfo.InvariantCulture, $"{hit} / {checkedRows}");
    }

    internal static string[] Totals(IReadOnlyList<Row> rows) =>
    [
        string.Create(CultureInfo.InvariantCulture, $"{rows.Sum(r => r.Findings.Count)} in {rows.Count(r => r.Group <= Group.Minor)} of {rows.Count} PRs"),
        CostText.Short(Cost(rows), Unpriced(rows)),
    ];

    internal static string Status(IReadOnlyList<Row> rows)
    {
        var withFindings = rows.Count(r => r.Group <= Group.Minor);
        return string.Join(" · ", new[]
        {
            withFindings > 0 ? Count(withFindings, "pull request") + " with findings" : null,
            Part(rows, Group.Clean, "clean"),
            Part(rows, Group.NoRuleApplies, "no rule applies"),
            Part(rows, Group.Error, rows.Count(r => r.Group == Group.Error) == 1 ? "error" : "errors"),
            Part(rows, Group.NotReviewed, "not reviewed"),
        }.OfType<string>());
    }

    internal static string Mark(IReadOnlyDictionary<string, OverviewRule> rules, string ruleId) =>
        rules.TryGetValue(ruleId, out var rule) && rule.Status == RuleStatus.Observe ? " ᵒ" : "";

    /// <summary>Cost cell of a row: "0.412", "0.412 + 1 call without price", "?" for a review saved without runs and
    /// cost, empty without review.</summary>
    internal static string RowCost(Row row) =>
        row.Review is null ? ""
        : row.Review.Runs is null && row.Review.CostUsd is null ? "?"
        : CostText.Short(row.CostUsd ?? 0m, row.Unpriced);

    internal static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    internal static string Count(int count, string noun) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} {noun}{(count == 1 ? "" : "s")}");

    /// <summary>Text of a row without findings in the column "Findings"; null when it has findings.</summary>
    internal static string? Outcome(Row row) => row.Group switch
    {
        Group.NotReviewed => "not reviewed",
        Group.Clean => "clean",
        Group.NoRuleApplies => "no rule applies",
        Group.Error => "error: " + string.Join("; ", row.Errors),
        _ => null,
    };

    private static decimal Cost(IReadOnlyList<Row> rows) => rows.Where(r => r.Review is not null).Sum(r => r.CostUsd ?? 0m);

    private static int Unpriced(IReadOnlyList<Row> rows) => rows.Where(r => r.Review is not null).Sum(r => r.Unpriced);

    private static string Text(Cell cell) => cell.Kind switch
    {
        CellKind.NotInRun => "",
        CellKind.NotApplicable => "–",
        CellKind.Checked => "✓",
        CellKind.Error => "×",
        _ => string.Create(CultureInfo.InvariantCulture, $"{Symbol(cell.Worst ?? Severity.Minor)} {cell.Findings.Count}") + New(cell.New),
    };

    private static string New(int count) => count > 0 ? string.Create(CultureInfo.InvariantCulture, $" (+{count} new)") : "";

    private static string Findings(Row row) => Outcome(row) ?? string.Join(" · ", row.Findings.GroupBy(f => f.Severity).OrderBy(g => g.Key)
        .Select(g => string.Create(CultureInfo.InvariantCulture, $"{Symbol(g.Key)} {g.Count()}")));

    private static string Clip(string title) => title.Length <= NarrowTitleLength ? title : title[..(NarrowTitleLength - 1)].TrimEnd() + "…";

    private static string Name(Row row) => "#" + Id(row.Id) + " " + (row.Review?.Title ?? "");

    private static string? Part(IReadOnlyList<Row> rows, Group group, string text)
    {
        var count = rows.Count(r => r.Group == group);
        return count == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"{count} {text}");
    }

    private static void AddNote(List<string> notes, string label, IEnumerable<string> items)
    {
        var list = items.ToList();
        if (list.Count > 0)
        {
            notes.Add(label + " " + string.Join(", ", list));
        }
    }
}

/// <summary>Keeps the last overview per selection next to the saved reviews: <c>&lt;repository&gt;-overview.json</c>,
/// and the page of the last overview: <c>&lt;repository&gt;-overview.html</c>.</summary>
public static class OverviewStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string PathOf(string folder, string repositoryUrl) =>
        Path.Join(folder, CacheLayout.Key(new Uri(repositoryUrl)) + "-overview.json");

    /// <summary>File of the HTML page; every overview of the repository replaces it.</summary>
    public static string PagePathOf(string folder, string repositoryUrl) =>
        Path.ChangeExtension(PathOf(folder, repositoryUrl), ".html");

    public static string SavePage(string folder, string repositoryUrl, string html)
    {
        var file = Path.GetFullPath(PagePathOf(folder, repositoryUrl));
        Directory.CreateDirectory(folder);
        File.WriteAllText(file, html);
        return file;
    }

    /// <summary>The last snapshot of <paramref name="selection"/>, or null when there is none (or the file is unreadable).</summary>
    public static OverviewSnapshot? Load(string folder, string repositoryUrl, string selection)
    {
        var all = Read(PathOf(folder, repositoryUrl));
        return all.TryGetValue(selection, out var snapshot) ? snapshot : null;
    }

    public static void Save(string folder, string repositoryUrl, string selection, OverviewSnapshot snapshot)
    {
        var file = PathOf(folder, repositoryUrl);
        var all = Read(file);
        all[selection] = snapshot;
        Directory.CreateDirectory(folder);
        File.WriteAllText(file, JsonSerializer.Serialize(all, Options));
    }

    private static Dictionary<string, OverviewSnapshot> Read(string file)
    {
        if (!File.Exists(file))
        {
            return new Dictionary<string, OverviewSnapshot>(StringComparer.Ordinal);
        }

        try
        {
            var read = JsonSerializer.Deserialize<Dictionary<string, OverviewSnapshot>>(File.ReadAllText(file), Options);
            return read is null
                ? new Dictionary<string, OverviewSnapshot>(StringComparer.Ordinal)
                : new Dictionary<string, OverviewSnapshot>(read, StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            // A damaged file only loses the "new" marks.
            return new Dictionary<string, OverviewSnapshot>(StringComparer.Ordinal);
        }
    }
}
