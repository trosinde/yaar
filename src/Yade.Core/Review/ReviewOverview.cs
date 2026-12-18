using System.Globalization;
using System.Text.Json;
using Yade.Core.Cache;

namespace Yade.Core.Review;

/// <summary>One table of an overview: column titles and rows of cell texts.</summary>
public sealed record OverviewTable(IReadOnlyList<string> Columns, IReadOnlyList<string[]> Rows);

/// <summary>What <c>yade review overview</c> prints: a header line, an optional status line, one or more tables
/// (blocks of at most <see cref="ReviewOverview.RuleColumnsPerTable"/> rule columns), notes and a legend.</summary>
public sealed record OverviewView(
    string Header, string? Status, IReadOnlyList<OverviewTable> Tables, IReadOnlyList<string> Notes, string Legend);

/// <summary>Pull requests and findings of the last overview of one selection, to mark what is new.</summary>
public sealed record OverviewSnapshot(IReadOnlyList<int> PullRequests, IReadOnlyList<string> Findings);

/// <summary>Matrix of pull requests (rows) and rules (columns) from saved reviews, without a model call
/// (change add-review-batch-skill, decision 41). By default only what needs attention; <c>all</c> the full matrix.</summary>
public static class ReviewOverview
{
    public const int RuleColumnsPerTable = 8;

    private enum Group
    {
        Critical,
        Major,
        Minor,
        Clean,
        NoRuleApplies,
        Error,
        NotReviewed,
    }

    private enum CellKind
    {
        NotInRun,
        NotApplicable,
        Checked,
        Finding,
        Error,
    }

    private sealed record Cell(CellKind Kind, int Findings, int New, Severity? Worst);

    private sealed record Row(int Id, ReviewResult? Review, Dictionary<string, Cell> Cells, Group Group, bool IsNew);

    /// <summary>Builds the view. <paramref name="reviews"/> holds one entry per pull request asked for, null when it was
    /// never reviewed. <paramref name="statuses"/> marks observe rules with <c>ᵒ</c>. <paramref name="previous"/> is the
    /// last overview of the same selection (null: nothing is marked new). Returns the view and the snapshot to keep.</summary>
    public static (OverviewView View, OverviewSnapshot Snapshot) Build(
        string repositoryName,
        IReadOnlyList<(int PullRequest, ReviewResult? Review)> reviews,
        IReadOnlyDictionary<string, RuleStatus> statuses,
        OverviewSnapshot? previous,
        bool all,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(reviews);
        ArgumentNullException.ThrowIfNull(statuses);
        var knownFindings = previous is null ? null : new HashSet<string>(previous.Findings, StringComparer.Ordinal);
        var knownPrs = previous?.PullRequests.ToHashSet();
        var ruleIds = reviews.Where(r => r.Review is not null).SelectMany(r => r.Review!.Rules)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

        var rows = reviews.DistinctBy(r => r.PullRequest)
            .Select(r => ToRow(r.PullRequest, r.Review, ruleIds, knownFindings, knownPrs))
            .OrderBy(r => r.Group).ThenBy(r => r.Id)
            .ToList();
        var snapshot = new OverviewSnapshot(
            rows.Where(r => r.Review is not null).Select(r => r.Id).Order().ToList(),
            rows.Where(r => r.Review is not null).SelectMany(r => r.Review!.Findings.Select(f => Key(r.Id, f))).Order(StringComparer.Ordinal).ToList());

        var reviewed = rows.Where(r => r.Review is not null).ToList();
        var totalCost = reviewed.All(r => r.Review!.CostUsd is not null) ? reviewed.Sum(r => r.Review!.CostUsd!.Value) : (decimal?)null;
        var selections = reviewed.Select(r => r.Review!.Selection).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        var header = string.Join(" · ", new[]
        {
            "Review overview",
            repositoryName,
            selections.Count switch { 0 => null, 1 => selections[0], _ => "mixed selections" },
            Count(rows.Count, "pull request"),
            Count(ruleIds.Count, "rule"),
            Usd(totalCost) + " USD",
            now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        }.OfType<string>());

        var findingRows = rows.Where(r => r.Group <= Group.Minor).ToList();
        var shownRows = all ? rows : findingRows;
        var shownRules = all ? ruleIds : ruleIds.Where(id => findingRows.Any(r => r.Cells[id].Kind == CellKind.Finding)).ToList();
        IReadOnlyList<OverviewTable> tables = shownRows.Count == 0 || (!all && shownRules.Count == 0)
            ? []
            : Tables(shownRows, shownRules, statuses, all, Hits(rows, shownRules), Totals(rows, totalCost));

        var notes = new List<string>();
        string? status = null;
        if (!all)
        {
            status = string.Join(" · ", new[]
            {
                findingRows.Count > 0 ? Count(findingRows.Count, "pull request") + " with findings" : null,
                Part(rows, Group.Clean, "clean"),
                Part(rows, Group.NoRuleApplies, "no rule applies"),
                Part(rows, Group.Error, rows.Count(r => r.Group == Group.Error) == 1 ? "error" : "errors"),
                Part(rows, Group.NotReviewed, "not reviewed"),
            }.OfType<string>());
            if (findingRows.Count == 0)
            {
                notes.Add("No findings.");
            }

            AddNote(notes, "✓ Clean:", rows.Where(r => r.Group == Group.Clean).Select(Name));
            AddNote(notes, "– No rule applies:", rows.Where(r => r.Group == Group.NoRuleApplies).Select(Name));
            foreach (var row in rows.Where(r => r.Group == Group.Error))
            {
                notes.Add("× Error: " + Name(row) + " – " + string.Join("; ", row.Review!.Errors));
            }

            AddNote(notes, "Not reviewed:", rows.Where(r => r.Group == Group.NotReviewed).Select(r => "#" + Id(r.Id)));
            var silent = ruleIds.Except(shownRules, StringComparer.Ordinal).Select(id => id + " " + Hit(rows, id)).ToList();
            if (silent.Count > 0)
            {
                notes.Add("○ Rules without a hit: " + string.Join(" · ", silent));
            }
        }
        else
        {
            AddNote(notes, "Not reviewed:", rows.Where(r => r.Group == Group.NotReviewed).Select(r => "#" + Id(r.Id)));
        }

        var legend = "✓ nothing found · – no file for the rule · 🔴 critical 🟡 major ⚪ minor with the number of findings · × not run"
            + " · ᵒ observe, posted only with approval · hits = pull requests with a finding / pull requests checked"
            + (all ? "" : " · full matrix: --all");
        return (new OverviewView(header, status, tables, notes, legend), snapshot);
    }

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

