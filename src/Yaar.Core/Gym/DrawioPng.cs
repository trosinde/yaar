using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Yaar.Core.Gym;

/// <summary>Reads the draw.io diagram that a PNG carries when it was exported with "Include a copy of my diagram" (change
/// add-drawio-review) and says as text what it shows: one line per shape and per connection, sorted, without positions, so moving a
/// box changes nothing. No picture recognition and no model.</summary>
public static partial class DrawioPng
{
    /// <summary>A larger picture, or a diagram that unpacks to more, is not read.</summary>
    public const int MaxBytes = 20 * 1024 * 1024;

    /// <summary>Lines of a diagram the model gets; the rest is named by its number.</summary>
    public const int MaxLines = 400;

    /// <summary>First line of every description.</summary>
    public const string Title = "draw.io diagram stored in this picture, as text";

    public const string Unreadable = "picture with a draw.io diagram that cannot be read";

    public const string NoDiagram = "picture without a draw.io diagram; its content cannot be read";

    private const string NoText = "no text";

    /// <summary>A longer label is prose and is cut.</summary>
    private const int MaxLabel = 300;

    private static readonly string[] _shapes = ["ellipse", "rhombus", "triangle", "swimlane", "text", "image", "group"];

    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static bool IsPicture(string? path) => path is not null && path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

