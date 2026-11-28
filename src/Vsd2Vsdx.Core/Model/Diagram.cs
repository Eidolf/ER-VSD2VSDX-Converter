namespace Vsd2Vsdx.Core.Model;

// Engine-neutral in-memory diagram. Providers fill it, VsdxWriter serialises it.
// Units: inches (Visio's internal unit). Coordinates: origin bottom-left, Y up (Visio convention).

public sealed class Diagram
{
    public DocumentInfo Info { get; } = new();
    public List<Page> Pages { get; } = [];
}

public sealed class DocumentInfo
{
    public string? Title { get; set; }
    public string? Subject { get; set; }
    public string? Creator { get; set; }
    public string? Description { get; set; }
    public string? Keywords { get; set; }
    public DateTimeOffset? Created { get; set; }
    public DateTimeOffset? Modified { get; set; }
}

public sealed class Page
{
    public required string Name { get; set; }
    public double Width { get; set; } = 8.5;
    public double Height { get; set; } = 11;
    public bool IsBackground { get; set; }
    public List<Layer> Layers { get; } = [];
    public List<Shape> Shapes { get; } = [];
}

public sealed record Layer(string Name, bool Visible = true, bool Printable = true, bool Locked = false);

/// <summary>Colour as 0xRRGGBB plus a transparency 0..1.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Black => new(0, 0, 0);
    public static Rgb White => new(255, 255, 255);
    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    public static bool TryParse(string? s, out Rgb rgb)
    {
        rgb = default;
        if (s is null || s.Length != 7 || s[0] != '#')
            return false;
        if (!int.TryParse(s.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out var v))
            return false;
        rgb = new Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }
}

public enum LinePattern { None = 0, Solid = 1, Dash = 2, Dot = 3 }

public sealed record LineStyle
{
    public LinePattern Pattern { get; init; } = LinePattern.Solid;
    public Rgb Color { get; init; } = Rgb.Black;
    public double Weight { get; init; } = 0.01; // inches
    public double Transparency { get; init; }
    public bool BeginArrow { get; init; }
    public bool EndArrow { get; init; }
}

public sealed record FillStyle
{
    public bool Enabled { get; init; } = true;
    public Rgb Color { get; init; } = Rgb.White;
    public double Transparency { get; init; }
}

public enum HAlign { Left = 0, Center = 1, Right = 2, Justify = 3 }
public enum VAlign { Top = 0, Middle = 1, Bottom = 2 }

public sealed record CharStyle
{
    public string? Font { get; init; }
    public double Size { get; init; } = 12.0 / 72.0; // inches (12pt)
    public Rgb Color { get; init; } = Rgb.Black;
    public bool Bold { get; init; }
    public bool Italic { get; init; }
    public bool Underline { get; init; }
}

public sealed record TextRun(string Text, CharStyle Style);

public sealed class TextParagraph
{
    public HAlign Align { get; set; } = HAlign.Center;
    public double? LineSpacing { get; set; }
    public List<TextRun> Runs { get; } = [];
}

public sealed class ShapeText
{
    public List<TextParagraph> Paragraphs { get; } = [];
    public VAlign VerticalAlign { get; set; } = VAlign.Middle;
    public double? LeftMargin { get; set; }
    public double? RightMargin { get; set; }
    public double? TopMargin { get; set; }
    public double? BottomMargin { get; set; }
    public bool IsEmpty => Paragraphs.All(p => p.Runs.All(r => r.Text.Length == 0));
}

// ---- Geometry (local shape coordinates, inches, Y up, origin = shape's bottom-left) ----

public abstract record PathSegment;
public sealed record MoveTo(double X, double Y) : PathSegment;
public sealed record LineTo(double X, double Y) : PathSegment;
public sealed record CubicTo(double C1X, double C1Y, double C2X, double C2Y, double X, double Y) : PathSegment;
public sealed record ClosePath : PathSegment;

public sealed class Geometry
{
    public List<PathSegment> Segments { get; } = [];
    public bool NoFill { get; set; }
    public bool NoLine { get; set; }
}

public enum ShapeKind { Shape, Group, Image }

public sealed class Shape
{
    public ShapeKind Kind { get; set; } = ShapeKind.Shape;
    public string? Name { get; set; }

    // Placement on the parent (page or group), inches, Y up.
    public double X { get; set; }       // left
    public double Y { get; set; }       // bottom
    public double Width { get; set; }
    public double Height { get; set; }
    public double Angle { get; set; }   // radians, counter-clockwise, around the shape centre
    public bool FlipX { get; set; }
    public bool FlipY { get; set; }

    public List<Geometry> Geometries { get; } = [];
    public LineStyle Line { get; set; } = new();
    public FillStyle Fill { get; set; } = new();
    public ShapeText? Text { get; set; }
    public List<string> LayerNames { get; } = [];
    public List<Shape> Children { get; } = [];

    /// <summary>For <see cref="ShapeKind.Image"/>: raw image bytes and file extension ("png", "jpeg", ...).</summary>
    public byte[]? ImageData { get; set; }
    public string? ImageExtension { get; set; }

    public string? Hyperlink { get; set; }
}