    private static Row ToRow(int id, ReviewResult? review, List<string> ruleIds, HashSet<string>? knownFindings, HashSet<int>? knownPrs)
    {
        if (review is null)
        {
            return new Row(id, null, ruleIds.ToDictionary(r => r, _ => new Cell(CellKind.NotInRun, 0, 0, null), StringComparer.Ordinal),
                Group.NotReviewed, false);
        }

        var cells = ruleIds.ToDictionary(r => r, r => CellOf(id, review, r, knownFindings), StringComparer.Ordinal);
        var worst = review.Findings.Count > 0 ? review.Findings.Min(f => f.Severity) : (Severity?)null;
        var group = worst switch
        {
            Severity.Critical => Group.Critical,
            Severity.Major => Group.Major,
            Severity.Minor => Group.Minor,
            _ when review.Errors.Count > 0 => Group.Error,
            _ when cells.Values.Any(c => c.Kind == CellKind.Checked) => Group.Clean,
            _ => Group.NoRuleApplies,
        };
        return new Row(id, review, cells, group, knownPrs is not null && !knownPrs.Contains(id));
    }

    private static Cell CellOf(int id, ReviewResult review, string ruleId, HashSet<string>? knownFindings)
    {
        if (!review.Rules.Contains(ruleId, StringComparer.Ordinal))
        {
            return new Cell(CellKind.NotInRun, 0, 0, null);
        }

        var findings = review.Findings.Where(f => f.RuleId == ruleId).ToList();
        var fresh = knownFindings is null ? 0 : findings.Count(f => !knownFindings.Contains(Key(id, f)));
        var worst = findings.Count > 0 ? findings.Min(f => f.Severity) : (Severity?)null;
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
        return new Cell(kind, findings.Count, fresh, worst);
    }

