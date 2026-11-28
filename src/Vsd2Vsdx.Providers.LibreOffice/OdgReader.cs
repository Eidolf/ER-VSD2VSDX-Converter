using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using Vsd2Vsdx.Core.Model;

namespace Vsd2Vsdx.Providers.LibreOffice;

/// <summary>
/// Reads an ODF drawing (.odg) into the engine-neutral <see cref="Diagram"/> model.
///
/// Two coordinate differences matter:
/// ODG measures from the top-left with Y pointing down and uses explicit units
/// (cm, mm, in, pt); the model uses inches from the bottom-left with Y pointing up.
/// </summary>
public sealed class OdgReader
{
    private static readonly XNamespace Office = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private static readonly XNamespace Svg = "urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0";
    private static readonly XNamespace Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private static readonly XNamespace Fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
    private static readonly XNamespace XLink = "http://www.w3.org/1999/xlink";
    private static readonly XNamespace Meta = "urn:oasis:names:tc:opendocument:xmlns:meta:1.0";
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";

    private readonly Dictionary<string, XElement> _graphicStyles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, XElement> _textStyles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, XElement> _paragraphStyles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, byte[]> _pictures = new(StringComparer.Ordinal);
    private readonly List<string> _warnings = [];

    /// <summary>Visio marks a line break inside a paragraph with U+2028; a plain newline starts a new paragraph.</summary>
    internal const string LineSeparator = "\u2028";

    public IReadOnlyList<string> Warnings => _warnings;

    public Diagram Read(string odgPath)
    {
        using var zip = ZipFile.OpenRead(odgPath);

        foreach (var entry in zip.Entries.Where(e => e.FullName.StartsWith("Pictures/", StringComparison.Ordinal)))
        {
            using var s = entry.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            _pictures[entry.FullName] = ms.ToArray();
        }

        var content = LoadXml(zip, "content.xml", preserveWhitespace: true) ?? throw new InvalidDataException("content.xml is missing; not an ODF drawing.");
        var styles = LoadXml(zip, "styles.xml");
        var meta = LoadXml(zip, "meta.xml");

        CollectStyles(content);
        if (styles is not null)
            CollectStyles(styles);

        var diagram = new Diagram();
        ReadMetadata(meta, diagram.Info);

        var (defaultWidth, defaultHeight) = ReadPageSize(styles);

        var pages = content.Descendants(Draw + "page").ToList();
        if (pages.Count == 0)
            throw new InvalidDataException("The drawing contains no pages.");

        foreach (var pageEl in pages)
        {
            var page = new Page
            {
                Name = (string?)pageEl.Attribute(Draw + "name") ?? $"Page-{diagram.Pages.Count + 1}",
                Width = defaultWidth,
                Height = defaultHeight,
            };

            // LibreOffice's VSD import puts every shape on its built-in "layout" layer,
            // so real Visio layers are already lost at this point (see docs/FEASIBILITY.md).
            foreach (var layerName in CollectLayerNames(pageEl))
                page.Layers.Add(new Layer(layerName));

            foreach (var child in pageEl.Elements())
            {
                var shape = ReadShape(child, page.Height);
                if (shape is not null)
                    page.Shapes.Add(shape);
            }

            diagram.Pages.Add(page);
        }

        return diagram;
    }

    private static XDocument? LoadXml(ZipArchive zip, string name, bool preserveWhitespace = false)
    {
        var entry = zip.GetEntry(name);
        if (entry is null)
            return null;
        using var s = entry.Open();
        return XDocument.Load(s, preserveWhitespace ? LoadOptions.PreserveWhitespace : LoadOptions.None);
    }

    private void CollectStyles(XDocument doc)
    {
        foreach (var st in doc.Descendants(Style + "style"))
        {
            var name = (string?)st.Attribute(Style + "name");
            if (name is null)
                continue;
            switch ((string?)st.Attribute(Style + "family"))
            {
                case "graphic": _graphicStyles[name] = st; break;
                case "text": _textStyles[name] = st; break;
                case "paragraph": _paragraphStyles[name] = st; break;
            }
        }
    }

