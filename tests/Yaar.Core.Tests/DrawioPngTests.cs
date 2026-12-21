using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Yaar.Core.Gym;

namespace Yaar.Core.Tests;

/// <summary>Synthetic PNG files with a draw.io diagram in the forms draw.io writes.</summary>
internal static class DiagramPng
{
    /// <summary>A diagram with the boxes "Order Worker" in "Shop" and "Orders", connected, and more cells in <paramref name="extra"/>.</summary>
    public static string Model(string extra = "", int x = 10) => $"""
        <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
        <mxCell id="shop" value="Shop" style="swimlane;html=1;" vertex="1" parent="1"/>
        <mxCell id="worker" value="&lt;b&gt;Order&lt;/b&gt;&lt;br&gt;Worker" style="rounded=0;html=1;" vertex="1" parent="shop"><mxGeometry x="{x}" as="geometry"/></mxCell>
        <mxCell id="orders" value="Orders" style="shape=cylinder3;html=1;" vertex="1" parent="1"/>
        <mxCell id="line" value="" style="html=1;" edge="1" parent="1" source="worker" target="orders"/>
        <mxCell id="label" value="writes" style="edgeLabel;html=1;" vertex="1" parent="line"/>
        {extra}</root></mxGraphModel>
        """;

    public static string File(string model) => "<mxfile><diagram name=\"Context\">" + model + "</diagram></mxfile>";

    public static byte[] Text(string xml, string keyword = "mxfile") => Png("tEXt", [.. Key(keyword), .. Encoding.UTF8.GetBytes(Uri.EscapeDataString(xml))]);

    public static byte[] Packed(string xml, bool zlib) =>
        Png("zTXt", [.. Key("mxGraphModel"), 0, .. Pack(Encoding.UTF8.GetBytes(Uri.EscapeDataString(xml)), zlib)]);

    public static byte[] Pack(byte[] data, bool zlib)
    {
        using var result = new MemoryStream();
        using (Stream stream = zlib ? new ZLibStream(result, CompressionMode.Compress) : new DeflateStream(result, CompressionMode.Compress))
        {
            stream.Write(data);
        }

        return result.ToArray();
    }

    public static byte[] Png(string type, byte[] data)
    {
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk("IHDR", new byte[13]);
        Chunk(type, data);
        Chunk("IEND", []);
        return png.ToArray();

        void Chunk(string name, byte[] content)
        {
            var length = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(length, content.Length);
            png.Write(length);
            png.Write(Encoding.ASCII.GetBytes(name));
            png.Write(content);
            png.Write(new byte[4]); // the checksum is not read
        }
    }

    private static byte[] Key(string keyword) => [.. Encoding.ASCII.GetBytes(keyword), 0];
}

public class DrawioPngTests
{
    private const string Shapes = "  box [Order Worker] in [Shop]\n  cylinder3 [Orders]\n  swimlane [Shop]\n  connection [Order Worker] -> [Orders]: writes\n";

    [Fact]
    public void Shapes_and_connections_are_described_as_text() =>
        Assert.Equal(DrawioPng.Title + "\npage [Context]\n" + Shapes, DrawioPng.Describe(DiagramPng.Text(DiagramPng.File(DiagramPng.Model()))));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Older_files_have_a_packed_model(bool zlib) =>
        Assert.Equal(DrawioPng.Title + "\n" + Shapes, DrawioPng.Describe(DiagramPng.Packed(DiagramPng.Model(), zlib)));

    [Fact]
    public void A_compressed_page_is_unpacked()
    {
        var page = Convert.ToBase64String(DiagramPng.Pack(Encoding.UTF8.GetBytes(Uri.EscapeDataString(DiagramPng.Model())), zlib: false));

        Assert.Equal(DrawioPng.Title + "\npage [Context]\n" + Shapes, DrawioPng.Describe(DiagramPng.Text(DiagramPng.File(page))));
    }

    [Fact]
    public void Arrow_heads_open_ends_and_own_properties_are_read()
    {
        const string extra = """
            <object id="c4" label="%c4Name% [%c4Type%]" c4Name="Billing" c4Type="System" placeholders="1"><mxCell style="html=1;" vertex="1" parent="1"/></object>
            <mxCell id="a" style="startArrow=classic;endArrow=classic;" edge="1" parent="1" source="orders" target="c4"/>
            <mxCell id="b" style="endArrow=none;dashed=1;" edge="1" parent="1" source="shop" target="c4"/>
            <mxCell id="c" value="later" edge="1" parent="1" source="c4"/>
            <mxCell id="decoration" edge="1" parent="1"/>
            """;

        var text = DrawioPng.Describe(DiagramPng.Text(DiagramPng.Model(extra), "mxGraphModel"))!;

        Assert.Contains("  box [Billing (System)]\n", text, StringComparison.Ordinal);
        Assert.Contains("  connection [Orders] <-> [Billing (System)]\n", text, StringComparison.Ordinal);
        Assert.Contains("  connection [Shop] -- [Billing (System)] dashed\n", text, StringComparison.Ordinal);
        Assert.Contains("  connection [Billing (System)] -> [open end]: later\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("[open end] -> [open end]", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Moving_a_box_changes_nothing() =>
        Assert.Equal(DrawioPng.Describe(DiagramPng.Text(DiagramPng.Model(x: 10))), DrawioPng.Describe(DiagramPng.Text(DiagramPng.Model(x: 500))));

    [Fact]
    public void A_picture_without_a_diagram_has_no_text()
    {
        Assert.Null(DrawioPng.Describe(DiagramPng.Png("tEXt", Encoding.ASCII.GetBytes("Software\0Paint"))));
        Assert.Null(DrawioPng.Describe([]));
        Assert.Null(DrawioPng.Describe([1, 2, 3, 4, 5, 6, 7, 8, 9]));
        Assert.Null(DrawioPng.Describe(DiagramPng.Text(DiagramPng.Model())[..40]));
    }

    [Theory]
    [InlineData("<mxfile><diagram")]
    [InlineData("<mxfile><diagram>no base64!</diagram></mxfile>")]
    [InlineData("<!DOCTYPE x [<!ENTITY e SYSTEM \"file:///etc/hosts\">]><mxfile><diagram>&e;</diagram></mxfile>")]
    public void A_damaged_diagram_says_so(string xml) => Assert.Equal(DrawioPng.Unreadable, DrawioPng.Describe(DiagramPng.Text(xml)));

    [Fact]
    public void A_diagram_that_unpacks_to_too_much_is_not_read() =>
        Assert.Equal(DrawioPng.Unreadable, DrawioPng.Describe(DiagramPng.Packed(new string(' ', DrawioPng.MaxBytes / 3 + 1), zlib: true)));

    [Fact]
    public void A_large_diagram_is_cut_and_says_how_much_is_left()
    {
        var boxes = string.Concat(Enumerable.Range(0, 500).Select(i => $"<mxCell id=\"n{i}\" value=\"Box {i}\" vertex=\"1\" parent=\"1\"/>"));

        var lines = DrawioPng.Describe(DiagramPng.Text(DiagramPng.Model(boxes)))!.TrimEnd('\n').Split('\n');

        Assert.Equal(DrawioPng.MaxLines + 1, lines.Length);
        Assert.Equal("(105 more lines not shown)", lines[^1]);
    }
}
