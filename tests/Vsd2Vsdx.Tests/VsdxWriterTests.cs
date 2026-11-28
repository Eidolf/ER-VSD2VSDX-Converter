using System.IO.Compression;
using System.Xml.Linq;
using Vsd2Vsdx.Core.Model;
using Vsd2Vsdx.Core.Vsdx;

namespace Vsd2Vsdx.Tests;

public class VsdxWriterTests
{
    private static readonly XNamespace V = "http://schemas.microsoft.com/office/visio/2012/main";

    internal static Diagram SampleDiagram()
    {
        var d = new Diagram();
        d.Info.Title = "Test Ä";
        d.Info.Creator = "Unit Test";

        var p1 = new Page { Name = "Seite 1", Width = 11, Height = 8.5 };
        p1.Layers.Add(new Layer("Flowchart"));
        var box = new Shape { Name = "Box", X = 1, Y = 1, Width = 2, Height = 1 };
        box.Fill = new FillStyle { Color = new Rgb(0x11, 0x22, 0x33) };
        box.LayerNames.Add("Flowchart");
        var g = new Geometry();
        g.Segments.Add(new MoveTo(0, 0));
        g.Segments.Add(new LineTo(2, 0));
        g.Segments.Add(new LineTo(2, 1));
        g.Segments.Add(new CubicTo(1.5, 1.5, 0.5, 1.5, 0, 1));
        g.Segments.Add(new ClosePath());
        box.Geometries.Add(g);
        var text = new ShapeText();
        text.LeftMargin = 0.0555;
        text.RightMargin = 0.0555;
        text.TopMargin = 0.0555;
        text.BottomMargin = 0.0555;
        var para = new TextParagraph();
        para.Runs.Add(new TextRun("Hallo Welt <&>", new CharStyle { Bold = true }));
        text.Paragraphs.Add(para);
        box.Text = text;
        p1.Shapes.Add(box);

        var p2 = new Page { Name = "Seite 2", Width = 8.5, Height = 11 };
        var group = new Shape { Kind = ShapeKind.Group, X = 0, Y = 0, Width = 4, Height = 4 };
        var child = new Shape { X = 1, Y = 1, Width = 1, Height = 0 };
        var line = new Geometry { NoFill = true };
        line.Segments.Add(new MoveTo(0, 0));
        line.Segments.Add(new LineTo(1, 0));
        child.Geometries.Add(line);
        group.Children.Add(child);
        p2.Shapes.Add(group);

        d.Pages.Add(p1);
        d.Pages.Add(p2);
        return d;
    }

    private static ZipArchive WriteToZip(Diagram d)
    {
        var ms = new MemoryStream();
        new VsdxWriter().Write(d, ms);
        ms.Position = 0;
        return new ZipArchive(ms, ZipArchiveMode.Read);
    }

    private static XDocument Load(ZipArchive zip, string name)
    {
        using var s = zip.GetEntry(name)?.Open() ?? throw new Xunit.Sdk.XunitException($"missing part {name}");
        return XDocument.Load(s);
    }

    [Fact]
    public void Writes_all_required_package_parts()
    {
        using var zip = WriteToZip(SampleDiagram());
        var names = zip.Entries.Select(e => e.FullName).ToHashSet();
        Assert.Contains("[Content_Types].xml", names);
        Assert.Contains("_rels/.rels", names);
        Assert.Contains("visio/document.xml", names);
        Assert.Contains("visio/pages/pages.xml", names);
        Assert.Contains("visio/pages/page1.xml", names);
        Assert.Contains("visio/pages/page2.xml", names);
        Assert.Contains("docProps/core.xml", names);

        // Every part listed in content types must exist.
        var ct = Load(zip, "[Content_Types].xml");
        foreach (var o in ct.Root!.Elements().Where(e => e.Name.LocalName == "Override"))
            Assert.Contains(o.Attribute("PartName")!.Value.TrimStart('/'), names);
    }

    [Fact]
    public void Page_size_orientation_and_layers_are_written()
    {
        using var zip = WriteToZip(SampleDiagram());
        var pages = Load(zip, "visio/pages/pages.xml").Descendants(V + "Page").ToList();
        Assert.Equal(2, pages.Count);

        string CellV(XElement page, string n) =>
            page.Descendants(V + "Cell").First(c => (string?)c.Attribute("N") == n).Attribute("V")!.Value;

        Assert.Equal("11", CellV(pages[0], "PageWidth"));
        Assert.Equal("2", CellV(pages[0], "PrintPageOrientation"));
        Assert.Equal("1", CellV(pages[1], "PrintPageOrientation"));
        Assert.Equal("Flowchart", CellV(pages[0], "Name"));
    }

