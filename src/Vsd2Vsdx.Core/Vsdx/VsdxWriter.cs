using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using Vsd2Vsdx.Core.Model;

namespace Vsd2Vsdx.Core.Vsdx;

/// <summary>
/// Writes a <see cref="Diagram"/> as a VSDX package (Open Packaging Conventions +
/// the Visio 2012 main schema). This replaces the VSDX export filter LibreOffice lacks.
/// </summary>
public sealed class VsdxWriter
{
    private const string MainNs = "http://schemas.microsoft.com/office/visio/2012/main";
    private const string RelsNs = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string CtNs = "http://schemas.openxmlformats.org/package/2006/content-types";
    private const string VisioRelBase = "http://schemas.microsoft.com/visio/2010/relationships";
    private const string OfficeRelBase = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PkgRelBase = "http://schemas.openxmlformats.org/package/2006/relationships";

    private static readonly XmlWriterSettings Settings = new()
    {
        Encoding = new UTF8Encoding(false),
        Indent = false,
        OmitXmlDeclaration = false,
    };

    /// <summary>Writes the diagram to <paramref name="path"/>, replacing any existing file.</summary>
    public void Write(Diagram diagram, string path)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        Write(diagram, fs);
    }

    public void Write(Diagram diagram, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(diagram);
        if (diagram.Pages.Count == 0)
            throw new ArgumentException("A diagram needs at least one page.", nameof(diagram));

        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);

        // Images are collected per page while writing shapes, then emitted as page-level parts.
        var pageImages = new List<List<ImagePart>>();
        for (var i = 0; i < diagram.Pages.Count; i++)
        {
            var images = new List<ImagePart>();
            pageImages.Add(images);
            WriteEntry(zip, $"visio/pages/page{i + 1}.xml", w => WritePage(w, diagram.Pages[i], i + 1, images));
        }

        WriteEntry(zip, "[Content_Types].xml", w => WriteContentTypes(w, diagram, pageImages));
        WriteEntry(zip, "_rels/.rels", w => WriteRootRels(w));
        WriteEntry(zip, "visio/document.xml", WriteDocument);
        WriteEntry(zip, "visio/_rels/document.xml.rels", WriteDocumentRels);
        WriteEntry(zip, "visio/pages/pages.xml", w => WritePages(w, diagram));
        WriteEntry(zip, "visio/pages/_rels/pages.xml.rels", w => WritePagesRels(w, diagram));
        WriteEntry(zip, "visio/windows.xml", WriteWindows);
        WriteEntry(zip, "docProps/core.xml", w => WriteCoreProps(w, diagram.Info));
        WriteEntry(zip, "docProps/app.xml", WriteAppProps);

        for (var i = 0; i < pageImages.Count; i++)
        {
            var images = pageImages[i];
            if (images.Count == 0)
                continue;
            WriteEntry(zip, $"visio/pages/_rels/page{i + 1}.xml.rels", w =>
            {
                w.WriteStartElement("Relationships", RelsNs);
                foreach (var img in images)
                {
                    w.WriteStartElement("Relationship", RelsNs);
                    w.WriteAttributeString("Id", img.RelId);
                    w.WriteAttributeString("Type", OfficeRelBase + "/image");
                    w.WriteAttributeString("Target", "../media/" + img.FileName);
                    w.WriteEndElement();
                }
                w.WriteEndElement();
            });

            foreach (var img in images)
            {
                var entry = zip.CreateEntry("visio/media/" + img.FileName, CompressionLevel.NoCompression);
                using var es = entry.Open();
                es.Write(img.Data);
            }
        }
    }

    private sealed record ImagePart(string RelId, string FileName, byte[] Data, string Extension);

    private static void WriteEntry(ZipArchive zip, string name, Action<XmlWriter> body)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var es = entry.Open();
        using var w = XmlWriter.Create(es, Settings);
        body(w);
        w.WriteEndDocument();
    }

    private static string N(double v) => v.ToString("0.###############", CultureInfo.InvariantCulture);

    private static void Cell(XmlWriter w, string name, string value, string? unit = null)
    {
        w.WriteStartElement("Cell", MainNs);
        w.WriteAttributeString("N", name);
        w.WriteAttributeString("V", value);
        if (unit is not null)
            w.WriteAttributeString("U", unit);
        w.WriteEndElement();
    }

    private static void Cell(XmlWriter w, string name, double value, string? unit = null)
        => Cell(w, name, N(value), unit);

    // ---------------- package-level parts ----------------

    private static void WriteContentTypes(XmlWriter w, Diagram diagram, List<List<ImagePart>> pageImages)
    {
        w.WriteStartElement("Types", CtNs);

        w.WriteStartElement("Default", CtNs);
        w.WriteAttributeString("Extension", "rels");
        w.WriteAttributeString("ContentType", "application/vnd.openxmlformats-package.relationships+xml");
        w.WriteEndElement();

        w.WriteStartElement("Default", CtNs);
        w.WriteAttributeString("Extension", "xml");
        w.WriteAttributeString("ContentType", "application/xml");
        w.WriteEndElement();

        foreach (var ext in pageImages.SelectMany(x => x).Select(i => i.Extension).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            w.WriteStartElement("Default", CtNs);
            w.WriteAttributeString("Extension", ext);
            w.WriteAttributeString("ContentType", MimeForExtension(ext));
            w.WriteEndElement();
        }

        Override(w, "/visio/document.xml", "application/vnd.ms-visio.drawing.main+xml");
        Override(w, "/visio/pages/pages.xml", "application/vnd.ms-visio.pages+xml");
        for (var i = 0; i < diagram.Pages.Count; i++)
            Override(w, $"/visio/pages/page{i + 1}.xml", "application/vnd.ms-visio.page+xml");
        Override(w, "/visio/windows.xml", "application/vnd.ms-visio.windows+xml");
        Override(w, "/docProps/core.xml", "application/vnd.openxmlformats-package.core-properties+xml");
        Override(w, "/docProps/app.xml", "application/vnd.openxmlformats-officedocument.extended-properties+xml");

        w.WriteEndElement();

        static void Override(XmlWriter w, string part, string type)
        {
            w.WriteStartElement("Override", CtNs);
            w.WriteAttributeString("PartName", part);
            w.WriteAttributeString("ContentType", type);
            w.WriteEndElement();
        }
    }

    internal static string MimeForExtension(string ext) => ext.ToLowerInvariant() switch
    {
        "png" => "image/png",
        "jpg" or "jpeg" => "image/jpeg",
        "gif" => "image/gif",
        "bmp" => "image/bmp",
        "tif" or "tiff" => "image/tiff",
        "emf" => "image/x-emf",
        "wmf" => "image/x-wmf",
        _ => "application/octet-stream",
    };

    private static void WriteRootRels(XmlWriter w)
    {
        w.WriteStartElement("Relationships", RelsNs);
        Rel(w, "rId1", VisioRelBase + "/document", "visio/document.xml");
        Rel(w, "rId2", PkgRelBase + "/metadata/core-properties", "docProps/core.xml");
        Rel(w, "rId3", OfficeRelBase + "/extended-properties", "docProps/app.xml");
        w.WriteEndElement();
    }

    private static void Rel(XmlWriter w, string id, string type, string target)
    {
        w.WriteStartElement("Relationship", RelsNs);
        w.WriteAttributeString("Id", id);
        w.WriteAttributeString("Type", type);
        w.WriteAttributeString("Target", target);
        w.WriteEndElement();
    }

    private static void WriteDocumentRels(XmlWriter w)
    {
        w.WriteStartElement("Relationships", RelsNs);
        Rel(w, "rId1", VisioRelBase + "/pages", "pages/pages.xml");
        Rel(w, "rId2", VisioRelBase + "/windows", "windows.xml");
        w.WriteEndElement();
    }

    private static void WriteDocument(XmlWriter w)
    {
        w.WriteStartElement("VisioDocument", MainNs);
        w.WriteAttributeString("xmlns", "r", null, OfficeRelBase);
        w.WriteAttributeString("space", "http://www.w3.org/XML/1998/namespace", "preserve");

        w.WriteStartElement("DocumentSettings", MainNs);
        w.WriteAttributeString("TopPage", "0");
        w.WriteAttributeString("DefaultTextStyle", "0");
        w.WriteAttributeString("DefaultLineStyle", "0");
        w.WriteAttributeString("DefaultFillStyle", "0");
        w.WriteElementString("GlueSettings", MainNs, "9");
        w.WriteElementString("SnapSettings", MainNs, "65847");
        w.WriteEndElement();

        // One default style so shapes can inherit something; all explicit values
        // are written per shape, so this only has to exist.
        w.WriteStartElement("StyleSheets", MainNs);
        w.WriteStartElement("StyleSheet", MainNs);
        w.WriteAttributeString("ID", "0");
        w.WriteAttributeString("NameU", "No Style");
        w.WriteAttributeString("Name", "No Style");
        w.WriteEndElement();
        w.WriteEndElement();

        w.WriteEndElement();
    }

    private static void WriteWindows(XmlWriter w)
    {
        w.WriteStartElement("Windows", MainNs);
        w.WriteAttributeString("ClientWidth", "1024");
        w.WriteAttributeString("ClientHeight", "768");
        w.WriteEndElement();
    }

    private static void WriteCoreProps(XmlWriter w, DocumentInfo info)
    {
        const string cp = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties";
        const string dc = "http://purl.org/dc/elements/1.1/";
        const string dcterms = "http://purl.org/dc/terms/";
        const string xsi = "http://www.w3.org/2001/XMLSchema-instance";

        w.WriteStartElement("coreProperties", cp);
        w.WriteAttributeString("xmlns", "dc", null, dc);
        w.WriteAttributeString("xmlns", "dcterms", null, dcterms);
        w.WriteAttributeString("xmlns", "xsi", null, xsi);

        if (!string.IsNullOrEmpty(info.Title)) w.WriteElementString("title", dc, info.Title);
        if (!string.IsNullOrEmpty(info.Subject)) w.WriteElementString("subject", dc, info.Subject);
        if (!string.IsNullOrEmpty(info.Creator)) w.WriteElementString("creator", dc, info.Creator);
        if (!string.IsNullOrEmpty(info.Keywords)) w.WriteElementString("keywords", cp, info.Keywords);
        if (!string.IsNullOrEmpty(info.Description)) w.WriteElementString("description", dc, info.Description);

        WriteDate(w, dcterms, xsi, "created", info.Created);
        WriteDate(w, dcterms, xsi, "modified", info.Modified);

        w.WriteEndElement();

        static void WriteDate(XmlWriter w, string dcterms, string xsi, string name, DateTimeOffset? value)
        {
            if (value is null)
                return;
            w.WriteStartElement(name, dcterms);
            w.WriteAttributeString("type", xsi, "dcterms:W3CDTF");
            w.WriteString(value.Value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            w.WriteEndElement();
        }
    }

    private static void WriteAppProps(XmlWriter w)
    {
        const string ep = "http://schemas.openxmlformats.org/officeDocument/2006/extended-properties";
        w.WriteStartElement("Properties", ep);
        w.WriteElementString("Application", ep, "ER-VSD2VSDX-Converter");
        w.WriteEndElement();
    }

    // ---------------- pages ----------------

    private static void WritePages(XmlWriter w, Diagram diagram)
    {
        w.WriteStartElement("Pages", MainNs);
        w.WriteAttributeString("xmlns", "r", null, OfficeRelBase);
        w.WriteAttributeString("space", "http://www.w3.org/XML/1998/namespace", "preserve");

        for (var i = 0; i < diagram.Pages.Count; i++)
        {
            var page = diagram.Pages[i];
            w.WriteStartElement("Page", MainNs);
            w.WriteAttributeString("ID", i.ToString(CultureInfo.InvariantCulture));
            w.WriteAttributeString("NameU", page.Name);
            w.WriteAttributeString("Name", page.Name);
            if (page.IsBackground)
                w.WriteAttributeString("Background", "1");

            w.WriteStartElement("PageSheet", MainNs);
            Cell(w, "PageWidth", page.Width);
            Cell(w, "PageHeight", page.Height);
            Cell(w, "PageScale", 1, "IN");
            Cell(w, "DrawingScale", 1, "IN");
            Cell(w, "DrawingSizeType", "0");
            Cell(w, "DrawingScaleType", "0");
            // 1 = portrait, 2 = landscape
            Cell(w, "PrintPageOrientation", page.Width > page.Height ? "2" : "1");

            if (page.Layers.Count > 0)
            {
                w.WriteStartElement("Section", MainNs);
                w.WriteAttributeString("N", "Layer");
                for (var li = 0; li < page.Layers.Count; li++)
                {
                    var layer = page.Layers[li];
                    w.WriteStartElement("Row", MainNs);
                    w.WriteAttributeString("IX", li.ToString(CultureInfo.InvariantCulture));
                    Cell(w, "Name", layer.Name);
                    Cell(w, "NameUniv", layer.Name);
                    Cell(w, "Color", "255");
                    Cell(w, "Status", "0");
                    Cell(w, "Visible", layer.Visible ? "1" : "0");
                    Cell(w, "Print", layer.Printable ? "1" : "0");
                    Cell(w, "Active", "0");
                    Cell(w, "Lock", layer.Locked ? "1" : "0");
                    Cell(w, "Snap", "1");
                    Cell(w, "Glue", "1");
                    Cell(w, "ColorTrans", "0");
                    w.WriteEndElement();
                }
                w.WriteEndElement();
            }

            w.WriteEndElement(); // PageSheet

            w.WriteStartElement("Rel", MainNs);
            w.WriteAttributeString("id", OfficeRelBase, "rId" + (i + 1).ToString(CultureInfo.InvariantCulture));
            w.WriteEndElement();

            w.WriteEndElement(); // Page
        }

        w.WriteEndElement();
    }

    private static void WritePagesRels(XmlWriter w, Diagram diagram)
    {
        w.WriteStartElement("Relationships", RelsNs);
        for (var i = 0; i < diagram.Pages.Count; i++)
            Rel(w, "rId" + (i + 1).ToString(CultureInfo.InvariantCulture), VisioRelBase + "/page", $"page{i + 1}.xml");
        w.WriteEndElement();
    }

    private static void WritePage(XmlWriter w, Page page, int pageNumber, List<ImagePart> images)
    {
        w.WriteStartElement("PageContents", MainNs);
        w.WriteAttributeString("xmlns", "r", null, OfficeRelBase);
        w.WriteAttributeString("space", "http://www.w3.org/XML/1998/namespace", "preserve");

        var nextId = 1;
        w.WriteStartElement("Shapes", MainNs);
        foreach (var shape in page.Shapes)
            WriteShape(w, shape, page, pageNumber, ref nextId, images);
        w.WriteEndElement();

        w.WriteEndElement();
    }

    // ---------------- shapes ----------------

    private static void WriteShape(XmlWriter w, Shape shape, Page page, int pageNumber, ref int nextId, List<ImagePart> images)
    {
        var id = nextId++;
        w.WriteStartElement("Shape", MainNs);
        w.WriteAttributeString("ID", id.ToString(CultureInfo.InvariantCulture));
        w.WriteAttributeString("Type", shape.Kind switch
        {
            ShapeKind.Group => "Group",
            ShapeKind.Image => "Foreign",
            _ => "Shape",
        });
        if (shape.Text is { IsEmpty: false })
            w.WriteAttributeString("TextStyle", "0");
        if (!string.IsNullOrEmpty(shape.Name))
        {
            w.WriteAttributeString("NameU", shape.Name);
            w.WriteAttributeString("Name", shape.Name);
        }

        // Visio positions a shape by its pin (centre by default), not its corner.
        Cell(w, "PinX", shape.X + shape.Width / 2);
        Cell(w, "PinY", shape.Y + shape.Height / 2);
        Cell(w, "Width", shape.Width);
        Cell(w, "Height", shape.Height);
        Cell(w, "LocPinX", shape.Width / 2);
        Cell(w, "LocPinY", shape.Height / 2);
        if (shape.Angle != 0)
            Cell(w, "Angle", shape.Angle, "RAD");
        if (shape.FlipX)
            Cell(w, "FlipX", "1");
        if (shape.FlipY)
            Cell(w, "FlipY", "1");

        WriteLayerMembership(w, shape, page);
        WriteLineCells(w, shape.Line);
        WriteFillCells(w, shape.Fill);

        if (shape.Text is { IsEmpty: false })
            WriteTextCells(w, shape.Text);

        if (shape.Kind == ShapeKind.Image && shape.ImageData is { Length: > 0 })
        {
            var ext = (shape.ImageExtension ?? "png").TrimStart('.').ToLowerInvariant();
            var relId = "rId" + (images.Count + 1).ToString(CultureInfo.InvariantCulture);
            images.Add(new ImagePart(relId, $"image{pageNumber}_{images.Count + 1}.{ext}", shape.ImageData, ext));

            // Fill the shape's own bounds with the image.
            Cell(w, "ImgOffsetX", 0);
            Cell(w, "ImgOffsetY", 0);
            Cell(w, "ImgWidth", shape.Width);
            Cell(w, "ImgHeight", shape.Height);

            w.WriteStartElement("ForeignData", MainNs);
            w.WriteAttributeString("ForeignType", ext is "emf" or "wmf" ? "EnhMetaFile" : "Bitmap");
            w.WriteStartElement("Rel", MainNs);
            w.WriteAttributeString("id", OfficeRelBase, relId);
            w.WriteEndElement();
            w.WriteEndElement();
        }

        foreach (var (geometry, index) in shape.Geometries.Select((g, i) => (g, i)))
            WriteGeometrySection(w, geometry, index, shape.Width, shape.Height);

        if (shape.Text is { IsEmpty: false })
            WriteTextElement(w, shape.Text);

        if (shape.Children.Count > 0)
        {
            w.WriteStartElement("Shapes", MainNs);
            foreach (var child in shape.Children)
                WriteShape(w, child, page, pageNumber, ref nextId, images);
            w.WriteEndElement();
        }

        w.WriteEndElement();
    }

    private static void WriteLayerMembership(XmlWriter w, Shape shape, Page page)
    {
        if (shape.LayerNames.Count == 0)
            return;
        var indices = shape.LayerNames
            .Select(name => page.Layers.FindIndex(l => string.Equals(l.Name, name, StringComparison.Ordinal)))
            .Where(i => i >= 0)
            .Distinct()
            .OrderBy(i => i)
            .ToArray();
        if (indices.Length > 0)
            Cell(w, "LayerMember", string.Join(";", indices.Select(i => i.ToString(CultureInfo.InvariantCulture))));
    }

    private static void WriteLineCells(XmlWriter w, LineStyle line)
    {
        Cell(w, "LinePattern", ((int)line.Pattern).ToString(CultureInfo.InvariantCulture));
        Cell(w, "LineColor", line.Color.ToString());
        Cell(w, "LineWeight", line.Weight);
        if (line.Transparency > 0)
            Cell(w, "LineColorTrans", line.Transparency);
        // Visio arrowhead ids: 0 = none, 4 = filled arrow.
        Cell(w, "BeginArrow", line.BeginArrow ? "4" : "0");
        Cell(w, "EndArrow", line.EndArrow ? "4" : "0");
    }

    private static void WriteFillCells(XmlWriter w, FillStyle fill)
    {
        // FillPattern 0 = no fill, 1 = solid.
        Cell(w, "FillPattern", fill.Enabled ? "1" : "0");
        Cell(w, "FillForegnd", fill.Color.ToString());
        Cell(w, "FillBkgnd", fill.Color.ToString());
        if (fill.Transparency > 0)
            Cell(w, "FillForegndTrans", fill.Transparency);
    }

    private static void WriteTextCells(XmlWriter w, ShapeText text)
    {
        Cell(w, "VerticalAlign", ((int)text.VerticalAlign).ToString(CultureInfo.InvariantCulture));
        if (text.LeftMargin is { } left) Cell(w, "LeftMargin", left, "IN");
        if (text.RightMargin is { } right) Cell(w, "RightMargin", right, "IN");
        if (text.TopMargin is { } top) Cell(w, "TopMargin", top, "IN");
        if (text.BottomMargin is { } bottom) Cell(w, "BottomMargin", bottom, "IN");

        w.WriteStartElement("Section", MainNs);
        w.WriteAttributeString("N", "Character");
        for (var i = 0; i < text.Paragraphs.Count; i++)
        {
            foreach (var run in text.Paragraphs[i].Runs)
            {
                w.WriteStartElement("Row", MainNs);
                w.WriteAttributeString("IX", RowIndexOf(text, run).ToString(CultureInfo.InvariantCulture));
                Cell(w, "Color", run.Style.Color.ToString());
                Cell(w, "Size", run.Style.Size);
                Cell(w, "Style", StyleBits(run.Style).ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(run.Style.Font))
                    Cell(w, "Font", run.Style.Font);
                w.WriteEndElement();
            }
        }
        w.WriteEndElement();

        w.WriteStartElement("Section", MainNs);
        w.WriteAttributeString("N", "Paragraph");
        for (var i = 0; i < text.Paragraphs.Count; i++)
        {
            w.WriteStartElement("Row", MainNs);
            w.WriteAttributeString("IX", i.ToString(CultureInfo.InvariantCulture));
            Cell(w, "HorzAlign", ((int)text.Paragraphs[i].Align).ToString(CultureInfo.InvariantCulture));
            if (text.Paragraphs[i].LineSpacing is { } lineSpacing)
                Cell(w, "SpLine", -lineSpacing);
            w.WriteEndElement();
        }
        w.WriteEndElement();

        static int StyleBits(CharStyle s)
            => (s.Bold ? 1 : 0) | (s.Italic ? 2 : 0) | (s.Underline ? 4 : 0);
    }

    /// <summary>Flat index of a run across all paragraphs, matching the Character section rows.</summary>
    private static int RowIndexOf(ShapeText text, TextRun run)
    {
        var index = 0;
        foreach (var p in text.Paragraphs)
        {
            foreach (var r in p.Runs)
            {
                if (ReferenceEquals(r, run))
                    return index;
                index++;
            }
        }
        return 0;
    }

    private static void WriteTextElement(XmlWriter w, ShapeText text)
    {
        w.WriteStartElement("Text", MainNs);
        var runIndex = 0;
        for (var p = 0; p < text.Paragraphs.Count; p++)
        {
            if (p > 0)
                w.WriteString("\n");

            w.WriteStartElement("pp", MainNs);
            w.WriteAttributeString("IX", p.ToString(CultureInfo.InvariantCulture));
            w.WriteEndElement();

            foreach (var run in text.Paragraphs[p].Runs)
            {
                w.WriteStartElement("cp", MainNs);
                w.WriteAttributeString("IX", runIndex.ToString(CultureInfo.InvariantCulture));
                w.WriteEndElement();
                w.WriteString(run.Text);
                runIndex++;
            }
        }
        w.WriteEndElement();
    }

    /// <summary>
    /// Writes one Geometry section. Rows use the relative row types, whose cells are
    /// fractions of the shape's Width/Height rather than absolute lengths — so every
    /// local coordinate is divided by the shape size here. A zero-sized axis (a
    /// perfectly horizontal or vertical line) would divide by zero; its coordinates
    /// are all 0 along that axis, so a divisor of 1 yields the correct fraction.
    /// </summary>
    private static void WriteGeometrySection(XmlWriter w, Geometry geometry, int index, double shapeWidth, double shapeHeight)
    {
        if (geometry.Segments.Count == 0)
            return;

        var sx = shapeWidth == 0 ? 1 : shapeWidth;
        var sy = shapeHeight == 0 ? 1 : shapeHeight;

        w.WriteStartElement("Section", MainNs);
        w.WriteAttributeString("N", "Geometry");
        w.WriteAttributeString("IX", index.ToString(CultureInfo.InvariantCulture));

        Cell(w, "NoFill", geometry.NoFill ? "1" : "0");
        Cell(w, "NoLine", geometry.NoLine ? "1" : "0");
        Cell(w, "NoShow", "0");
        Cell(w, "NoSnap", "0");

        var row = 1;
        double startX = 0, startY = 0, curX = 0, curY = 0;

        foreach (var seg in geometry.Segments)
        {
            switch (seg)
            {
                case MoveTo m:
                    Row(w, "RelMoveTo", row++, ("X", m.X / sx), ("Y", m.Y / sy));
                    startX = curX = m.X;
                    startY = curY = m.Y;
                    break;

                case LineTo l:
                    Row(w, "RelLineTo", row++, ("X", l.X / sx), ("Y", l.Y / sy));
                    curX = l.X;
                    curY = l.Y;
                    break;

                case CubicTo c:
                    // Cell order per the ShapeSheet: X, Y = end point; A, B = first
                    // control point; C, D = second control point.
                    Row(w, "RelCubBezTo", row++,
                        ("X", c.X / sx), ("Y", c.Y / sy),
                        ("A", c.C1X / sx), ("B", c.C1Y / sy),
                        ("C", c.C2X / sx), ("D", c.C2Y / sy));
                    curX = c.X;
                    curY = c.Y;
                    break;

                case ClosePath:
                    // Visio has no close-path row; a subpath is closed by returning
                    // to its start point. Skip it when we are already there.
                    if (Math.Abs(curX - startX) > 1e-9 || Math.Abs(curY - startY) > 1e-9)
                    {
                        Row(w, "RelLineTo", row++, ("X", startX / sx), ("Y", startY / sy));
                        curX = startX;
                        curY = startY;
                    }
                    break;
            }
        }

        w.WriteEndElement();

        static void Row(XmlWriter w, string type, int ix, params (string Name, double Value)[] cells)
        {
            w.WriteStartElement("Row", MainNs);
            w.WriteAttributeString("T", type);
            w.WriteAttributeString("IX", ix.ToString(CultureInfo.InvariantCulture));
            foreach (var (name, value) in cells)
                Cell(w, name, value);
            w.WriteEndElement();
        }
    }
}
