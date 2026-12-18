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
            var widths = columns.Select((c, i) => rows.Select(r => r[i].Length).Prepend(c.Length).Max()).ToArray();
            var border = "+" + string.Concat(widths.Select(w => new string('-', w + 2) + "+"));
            output.WriteLine(border);
            output.WriteLine("| " + string.Join(" | ", columns.Select((c, i) => c.PadRight(widths[i]))) + " |");
            output.WriteLine(border);
            foreach (var row in rows)
            {
                output.WriteLine("| " + string.Join(" | ", row.Select((c, i) => c.PadRight(widths[i]))) + " |");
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

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");
}