    private void ReadMetadata(XDocument? meta, DocumentInfo info)
    {
        var m = meta?.Root?.Element(Office + "meta");
        if (m is null)
            return;
        info.Title = (string?)m.Element(Dc + "title");
        info.Subject = (string?)m.Element(Dc + "subject");
        info.Creator = (string?)m.Element(Meta + "initial-creator") ?? (string?)m.Element(Dc + "creator");
        info.Description = (string?)m.Element(Dc + "description");
        if (DateTimeOffset.TryParse((string?)m.Element(Meta + "creation-date"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var created))
            info.Created = created;
        if (DateTimeOffset.TryParse((string?)m.Element(Dc + "date"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var modified))
            info.Modified = modified;
    }

    private (double Width, double Height) ReadPageSize(XDocument? styles)
    {
        var props = styles?.Descendants(Style + "page-layout-properties").FirstOrDefault();
        var w = Length((string?)props?.Attribute(Fo + "page-width"));
        var h = Length((string?)props?.Attribute(Fo + "page-height"));
        if (w is null || h is null || w <= 0 || h <= 0)
        {
            _warnings.Add("Page size missing from the drawing; using US Letter.");
            return (8.5, 11);
        }
        return (w.Value, h.Value);
    }

    private static IEnumerable<string> CollectLayerNames(XElement pageEl)
        => pageEl.Descendants()
            .Select(e => (string?)e.Attribute(Draw + "layer"))
            .Where(n => !string.IsNullOrEmpty(n))
            .Select(n => n!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    // ---------------- lengths and transforms ----------------

    /// <summary>Converts an ODF length such as "2.54cm" to inches. Returns null if absent or unparsable.</summary>
    internal static double? Length(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var s = value.Trim();
        var i = 0;
        while (i < s.Length && (char.IsDigit(s[i]) || s[i] is '+' or '-' or '.' or 'e' or 'E'))
            i++;
        if (i == 0 || !double.TryParse(s.AsSpan(0, i), NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
            return null;

        return s.AsSpan(i).Trim().ToString().ToLowerInvariant() switch
        {
            "cm" => n / 2.54,
            "mm" => n / 25.4,
            "in" or "" => n,
            "pt" => n / 72.0,
            "pc" => n / 6.0,
            "px" => n / 96.0,
            _ => null,
        };
    }

    /// <summary>
    /// Parses a <c>draw:transform</c> list. Only the rotate/translate/skew forms
    /// LibreOffice emits for imported Visio shapes are handled.
    /// </summary>
    internal static (double Angle, double Tx, double Ty) ParseTransform(string? transform)
    {
        double angle = 0, tx = 0, ty = 0;
        if (string.IsNullOrWhiteSpace(transform))
            return (angle, tx, ty);

        foreach (var m in System.Text.RegularExpressions.Regex.Matches(transform, @"(\w+)\s*\(([^)]*)\)"))
        {
            var match = (System.Text.RegularExpressions.Match)m;
            var name = match.Groups[1].Value;
            var args = match.Groups[2].Value
                .Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            switch (name)
            {
                case "rotate" when args.Length >= 1:
                    if (double.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var a))
                        angle += a;
                    break;
                case "translate" when args.Length >= 2:
                    tx += Length(args[0]) ?? 0;
                    ty += Length(args[1]) ?? 0;
                    break;
            }
        }

        return (angle, tx, ty);
    }

    /// <summary>
    /// Places a shape of size <paramref name="w"/>×<paramref name="h"/> given its ODG
    /// position, converting to the model's bottom-left origin.
    ///
    /// With a transform, ODG rotates the shape's local box (origin at its top-left,
    /// Y down) about that origin and then translates it, so the centre has to be
    /// rotated along. In ODG's Y-down frame a counter-clockwise rotation by <c>a</c>
    /// maps (x,y) to (x·cos a + y·sin a, −x·sin a + y·cos a).
    /// </summary>
    internal static (double X, double Y, double Angle) Place(
        double? svgX, double? svgY, double w, double h, string? transform, double pageHeight)
    {
        double centerX, centerY, angle = 0;

        if (!string.IsNullOrWhiteSpace(transform))
        {
            var (a, tx, ty) = ParseTransform(transform);
            angle = a;
            var (lx, ly) = (w / 2, h / 2);
            centerX = lx * Math.Cos(a) + ly * Math.Sin(a) + tx;
            centerY = -lx * Math.Sin(a) + ly * Math.Cos(a) + ty;
        }
        else
        {
            centerX = (svgX ?? 0) + w / 2;
            centerY = (svgY ?? 0) + h / 2;
        }

        // Flip Y: ODG counts down from the top, the model counts up from the bottom.
        return (centerX - w / 2, pageHeight - centerY - h / 2, angle);
    }

    // ---------------- shapes ----------------

    private Shape? ReadShape(XElement el, double pageHeight)
    {
        if (el.Name.Namespace != Draw)
            return null;

        var shape = el.Name.LocalName switch
        {
            "g" => ReadGroup(el, pageHeight),
            "frame" => ReadFrame(el, pageHeight),
            "rect" => ReadRect(el, pageHeight),
            "polygon" or "polyline" => ReadPoly(el, pageHeight, el.Name.LocalName == "polygon"),
            "path" => ReadPath(el, pageHeight),
            "line" => ReadLine(el, pageHeight),
            "ellipse" or "circle" => ReadEllipse(el, pageHeight),
            "custom-shape" => ReadCustomShape(el, pageHeight),
            _ => null,
        };

        if (shape is null && el.Name.LocalName is not ("g" or "frame"))
            _warnings.Add($"Shape type '{el.Name.LocalName}' is not supported and was skipped.");

        return shape;
    }

    private Shape ReadGroup(XElement el, double pageHeight)
    {
        var group = new Shape { Kind = ShapeKind.Group, Name = (string?)el.Attribute(Draw + "name") };
        foreach (var child in el.Elements())
        {
            var c = ReadShape(child, pageHeight);
            if (c is not null)
                group.Children.Add(c);
        }

        // ODG groups carry no box of their own; derive it from the children. ODG gives
        // children in page coordinates, but Visio expects them relative to the group's
        // bottom-left corner, so shift them into the group's frame.
        if (group.Children.Count > 0)
        {
            var minX = group.Children.Min(c => c.X);
            var minY = group.Children.Min(c => c.Y);
            group.X = minX;
            group.Y = minY;
            group.Width = group.Children.Max(c => c.X + c.Width) - minX;
            group.Height = group.Children.Max(c => c.Y + c.Height) - minY;
            foreach (var c in group.Children)
            {
                c.X -= minX;
                c.Y -= minY;
            }
        }

        // A group draws nothing itself; its children carry all line and fill.
        group.Line = group.Line with { Pattern = LinePattern.None };
        group.Fill = new FillStyle { Enabled = false };

        CopyLayer(el, group);
        return group;
    }

    private Shape? ReadFrame(XElement el, double pageHeight)
    {
        var image = el.Element(Draw + "image");
        var textBox = el.Element(Draw + "text-box");

        var w = Length((string?)el.Attribute(Svg + "width")) ?? 0;
        var h = Length((string?)el.Attribute(Svg + "height")) ?? 0;
        var (x, y, angle) = Place(
            Length((string?)el.Attribute(Svg + "x")),
            Length((string?)el.Attribute(Svg + "y")),
            w, h, (string?)el.Attribute(Draw + "transform"), pageHeight);

        var shape = new Shape
        {
            Name = (string?)el.Attribute(Draw + "name"),
            X = x, Y = y, Width = w, Height = h, Angle = angle,
        };
        ApplyGraphicStyle(el, shape);
        CopyLayer(el, shape);

        if (image is not null)
        {
            var href = (string?)image.Attribute(XLink + "href");
            if (href is not null && _pictures.TryGetValue(href, out var data))
            {
                shape.Kind = ShapeKind.Image;
                shape.ImageData = data;
                shape.ImageExtension = Path.GetExtension(href).TrimStart('.').ToLowerInvariant() is { Length: > 0 } ext ? ext : "png";
                // An image fills its frame; it needs no outline or fill of its own.
                shape.Fill = new FillStyle { Enabled = false };
                shape.Line = shape.Line with { Pattern = LinePattern.None };
                return shape;
            }

            _warnings.Add($"Embedded image '{href}' could not be read and was skipped.");
            return null;
        }

        if (textBox is not null)
        {
            SetText(shape, ReadText(textBox, el));
            // A Visio label frame with no text would only add an invisible shape.
            return shape.Text is null ? null : shape;
        }

        if (el.Element(Draw + "object") is not null || el.Element(Draw + "object-ole") is not null)
        {
            _warnings.Add("An embedded OLE object was skipped; only its preview could be carried over.");
            return null;
        }

        return null;
    }

    private Shape ReadRect(XElement el, double pageHeight)
    {
        var w = Length((string?)el.Attribute(Svg + "width")) ?? 0;
        var h = Length((string?)el.Attribute(Svg + "height")) ?? 0;
        var (x, y, angle) = Place(
            Length((string?)el.Attribute(Svg + "x")), Length((string?)el.Attribute(Svg + "y")),
            w, h, (string?)el.Attribute(Draw + "transform"), pageHeight);

        var shape = NewShape(el, x, y, w, h, angle);
        var g = new Geometry();
        g.Segments.Add(new MoveTo(0, 0));
        g.Segments.Add(new LineTo(w, 0));
        g.Segments.Add(new LineTo(w, h));
        g.Segments.Add(new LineTo(0, h));
        g.Segments.Add(new ClosePath());
        shape.Geometries.Add(g);
        return shape;
    }

    private Shape ReadEllipse(XElement el, double pageHeight)
    {
        var w = Length((string?)el.Attribute(Svg + "width")) ?? 0;
        var h = Length((string?)el.Attribute(Svg + "height")) ?? 0;
        var (x, y, angle) = Place(
            Length((string?)el.Attribute(Svg + "x")), Length((string?)el.Attribute(Svg + "y")),
            w, h, (string?)el.Attribute(Draw + "transform"), pageHeight);

        var shape = NewShape(el, x, y, w, h, angle);

        // Four cubic segments approximate the ellipse; kappa is the standard constant.
        const double K = 0.5522847498307936;
        double rx = w / 2, ry = h / 2, cx = w / 2, cy = h / 2;
        var g = new Geometry();
        g.Segments.Add(new MoveTo(cx - rx, cy));
        g.Segments.Add(new CubicTo(cx - rx, cy + ry * K, cx - rx * K, cy + ry, cx, cy + ry));
        g.Segments.Add(new CubicTo(cx + rx * K, cy + ry, cx + rx, cy + ry * K, cx + rx, cy));
        g.Segments.Add(new CubicTo(cx + rx, cy - ry * K, cx + rx * K, cy - ry, cx, cy - ry));
        g.Segments.Add(new CubicTo(cx - rx * K, cy - ry, cx - rx, cy - ry * K, cx - rx, cy));
        g.Segments.Add(new ClosePath());
        shape.Geometries.Add(g);
        return shape;
    }

    private Shape ReadLine(XElement el, double pageHeight)
    {
        var x1 = Length((string?)el.Attribute(Svg + "x1")) ?? 0;
        var y1 = Length((string?)el.Attribute(Svg + "y1")) ?? 0;
        var x2 = Length((string?)el.Attribute(Svg + "x2")) ?? 0;
        var y2 = Length((string?)el.Attribute(Svg + "y2")) ?? 0;

        double minX = Math.Min(x1, x2), minY = Math.Min(y1, y2);
        double w = Math.Abs(x2 - x1), h = Math.Abs(y2 - y1);

        var shape = NewShape(el, minX, pageHeight - minY - h, w, h, 0);
        var g = new Geometry { NoFill = true };
        // Local coordinates, Y up: subtract the top-left origin and flip inside the box.
        g.Segments.Add(new MoveTo(x1 - minX, h - (y1 - minY)));
        g.Segments.Add(new LineTo(x2 - minX, h - (y2 - minY)));
        shape.Geometries.Add(g);
        return shape;
    }

    private Shape ReadPoly(XElement el, double pageHeight, bool closed)
    {
        var w = Length((string?)el.Attribute(Svg + "width")) ?? 0;
        var h = Length((string?)el.Attribute(Svg + "height")) ?? 0;
        var (x, y, angle) = Place(
            Length((string?)el.Attribute(Svg + "x")), Length((string?)el.Attribute(Svg + "y")),
            w, h, (string?)el.Attribute(Draw + "transform"), pageHeight);

        var shape = NewShape(el, x, y, w, h, angle);
        var (vbW, vbH) = ParseViewBox(el);
        var sx = vbW > 0 ? w / vbW : 0;
        var sy = vbH > 0 ? h / vbH : 0;

        var g = new Geometry { NoFill = !closed };
        var points = ((string?)el.Attribute(Draw + "points") ?? string.Empty)
            .Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        var first = true;
        foreach (var p in points)
        {
            var parts = p.Split(',');
            if (parts.Length != 2
                || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var px)
                || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var py))
                continue;
            // viewBox coordinates are Y-down; flip within the shape box.
            var lx = px * sx;
            var ly = h - py * sy;
            g.Segments.Add(first ? new MoveTo(lx, ly) : new LineTo(lx, ly));
            first = false;
        }
        if (closed && g.Segments.Count > 1)
            g.Segments.Add(new ClosePath());

        if (g.Segments.Count > 1)
            shape.Geometries.Add(g);
        return shape;
    }

    private Shape ReadPath(XElement el, double pageHeight)
    {
        var w = Length((string?)el.Attribute(Svg + "width")) ?? 0;
        var h = Length((string?)el.Attribute(Svg + "height")) ?? 0;
        var (x, y, angle) = Place(
            Length((string?)el.Attribute(Svg + "x")), Length((string?)el.Attribute(Svg + "y")),
            w, h, (string?)el.Attribute(Draw + "transform"), pageHeight);

        var shape = NewShape(el, x, y, w, h, angle);
        var (vbW, vbH) = ParseViewBox(el);
        var sx = vbW > 0 ? w / vbW : 0;
        var sy = vbH > 0 ? h / vbH : 0;

        foreach (var geometry in SvgPathParser.Parse((string?)el.Attribute(Svg + "d"), sx, sy, h))
            shape.Geometries.Add(geometry);

        return shape;
    }

    private Shape ReadCustomShape(XElement el, double pageHeight)
    {
        // Carry over the bounding box and any text. The parametric "enhanced geometry"
        // is not translated, so such a shape arrives as a plain rectangle.
        _warnings.Add("A parametric custom shape was simplified to its outline.");
        var shape = ReadRect(el, pageHeight);
        var textBox = el.Elements(Draw + "text-box").FirstOrDefault();
        if (textBox is not null)
            SetText(shape, ReadText(textBox, el));
        else if (el.Elements(Text + "p").Any())
            SetText(shape, ReadText(el, el));
        return shape;
    }

    private Shape NewShape(XElement el, double x, double y, double w, double h, double angle)
    {
        var shape = new Shape
        {
            Name = (string?)el.Attribute(Draw + "name"),
            X = x, Y = y, Width = w, Height = h, Angle = angle,
        };
        ApplyGraphicStyle(el, shape);
        CopyLayer(el, shape);

        var inlineText = el.Elements(Text + "p").Where(p => !string.IsNullOrEmpty(p.Value)).ToList();
        if (inlineText.Count > 0)
            SetText(shape, ReadText(el, el));

        return shape;
    }

    /// <summary>
    /// Sets the text while keeping a vertical alignment the graphic style already put
    /// on the shape; text with no content clears it.
    /// </summary>
    private static void SetText(Shape shape, ShapeText? text)
    {
        if (text is not null && shape.Text is { } existing)
        {
            text.VerticalAlign = existing.VerticalAlign;
            text.LeftMargin = existing.LeftMargin;
            text.RightMargin = existing.RightMargin;
            text.TopMargin = existing.TopMargin;
            text.BottomMargin = existing.BottomMargin;
        }
        shape.Text = text;
    }

    private static (double W, double H) ParseViewBox(XElement el)
    {
        var vb = ((string?)el.Attribute(Svg + "viewBox") ?? string.Empty)
            .Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (vb.Length != 4
            || !double.TryParse(vb[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var w)
            || !double.TryParse(vb[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var h))
            return (0, 0);
        return (w, h);
    }

    private static void CopyLayer(XElement el, Shape shape)
    {
        var layer = (string?)el.Attribute(Draw + "layer");
        if (!string.IsNullOrEmpty(layer))
            shape.LayerNames.Add(layer);
    }

    // ---------------- styles ----------------

    private void ApplyGraphicStyle(XElement el, Shape shape)
    {
        var name = (string?)el.Attribute(Draw + "style-name");
        if (name is null || !_graphicStyles.TryGetValue(name, out var style))
            return;

        var props = ResolveChain(style, _graphicStyles, Style + "graphic-properties");

        var stroke = Get(props, Draw + "stroke");
        var strokeColor = Get(props, Svg + "stroke-color");
        var strokeWidth = Length(Get(props, Svg + "stroke-width"));
        var pattern = stroke switch
        {
            "none" => LinePattern.None,
            "dash" => LinePattern.Dash,
            null => LinePattern.Solid,
            _ => LinePattern.Solid,
        };
        shape.Line = new LineStyle
        {
            Pattern = pattern,
            Color = Rgb.TryParse(strokeColor, out var sc) ? sc : Rgb.Black,
            // 0 would make Visio draw a hairline of its own default weight; keep a thin line.
            Weight = strokeWidth is > 0 ? strokeWidth.Value : 0.01,
            Transparency = Percent(Get(props, Svg + "stroke-opacity")) is { } so ? 1 - so : 0,
            BeginArrow = Get(props, Draw + "marker-start") is not null,
            EndArrow = Get(props, Draw + "marker-end") is not null,
        };

        var fill = Get(props, Draw + "fill");
        var fillColor = Get(props, Draw + "fill-color");
        if (fill is "gradient" or "hatch" or "bitmap")
            _warnings.Add($"Fill type '{fill}' was replaced by a solid colour.");
        shape.Fill = new FillStyle
        {
            Enabled = fill is not "none",
            Color = Rgb.TryParse(fillColor, out var fc) ? fc : Rgb.White,
            Transparency = Percent(Get(props, Draw + "opacity")) is { } o ? 1 - o : 0,
        };

        if (Get(props, Draw + "textarea-vertical-align") is { } va)
        {
            shape.Text ??= new ShapeText();
            shape.Text.VerticalAlign = va switch
            {
                "top" => VAlign.Top,
                "bottom" => VAlign.Bottom,
                _ => VAlign.Middle,
            };
        }

        var left = Length(Get(props, Fo + "padding-left") ?? Get(props, Fo + "padding"));
        var right = Length(Get(props, Fo + "padding-right") ?? Get(props, Fo + "padding"));
        var top = Length(Get(props, Fo + "padding-top") ?? Get(props, Fo + "padding"));
        var bottom = Length(Get(props, Fo + "padding-bottom") ?? Get(props, Fo + "padding"));
        if (left is not null || right is not null || top is not null || bottom is not null)
        {
            shape.Text ??= new ShapeText();
            shape.Text.LeftMargin = left;
            shape.Text.RightMargin = right;
            shape.Text.TopMargin = top;
            shape.Text.BottomMargin = bottom;
        }
    }

    /// <summary>Flattens a style and its parents into one attribute lookup, nearest wins.</summary>
    private static List<XElement> ResolveChain(XElement style, Dictionary<string, XElement> table, XName propsName)
    {
        var result = new List<XElement>();
        var current = style;
        var guard = 0;
        while (current is not null && guard++ < 16)
        {
            var props = current.Element(propsName);
            if (props is not null)
                result.Add(props);
            // LibreOffice also emits graphic properties in the loext namespace on
            // paragraph styles; those are read separately where relevant.
            var parent = (string?)current.Attribute(Style + "parent-style-name");
            current = parent is not null && table.TryGetValue(parent, out var p) ? p : null;
        }
        return result;
    }

    private static string? Get(List<XElement> props, XName name)
    {
        foreach (var p in props)
        {
            var v = (string?)p.Attribute(name);
            if (v is not null)
                return v;
        }
        return null;
    }

    private static double? Percent(string? value)
    {
        if (value is null)
            return null;
        var s = value.Trim().TrimEnd('%');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n / 100.0 : null;
    }

    // ---------------- text ----------------

    private ShapeText? ReadText(XElement container, XElement shapeEl)
    {
        var paragraphs = container.Elements(Text + "p").ToList();
        if (paragraphs.Count == 0)
            return null;

        var result = new ShapeText();

        foreach (var p in paragraphs)
        {
            NormalizeParagraphWhitespace(p);
            var para = ReadParagraphStyle((string?)p.Attribute(Text + "style-name"));

            foreach (var node in p.Nodes())
            {
                switch (node)
                {
                    case XText t when t.Value.Length > 0:
                        para.Runs.Add(new TextRun(t.Value, new CharStyle()));
                        break;
                    case XElement span when span.Name == Text + "span":
                        var style = ReadCharStyle((string?)span.Attribute(Text + "style-name"));
                        var value = ReadSpanText(span);
                        if (value.Length > 0)
                            para.Runs.Add(new TextRun(value, style));
                        break;
                    case XElement lb when lb.Name == Text + "line-break":
                        para.Runs.Add(new TextRun(LineSeparator, new CharStyle()));
                        break;
                    case XElement tab when tab.Name == Text + "tab":
                        para.Runs.Add(new TextRun("\t", new CharStyle()));
                        break;
                    case XElement s when s.Name == Text + "s":
                        var count = int.TryParse((string?)s.Attribute(Text + "c"), out var c) ? c : 1;
                        para.Runs.Add(new TextRun(new string(' ', Math.Max(1, count)), new CharStyle()));
                        break;
                }
            }

            result.Paragraphs.Add(para);
        }

        // Drop trailing empty paragraphs so empty labels do not become stray shapes.
        while (result.Paragraphs.Count > 0 && result.Paragraphs[^1].Runs.Count == 0)
            result.Paragraphs.RemoveAt(result.Paragraphs.Count - 1);

        return result.Paragraphs.Count == 0 || result.IsEmpty ? null : result;
    }

    private static void NormalizeParagraphWhitespace(XElement paragraph)
    {
        var values = new Dictionary<XText, System.Text.StringBuilder>();
        System.Text.StringBuilder? pending = null;
        var hasContent = false;

        void FlushPending()
        {
            if (hasContent)
                pending?.Append(' ');
            pending = null;
        }

        void Visit(XElement element)
        {
            foreach (var node in element.Nodes())
            {
                if (node is XText text)
                {
                    var value = new System.Text.StringBuilder();
                    values.Add(text, value);
                    foreach (var c in text.Value)
                    {
                        if (c is ' ' or '\t' or '\r' or '\n')
                            pending ??= value;
                        else
                        {
                            FlushPending();
                            value.Append(c);
                            hasContent = true;
                        }
                    }
                }
                else if (node is XElement child)
                {
                    if (child.Name == Text + "s" || child.Name == Text + "tab" || child.Name == Text + "line-break")
                    {
                        FlushPending();
                        hasContent = true;
                    }
                    else
                        Visit(child);
                }
            }
        }

        Visit(paragraph);
        foreach (var (node, value) in values)
            node.Value = value.ToString();
    }

    private static string ReadSpanText(XElement span)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var node in span.Nodes())
        {
            switch (node)
            {
                case XText t: sb.Append(t.Value); break;
                case XElement e when e.Name == Text + "line-break": sb.Append(LineSeparator); break;
                case XElement e when e.Name == Text + "tab": sb.Append('\t'); break;
                case XElement e when e.Name == Text + "s":
                    sb.Append(' ', Math.Max(1, int.TryParse((string?)e.Attribute(Text + "c"), out var c) ? c : 1));
                    break;
                case XElement e: sb.Append(e.Value); break;
            }
        }
        return sb.ToString();
    }

    private TextParagraph ReadParagraphStyle(string? styleName)
    {
        var paragraph = new TextParagraph();
        if (styleName is null || !_paragraphStyles.TryGetValue(styleName, out var style))
            return paragraph;
        var props = ResolveChain(style, _paragraphStyles, Style + "paragraph-properties");
        paragraph.Align = Get(props, Fo + "text-align") switch
        {
            "start" or "left" => HAlign.Left,
            "end" or "right" => HAlign.Right,
            "justify" => HAlign.Justify,
            "center" => HAlign.Center,
            _ => HAlign.Center,
        };

        if (Get(props, Fo + "line-height") is { } lineHeight && lineHeight != "normal")
        {
            var value = lineHeight.Trim();
            if (value.EndsWith('%')
                && double.TryParse(value.AsSpan(0, value.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var percent)
                && double.IsFinite(percent) && percent > 0)
                paragraph.LineSpacing = percent / 100;
            else
                _warnings.Add($"Paragraph line height '{lineHeight}' is not supported and was not preserved.");
        }

        return paragraph;
    }

    private CharStyle ReadCharStyle(string? styleName)
    {
        if (styleName is null || !_textStyles.TryGetValue(styleName, out var style))
            return new CharStyle();

        var props = ResolveChain(style, _textStyles, Style + "text-properties");
        var size = Length(Get(props, Fo + "font-size"));
        return new CharStyle
        {
            Font = Get(props, Style + "font-name") ?? Get(props, Fo + "font-family"),
            Size = size is > 0 ? size.Value : 12.0 / 72.0,
            Color = Rgb.TryParse(Get(props, Fo + "color"), out var c) ? c : Rgb.Black,
            Bold = Get(props, Fo + "font-weight") is "bold" or "600" or "700" or "800" or "900",
            Italic = Get(props, Fo + "font-style") is "italic" or "oblique",
            Underline = Get(props, Style + "text-underline-style") is { } u && u != "none",
        };
    }
}