    [Fact]
    public void Shape_geometry_uses_relative_coordinates_and_text_is_escaped()
    {
        using var zip = WriteToZip(SampleDiagram());
        var shape = Load(zip, "visio/pages/page1.xml").Descendants(V + "Shape").First();
        Assert.Equal("0", (string?)shape.Attribute("TextStyle"));
        var cells = shape.Elements(V + "Cell").ToDictionary(c => (string)c.Attribute("N")!, c => c);

        Assert.Equal("2", shape.Elements(V + "Cell").First(c => (string?)c.Attribute("N") == "PinX").Attribute("V")!.Value);
        Assert.Equal("0", shape.Elements(V + "Cell").First(c => (string?)c.Attribute("N") == "LayerMember").Attribute("V")!.Value);
        Assert.Equal("IN", cells["LeftMargin"].Attribute("U")!.Value);
        Assert.Equal("0.0555", cells["LeftMargin"].Attribute("V")!.Value);
        Assert.Equal("0.0555", cells["RightMargin"].Attribute("V")!.Value);
        Assert.Equal("0.0555", cells["TopMargin"].Attribute("V")!.Value);
        Assert.Equal("0.0555", cells["BottomMargin"].Attribute("V")!.Value);

        var rows = shape.Descendants(V + "Row").Where(r => r.Attribute("T") is not null).ToList();
        Assert.Equal(["RelMoveTo", "RelLineTo", "RelLineTo", "RelCubBezTo", "RelLineTo"], rows.Select(r => r.Attribute("T")!.Value));

        // LineTo(2,1) on a 2x1 shape is the top-right corner => (1,1) relative.
        var corner = rows[2].Elements(V + "Cell").ToDictionary(c => c.Attribute("N")!.Value, c => c.Attribute("V")!.Value);
        Assert.Equal("1", corner["X"]);
        Assert.Equal("1", corner["Y"]);

        Assert.Equal("Hallo Welt <&>", shape.Element(V + "Text")!.Value);
    }

    [Fact]
    public void Zero_height_line_does_not_produce_nan()
    {
        using var zip = WriteToZip(SampleDiagram());
        var xml = Load(zip, "visio/pages/page2.xml").ToString();
        Assert.DoesNotContain("NaN", xml);
        Assert.DoesNotContain("Infinity", xml);
    }

    [Fact]
    public void Group_children_get_unique_ids()
    {
        using var zip = WriteToZip(SampleDiagram());
        var ids = Load(zip, "visio/pages/page2.xml").Descendants(V + "Shape").Select(s => s.Attribute("ID")!.Value).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Equal(2, ids.Count);
    }

    [Fact]
    public void Images_on_different_pages_use_distinct_parts_and_relationships()
    {
        var diagram = new Diagram();
        foreach (var (name, data) in new[] { ("First", new byte[] { 1, 2 }), ("Second", new byte[] { 3, 4 }) })
        {
            var page = new Page { Name = name };
            page.Shapes.Add(new Shape { Kind = ShapeKind.Image, Width = 1, Height = 1, ImageData = data, ImageExtension = "png" });
            diagram.Pages.Add(page);
        }

        using var zip = WriteToZip(diagram);
        var parts = zip.Entries.Where(e => e.FullName.StartsWith("visio/media/", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, parts.Count);
        Assert.Equal(2, parts.Select(e => e.FullName).Distinct().Count());
        for (var i = 0; i < 2; i++)
        {
            var rels = Load(zip, $"visio/pages/_rels/page{i + 1}.xml.rels");
            var target = rels.Root!.Elements().Single().Attribute("Target")!.Value;
            using var stream = zip.GetEntry("visio/" + target["../".Length..])!.Open();
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            Assert.Equal(new byte[] { (byte)(1 + 2 * i), (byte)(2 + 2 * i) }, memory.ToArray());
        }
    }

    [Fact]
    public void Metadata_is_written_to_core_properties()
    {
        using var zip = WriteToZip(SampleDiagram());
        var core = Load(zip, "docProps/core.xml").ToString();
        Assert.Contains("Test Ä", core);
        Assert.Contains("Unit Test", core);
    }

    [Fact]
    public void Writes_sample_file_for_external_validation()
    {
        // Leaves a file behind so it can be round-tripped through LibreOffice/Visio by hand
        // or by the integration test.
        var path = Path.Combine(Path.GetTempPath(), "vsd2vsdx-writer-sample.vsdx");
        new VsdxWriter().Write(SampleDiagram(), path);
        Assert.True(new FileInfo(path).Length > 0);
    }
}
