using System.Text;

namespace Yaar.Cli;

/// <summary>Writes through to the console and keeps the last lines for the diagnostic log.</summary>
internal sealed class TailWriter(TextWriter inner, int keep) : TextWriter
{
    private readonly Queue<string> _lines = new();
    private readonly StringBuilder _current = new();

    public override Encoding Encoding => inner.Encoding;

    /// <summary>The last lines written, the unfinished one included.</summary>
    public IReadOnlyList<string> Lines => [.. _lines, .. _current.Length > 0 ? new[] { _current.ToString() } : []];

    public override void Write(char value)
    {
        inner.Write(value);
        Track(value);
    }

    public override void Write(string? value)
    {
        inner.Write(value);
        foreach (var c in value ?? "")
        {
            Track(c);
        }
    }

    public override void Flush() => inner.Flush();

    private void Track(char value)
    {
        if (value == '\n')
        {
            _lines.Enqueue(_current.ToString().TrimEnd('\r'));
            _current.Clear();
            while (_lines.Count > keep)
            {
                _lines.Dequeue();
            }
        }
        else
        {
            _current.Append(value);
        }
    }
}
