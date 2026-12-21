using System.Globalization;
using System.Text.RegularExpressions;
using Yaar.Application;

namespace Yaar.Manager.Core;

/// <summary>The text after an edit and the selection in it; a selection of length 0 is the cursor.</summary>
public sealed record TextEdit(string Text, int SelectionStart, int SelectionLength = 0);

/// <summary>What the buttons and keys of the Markdown editor do to the text (change change-finding-decision-area, D7):
/// Link, Bold, List and Code on the selected text, a list that goes on with Enter, an address pasted over selected text.
/// The control only applies the result, so it is tested here; YAAR Web's <c>comment-editor.js</c> does the same.</summary>
public static partial class MarkdownEditing
{
    [GeneratedRegex(@"^(\s*)([-*]|\d+\.) (.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex ListLine();

    /// <summary>"Link" (Ctrl+K): the selected text becomes <c>[text]()</c> with the cursor where the address goes; without a
    /// selection <c>[]()</c> with the cursor in the brackets.</summary>
    public static TextEdit Link(string text, int start, int length)
    {
        var (before, selected, after) = Split(text, start, length);
        return selected.Length == 0
            ? new TextEdit(before + "[]()" + after, before.Length + 1)
            : new TextEdit(before + "[" + selected + "]()" + after, before.Length + selected.Length + 3);
    }

    /// <summary>"Bold" (Ctrl+B): <c>**text**</c>, the text stays selected; without a selection the cursor goes between the
    /// marks.</summary>
    public static TextEdit Bold(string text, int start, int length)
    {
        var (before, selected, after) = Split(text, start, length);
        return new TextEdit(before + "**" + selected + "**" + after, before.Length + 2, selected.Length);
    }

    /// <summary>"Code": a selection on one line becomes <c>`code`</c>, one of several lines a code block; without a
    /// selection the cursor goes between two backticks.</summary>
    public static TextEdit Code(string text, int start, int length)
    {
        var (before, selected, after) = Split(text, start, length);
        if (!selected.Contains('\n', StringComparison.Ordinal))
        {
            return new TextEdit(before + "`" + selected + "`" + after, before.Length + 1, selected.Length);
        }

        var open = (before.Length == 0 || before.EndsWith('\n') ? "" : "\n") + "```\n";
        var close = (selected.EndsWith('\n') ? "" : "\n") + "```" + (after.StartsWith('\n') || after.Length == 0 ? "" : "\n");
        return new TextEdit(before + open + selected + close + after, before.Length + open.Length, selected.Length);
    }

    /// <summary>"List": every line of the selection, or the line of the cursor, starts with "- "; lines that are entries
    /// already stay as they are.</summary>
    public static TextEdit List(string text, int start, int length)
    {
        ArgumentNullException.ThrowIfNull(text);
        (start, length) = Clamp(text, start, length);
        var first = start == 0 ? 0 : text.LastIndexOf('\n', start - 1) + 1;
        var end = text.IndexOf('\n', start + length);
        end = end < 0 ? text.Length : end;
        var lines = text[first..end].Split('\n').Select(l => ListLine().IsMatch(l) || l.Trim().Length == 0 && length > 0 ? l : "- " + l).ToList();
        var middle = string.Join('\n', lines);
        return new TextEdit(text[..first] + middle + text[end..], length == 0 ? first + middle.Length : first, length == 0 ? 0 : middle.Length);
    }

    /// <summary>Enter at the end of a list entry starts the next one ("- ", "* " or the next number); Enter on an empty entry
    /// ends the list. Null when the line is no entry: then Enter is a plain line break.</summary>
    public static TextEdit? ContinueList(string text, int caret)
    {
        ArgumentNullException.ThrowIfNull(text);
        caret = Math.Clamp(caret, 0, text.Length);
        var lineStart = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
        var lineEnd = text.IndexOf('\n', caret);
        lineEnd = lineEnd < 0 ? text.Length : lineEnd;
        if (caret != lineEnd || ListLine().Match(text[lineStart..lineEnd]) is not { Success: true } entry)
        {
            return null;
        }

        if (entry.Groups[3].Value.Trim().Length == 0)
        {
            return new TextEdit(text[..lineStart] + text[lineEnd..], lineStart);
        }

        var marker = entry.Groups[2].Value;
        var next = marker.EndsWith('.') && int.TryParse(marker[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? (number + 1).ToString(CultureInfo.InvariantCulture) + "."
            : marker;
        var insert = "\n" + entry.Groups[1].Value + next + " ";
        return new TextEdit(text[..caret] + insert + text[caret..], caret + insert.Length);
    }

    /// <summary>An <c>http</c> or <c>https</c> address pasted over selected text makes <c>[text](address)</c>; null when the
    /// paste is something else or nothing is selected: then it is pasted as it is.</summary>
    public static TextEdit? PasteAddress(string text, int start, int length, string? pasted)
    {
        var address = (pasted ?? "").Trim();
        var (before, selected, after) = Split(text, start, length);
        if (selected.Length == 0 || selected.Contains('\n', StringComparison.Ordinal) || address.Any(char.IsWhiteSpace)
            || !CommentMarkdown.IsAllowedLink(address))
        {
            return null;
        }

        var link = "[" + selected + "](" + address + ")";
        return new TextEdit(before + link + after, before.Length + link.Length);
    }

    private static (string Before, string Selected, string After) Split(string text, int start, int length)
    {
        ArgumentNullException.ThrowIfNull(text);
        (start, length) = Clamp(text, start, length);
        return (text[..start], text.Substring(start, length), text[(start + length)..]);
    }

    private static (int Start, int Length) Clamp(string text, int start, int length)
    {
        start = Math.Clamp(start, 0, text.Length);
        return (start, Math.Clamp(length, 0, text.Length - start));
    }
}
