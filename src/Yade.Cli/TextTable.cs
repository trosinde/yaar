namespace Yade.Cli;

/// <summary>A table for people and agents: framed with aligned columns in a console, Markdown otherwise (agents render
/// Markdown as a table).</summary>
internal static class TextTable
{
    public static void Write(TextWriter output, IReadOnlyList<string> columns, IReadOnlyList<string[]> rows, bool aligned)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);
        if (aligned)
        {
            var widths = columns.Select((c, i) => rows.Select(r => Width(r[i])).Prepend(Width(c)).Max()).ToArray();
            var border = "+" + string.Concat(widths.Select(w => new string('-', w + 2) + "+"));
            output.WriteLine(border);
            output.WriteLine("| " + string.Join(" | ", columns.Select((c, i) => Pad(c, widths[i]))) + " |");
            output.WriteLine(border);
            foreach (var row in rows)
            {
                output.WriteLine("| " + string.Join(" | ", row.Select((c, i) => Pad(c, widths[i]))) + " |");
            }

            output.WriteLine(border);
            return;
        }

        output.WriteLine("| " + string.Join(" | ", columns.Select(Cell)) + " |");
        output.WriteLine("|" + string.Concat(columns.Select(_ => "---|")));
        foreach (var row in rows)
        {
            output.WriteLine("| " + string.Join(" | ", row.Select(Cell)) + " |");
        }
    }

    /// <summary>Columns the text takes in a console: emoji such as the severity circles take two.</summary>
    internal static int Width(string text) =>
        text.EnumerateRunes().Sum(r => r.Value >= 0x1F000 || r.Value is 0x26AA or 0x26AB ? 2 : 1);

    private static string Pad(string text, int width) => text + new string(' ', Math.Max(0, width - Width(text)));

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");
}