    /// <summary>The diagram as text; <see cref="Unreadable"/> when there is one that cannot be read; null when the picture has
    /// none. Never throws for a damaged file.</summary>
    public static string? Describe(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);
        try
        {
            return Embedded(png) is { } xml ? Text(xml) : null;
        }
        catch (Exception ex) when (ex is XmlException or InvalidDataException or FormatException or ArgumentException or InvalidOperationException)
        {
            return Unreadable;
        }
    }

    /// <summary>The XML in the text chunk <c>mxfile</c> (older files: <c>mxGraphModel</c>), or null.</summary>
    private static string? Embedded(byte[] png)
    {
        if (png.Length < Signature.Length || !png.AsSpan(0, Signature.Length).SequenceEqual(Signature))
        {
            return null;
        }

        var at = Signature.Length;
        while (at + 12 <= png.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at));
            if (length > png.Length - at - 12)
            {
                return null;
            }

            var type = Encoding.ASCII.GetString(png, at + 4, 4);
            var data = png.AsSpan(at + 8, (int)length);
            if (type is "tEXt" or "zTXt" or "iTXt" && Value(type, data) is { } text)
            {
                return Decoded(text);
            }

            at += (int)length + 12;
        }

        return null;
    }

    private static string? Value(string type, ReadOnlySpan<byte> data)
    {
        var end = data.IndexOf((byte)0);
        if (end < 0 || Encoding.Latin1.GetString(data[..end]) is not ("mxfile" or "mxGraphModel"))
        {
            return null;
        }

        var rest = data[(end + 1)..];
        if (type == "tEXt")
        {
            return Encoding.UTF8.GetString(rest);
        }

        if (type == "zTXt")
        {
            return rest.Length < 1 ? throw new InvalidDataException("empty text") : Encoding.UTF8.GetString(Inflate(rest[1..]));
        }

        // iTXt: compression flag, method, language and translated keyword, both ended by a zero.
        if (rest.Length < 2)
        {
            throw new InvalidDataException("empty text");
        }

        var packed = rest[0] == 1;
        var body = rest[2..];
        for (var i = 0; i < 2; i++)
        {
            body = body[(body.IndexOf((byte)0) + 1)..];
        }

        return Encoding.UTF8.GetString(packed ? Inflate(body) : body.ToArray());
    }

    /// <summary>draw.io writes the XML URL-encoded; some writers use <c>+</c> for a space.</summary>
    private static string Decoded(string text) => text.TrimStart().StartsWith('%') ? Uri.UnescapeDataString(text.Replace('+', ' ')) : text;

    /// <summary>Unpacks zlib data, or raw deflate data as older draw.io versions write it.</summary>
    private static byte[] Inflate(ReadOnlySpan<byte> data)
    {
        var bytes = data.ToArray();
        try
        {
            using var zlib = new ZLibStream(new MemoryStream(bytes), CompressionMode.Decompress);
            return Limited(zlib);
        }
        catch (InvalidDataException) when (bytes.Length > 0)
        {
            using var deflate = new DeflateStream(new MemoryStream(bytes), CompressionMode.Decompress);
            return Limited(deflate);
        }
    }

    private static byte[] Limited(Stream stream)
    {
        using var result = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (result.Length + read > MaxBytes)
            {
                throw new FormatException("the diagram is too large");
            }

            result.Write(buffer, 0, read);
        }

        return result.ToArray();
    }

    private static XElement Parse(string xml)
    {
        // The file comes from a pull request: no DTD, no external parts, a limit for the size.
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxBytes };
        using var reader = XmlReader.Create(new StringReader(xml), settings);
        return XElement.Load(reader);
    }

    private static string Text(string xml)
    {
        var root = Parse(xml);
        var lines = new List<string> { Title };
        if (root.Name.LocalName == "mxGraphModel")
        {
            Page(root, lines);
        }
        else
        {
            foreach (var page in root.Elements("diagram"))
            {
                lines.Add("page [" + Plain((string?)page.Attribute("name")) + "]");
                Page(page.Element("mxGraphModel") ?? Packed(page.Value), lines);
            }
        }

        if (lines.Count > MaxLines)
        {
            var left = lines.Count - MaxLines;
            lines.RemoveRange(MaxLines, left);
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"({left} more lines not shown)"));
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>A compressed page: Base64 of raw deflate data of the URL-encoded XML.</summary>
    private static XElement? Packed(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        using var deflate = new DeflateStream(new MemoryStream(Convert.FromBase64String(content.Trim())), CompressionMode.Decompress);
        return Parse(Uri.UnescapeDataString(Encoding.UTF8.GetString(Limited(deflate))));
    }

    private sealed record Cell(string Id, string? Parent, string Label, string Style, bool IsShape, bool IsLine, string? Source, string? Target);

    private static void Page(XElement? model, List<string> lines)
    {
        var cells = new Dictionary<string, Cell>(StringComparer.Ordinal);
        foreach (var element in model?.Element("root")?.Elements() ?? [])
        {
            if (Read(element) is { } cell)
            {
                cells.TryAdd(cell.Id, cell);
            }
        }

        // A label that was moved along a line is a cell of its own below the line.
        var onLine = cells.Values.Where(c => c.IsShape && c.Label.Length > 0 && Of(c.Parent) is { IsLine: true })
            .ToLookup(c => c.Parent!, c => c.Label, StringComparer.Ordinal);
        var used = cells.Values.Where(c => c.IsLine).SelectMany(c => new[] { c.Source, c.Target }).OfType<string>().ToHashSet(StringComparer.Ordinal);

        lines.AddRange(cells.Values
            .Where(c => c.IsShape && Of(c.Parent) is not { IsLine: true } && (c.Label.Length > 0 || used.Contains(c.Id)))
            .Select(c => "  " + Kind(c.Style) + " [" + Name(c) + "]" + (Of(c.Parent) is { IsShape: true, Label.Length: > 0 } box ? " in [" + box.Label + "]" : ""))
            .Order(StringComparer.Ordinal));
        // A line that ends nowhere and says nothing is decoration.
        lines.AddRange(cells.Values.Where(c => c.IsLine && (Of(c.Source) is not null || Of(c.Target) is not null || c.Label.Length > 0 || onLine.Contains(c.Id))).Select(line =>
        {
            var texts = new[] { line.Label }.Concat(onLine[line.Id].Order(StringComparer.Ordinal)).Where(t => t.Length > 0).ToList();
            return "  connection [" + End(line.Source) + "] " + Arrow(line.Style) + " [" + End(line.Target) + "]"
                + (Styles(line.Style).GetValueOrDefault("dashed") == "1" ? " dashed" : "")
                + (texts.Count > 0 ? ": " + string.Join(" / ", texts) : "");
        }).Order(StringComparer.Ordinal));

        Cell? Of(string? id) => id is null ? null : cells.GetValueOrDefault(id);
        string End(string? id) => Of(id) is { } cell ? Name(cell) : "open end";
        static string Name(Cell cell) => cell.Label.Length > 0 ? cell.Label : NoText;
    }

    /// <summary>An <c>mxCell</c>, or an <c>object</c> or <c>UserObject</c> around one that holds label and own properties.</summary>
    private static Cell? Read(XElement element)
    {
        var cell = element.Name.LocalName == "mxCell" ? element : element.Element("mxCell");
        if (cell is null || (string?)element.Attribute("id") is not { } id)
        {
            return null;
        }

        var label = (string?)element.Attribute(ReferenceEquals(cell, element) ? "value" : "label") ?? "";
        if ((string?)element.Attribute("placeholders") == "1")
        {
            label = Placeholder().Replace(label, m => element.Attributes().FirstOrDefault(a => a.Name.LocalName == m.Groups[1].Value)?.Value ?? m.Value);
        }

        var style = (string?)cell.Attribute("style") ?? "";
        return new Cell(id, (string?)cell.Attribute("parent"), Plain(label, Styles(style).GetValueOrDefault("html") == "1"), style,
            (string?)cell.Attribute("vertex") == "1", (string?)cell.Attribute("edge") == "1", (string?)cell.Attribute("source"), (string?)cell.Attribute("target"));
    }

    /// <summary>The text of a label on one line, without HTML when the shape uses it. Brackets mark names in the description, so they
    /// become round.</summary>
    private static string Plain(string? label, bool html = false)
    {
        var text = html ? WebUtility.HtmlDecode(Tag().Replace(label ?? "", " ")) : label ?? "";
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Replace('[', '(').Replace(']', ')');
        return text.Length > MaxLabel ? text[..MaxLabel] + "…" : text;
    }

    private static Dictionary<string, string> Styles(string style)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in style.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var at = part.IndexOf('=', StringComparison.Ordinal);
            result[at < 0 ? part : part[..at]] = at < 0 ? "" : part[(at + 1)..];
        }

        return result;
    }

    /// <summary>"cylinder3", "ellipse", "swimlane"; a plain rectangle is a "box".</summary>
    private static string Kind(string style)
    {
        var styles = Styles(style);
        var kind = styles.GetValueOrDefault("shape") is { Length: > 0 } shape ? shape
            : _shapes.FirstOrDefault(styles.ContainsKey) ?? "box";
        return KindName().IsMatch(kind) ? kind : "shape";
    }

    /// <summary>Without a style draw.io draws a head at the end only.</summary>
    private static string Arrow(string style)
    {
        var styles = Styles(style);
        var start = styles.GetValueOrDefault("startArrow", "none") is not ("none" or "");
        var end = styles.GetValueOrDefault("endArrow", "classic") is not ("none" or "");
        return (start, end) switch
        {
            (true, true) => "<->",
            (true, false) => "<-",
            (false, true) => "->",
            _ => "--",
        };
    }

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    [GeneratedRegex("%([A-Za-z_][A-Za-z0-9_.-]*)%", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_.]{0,60}$", RegexOptions.CultureInvariant)]
    private static partial Regex KindName();
}