    private static List<OverviewTable> Tables(
        List<Row> rows, List<string> rules, IReadOnlyDictionary<string, RuleStatus> statuses, bool all, string[] hits, string[] totals)
    {
        var tables = new List<OverviewTable>();
        List<string[]> blocks = rules.Count == 0 ? [[]] : [.. rules.Chunk(RuleColumnsPerTable)];
        for (var b = 0; b < blocks.Count; b++)
        {
            var last = b == blocks.Count - 1;
            var block = blocks[b];
            var columns = new List<string>();
            if (!all)
            {
                columns.Add("");
            }

            columns.AddRange(["PR", "Title", "Author"]);
            columns.AddRange(block.Select(id => statuses.TryGetValue(id, out var s) && s == RuleStatus.Observe ? id + " ᵒ" : id));
            if (last)
            {
                columns.AddRange(["Findings", "USD"]);
            }

            var cells = rows.Select(row =>
            {
                var cellsOfRow = new List<string>();
                if (!all)
                {
                    cellsOfRow.Add(Symbol(row.Review!.Findings.Min(f => f.Severity)));
                }

                cellsOfRow.AddRange(["#" + Id(row.Id), Title(row), row.Review?.Author ?? ""]);
                cellsOfRow.AddRange(block.Select(id => Text(row.Cells[id])));
                if (last)
                {
                    cellsOfRow.AddRange([Findings(row), row.Review is null ? "" : Usd(row.Review.CostUsd)]);
                }

                return cellsOfRow.ToArray();
            }).ToList();

            var footer = new List<string>();
            if (!all)
            {
                footer.Add("");
            }

            footer.AddRange(["Hits", "", ""]);
            var offset = rules.IndexOf(block.FirstOrDefault() ?? "");
            footer.AddRange(block.Select((_, i) => hits[offset + i]));
            if (last)
            {
                footer.AddRange(totals);
            }

            cells.Add([.. footer]);
            tables.Add(new OverviewTable(columns, cells));
        }

        return tables;
    }

    private static string[] Hits(List<Row> rows, List<string> rules) => rules.Select(id => Hit(rows, id)).ToArray();

    private static string Hit(List<Row> rows, string ruleId)
    {
        var checkedRows = rows.Count(r => r.Cells.TryGetValue(ruleId, out var c) && c.Kind is CellKind.Checked or CellKind.Finding);
        var hit = rows.Count(r => r.Cells.TryGetValue(ruleId, out var c) && c.Kind == CellKind.Finding);
        return string.Create(CultureInfo.InvariantCulture, $"{hit} / {checkedRows}");
    }

    private static string[] Totals(List<Row> rows, decimal? cost)
    {
        var findings = rows.Sum(r => r.Review?.Findings.Count ?? 0);
        var withFindings = rows.Count(r => r.Group <= Group.Minor);
        return [string.Create(CultureInfo.InvariantCulture, $"{findings} in {withFindings} of {rows.Count} PRs"), Usd(cost)];
    }

    private static string Text(Cell cell) => cell.Kind switch
    {
        CellKind.NotInRun => "",
        CellKind.NotApplicable => "–",
        CellKind.Checked => "✓",
        CellKind.Error => "×",
        _ => string.Create(CultureInfo.InvariantCulture, $"{Symbol(cell.Worst ?? Severity.Minor)} {cell.Findings}")
            + (cell.New > 0 ? string.Create(CultureInfo.InvariantCulture, $" (+{cell.New} new)") : ""),
    };

    private static string Findings(Row row) => row.Group switch
    {
        Group.NotReviewed => "not reviewed",
        Group.Clean => "clean",
        Group.NoRuleApplies => "no rule applies",
        Group.Error => "error: " + string.Join("; ", row.Review!.Errors),
        _ => string.Join(" · ", row.Review!.Findings.GroupBy(f => f.Severity).OrderBy(g => g.Key)
            .Select(g => string.Create(CultureInfo.InvariantCulture, $"{Symbol(g.Key)} {g.Count()}"))),
    };

    private static string Title(Row row) => (row.Review?.Title ?? "") + (row.IsNew ? " (new)" : "");

    private static string Name(Row row) => "#" + Id(row.Id) + " " + (row.Review?.Title ?? "");

    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    private static string Usd(decimal? cost) => cost is { } c ? c.ToString("0.000", CultureInfo.InvariantCulture) : "?";

    private static string Count(int count, string noun) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} {noun}{(count == 1 ? "" : "s")}");

    private static string? Part(List<Row> rows, Group group, string text)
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

/// <summary>Keeps the last overview per selection next to the saved reviews: <c>&lt;repository&gt;-overview.json</c>.</summary>
public static class OverviewStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string PathOf(string folder, string repositoryUrl) =>
        Path.Join(folder, CacheLayout.Key(new Uri(repositoryUrl)) + "-overview.json");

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
