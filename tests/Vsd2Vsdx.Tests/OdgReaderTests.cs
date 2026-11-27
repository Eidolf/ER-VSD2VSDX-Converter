using System.IO.Compression;
using System.Xml.Linq;
using Vsd2Vsdx.Core.Conversion;
using Vsd2Vsdx.Core.Model;
using Vsd2Vsdx.Providers.LibreOffice;

namespace Vsd2Vsdx.Tests;

public class OdgReaderTests
{
    [Fact]
    public async Task LibreOffice_provider_rejects_a_target_hard_linked_to_the_source()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
            return;

        using var t = new TempDir();
        var source = t.File("drawing.vsd", "preserve me");
        var target = Path.Combine(t.Path, "drawing.vsdx");
        Assert.True(TestHardLink.Create(target, source));
        using var provider = new LibreOfficeProvider();

        var result = await provider.ConvertAsync(new ConversionRequest(source, target, new ConversionOptions()), default);

        Assert.Equal(ConversionErrorKind.InvalidTarget, result.ErrorKind);
        Assert.Equal("preserve me", File.ReadAllText(source));
    }

    [Theory]
    [InlineData("2.54cm", 1.0)]
    [InlineData("25.4mm", 1.0)]
    [InlineData("72pt", 1.0)]
    [InlineData("1in", 1.0)]
    [InlineData("-1.27cm", -0.5)]
    public void Converts_odf_lengths_to_inches(string value, double inches)
        => Assert.Equal(inches, OdgReader.Length(value)!.Value, 9);

    [Fact]
    public void Unknown_units_are_rejected()
        => Assert.Null(OdgReader.Length("3furlongs"));

    [Fact]
    public void Place_flips_y_to_a_bottom_left_origin()
    {
        // 1x1 in box, 2 in from the top of an 11 in page => bottom at 11 - 2 - 1 = 8.
        var (x, y, angle) = OdgReader.Place(0.5, 2, 1, 1, null, 11);
        Assert.Equal(0.5, x, 9);
        Assert.Equal(8, y, 9);
        Assert.Equal(0, angle);
    }

    [Fact]
    public void Place_with_rotation_keeps_the_centre_where_odf_puts_it()
    {
        // Rotate a 2x1 box by 90° about its top-left, then translate to (5,5) (Y down).
        // ODF maps local (x,y) -> (x cos a + y sin a, -x sin a + y cos a) + t.
        // Centre (1, 0.5) -> (0.5, -1) + (5,5) = (5.5, 4).
        var (x, y, angle) = OdgReader.Place(null, null, 2, 1, "rotate (1.5707963267949) translate (5in 5in)", 10);
        Assert.Equal(Math.PI / 2, angle, 9);
        Assert.Equal(5.5 - 1, x, 6);            // centre x - w/2
        Assert.Equal(10 - 4 - 0.5, y, 6);       // page h - centre y - h/2
    }

    [Fact]
    public void Reads_a_real_libreoffice_import_with_pages_text_and_formatting()
    {
        var reader = new OdgReader();
        var d = reader.Read(TestData.Path("tdf76829-datetime-format.odg"));

        Assert.Equal(2, d.Pages.Count);
        // A4 landscape: 29.7 x 21 cm
        Assert.Equal(29.7 / 2.54, d.Pages[0].Width, 3);
        Assert.Equal(21 / 2.54, d.Pages[0].Height, 3);

        var texts = AllShapes(d).Where(s => s.Text is not null)
            .Select(s => string.Concat(s.Text!.Paragraphs.SelectMany(p => p.Runs).Select(r => r.Text)))
            .ToList();
        Assert.Contains("Fertigstellungsphase III - Versuche", texts);
        Assert.Contains("11/30/2005", texts);

        // Solid fills come through with their colour.
        Assert.Contains(AllShapes(d), s => s.Fill.Enabled && s.Fill.Color == new Rgb(0xEC, 0xF9, 0xE6));

        // Every shape sits on the page.
        foreach (var page in d.Pages)
        {
            foreach (var s in page.Shapes)
            {
                Assert.InRange(s.X, -0.5, page.Width + 0.5);
                Assert.InRange(s.Y, -0.5, page.Height + 0.5);
            }
        }
    }

    [Fact]
    public void Gradient_fills_produce_a_warning()
    {
        var reader = new OdgReader();
        reader.Read(TestData.Path("tdf76829-datetime-format.odg"));
        Assert.Contains(reader.Warnings, w => w.Contains("gradient"));
    }

    [Fact]
    public void Group_children_are_relative_to_the_group()
    {
        var d = new OdgReader().Read(TestData.Path("tdf76829-datetime-format.odg"));
        var groups = AllShapes(d).Where(s => s.Kind == ShapeKind.Group && s.Children.Count > 0).ToList();
        Assert.NotEmpty(groups);
        foreach (var g in groups)
        {
            foreach (var c in g.Children)
            {
                Assert.InRange(c.X, -1e-6, g.Width + 1e-6);
                Assert.InRange(c.Y, -1e-6, g.Height + 1e-6);
            }
        }
    }

    internal static IEnumerable<Shape> AllShapes(Diagram d)
        => d.Pages.SelectMany(p => p.Shapes).SelectMany(Flatten);

    private static IEnumerable<Shape> Flatten(Shape s) => new[] { s }.Concat(s.Children.SelectMany(Flatten));
}

public class SvgPathParserTests
{
    [Fact]
    public void Parses_relative_commands_and_flips_y()
    {
        // Box 10x10 viewBox units, scaled 1:1 into a 10-unit-high shape.
        var g = SvgPathParser.Parse("M0 0h10v10h-10z", 1, 1, 10);
        var geo = Assert.Single(g);
        Assert.Equal(new MoveTo(0, 10), geo.Segments[0]);
        Assert.Equal(new LineTo(10, 10), geo.Segments[1]);
        Assert.Equal(new LineTo(10, 0), geo.Segments[2]);
        Assert.Equal(new LineTo(0, 0), geo.Segments[3]);
        Assert.IsType<ClosePath>(geo.Segments[4]);
        Assert.False(geo.NoFill);
    }

    [Fact]
    public void Smooth_curve_mirrors_the_previous_control_point()
    {
        var geo = Assert.Single(SvgPathParser.Parse("M0 0c1 0 2 0 3 0s2 0 3 0", 1, 1, 0));
        var second = Assert.IsType<CubicTo>(geo.Segments[2]);
        // previous c2 = (2,0), current = (3,0) => mirrored c1 = (4,0)
        Assert.Equal(4, second.C1X, 9);
        Assert.Equal(6, second.X, 9);
    }

    [Fact]
    public void Smooth_quadratic_curves_reflect_previous_quadratic_controls()
    {
        var geo = Assert.Single(SvgPathParser.Parse("M0 0Q3 3 6 0T12 0T18 0", 1, 1, 0));
        var second = Assert.IsType<CubicTo>(geo.Segments[2]);
        var third = Assert.IsType<CubicTo>(geo.Segments[3]);
        Assert.Equal(8, second.C1X, 9);
        Assert.Equal(2, second.C1Y, 9);
        Assert.Equal(14, third.C1X, 9);
        Assert.Equal(-2, third.C1Y, 9);
    }

    [Fact]
    public void Elliptical_arcs_are_rejected_instead_of_silently_becoming_lines()
    {
        var ex = Assert.Throws<InvalidDataException>(() =>
            SvgPathParser.Parse("M0 0A5 5 0 0 1 10 0", 1, 1, 0));
        Assert.Contains("elliptical arcs", ex.Message);
    }

    [Fact]
    public void Numbers_after_close_are_rejected_instead_of_repeating_the_close_command()
    {
        Assert.Throws<InvalidDataException>(() => SvgPathParser.Parse("M0 0L1 1z2 2", 1, 1, 0));
    }

    [Fact]
    public void Open_subpaths_are_not_filled_and_each_moveto_starts_a_new_geometry()
    {
        var g = SvgPathParser.Parse("M0 0l4 0M0 2l4 0", 1, 1, 2);
        Assert.Equal(2, g.Count);
        Assert.All(g, x => Assert.True(x.NoFill));
    }

    [Fact]
    public void Implicit_lineto_after_moveto_and_exponents()
    {
        var geo = Assert.Single(SvgPathParser.Parse("M0,0 1e1,0 10 10", 1, 1, 0));
        Assert.Equal(new LineTo(10, 0), geo.Segments[1]);
        Assert.Equal(new LineTo(10, -10), geo.Segments[2]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("M0")]
    [InlineData("M0 0zM0 0z")]   // degenerate subpaths from LibreOffice
    public void Malformed_or_degenerate_paths_yield_no_geometry(string d)
        => Assert.Empty(SvgPathParser.Parse(d, 1, 1, 1));

    [Fact]
    public void Degenerate_subpaths_are_discarded_without_losing_drawn_subpaths()
    {
        var geometry = Assert.Single(SvgPathParser.Parse("M0 0zM1 1L2 2zM3 3z", 1, 1, 0));
        Assert.Equal(new MoveTo(1, -1), geometry.Segments[0]);
        Assert.Equal(new LineTo(2, -2), geometry.Segments[1]);
        Assert.IsType<ClosePath>(geometry.Segments[2]);
    }
}

public sealed class LibreOfficeFactAttribute : FactAttribute
{
    public LibreOfficeFactAttribute()
    {
        if (SofficeLocator.Find() is null)
            Skip = "LibreOffice is not installed.";
    }
}

public sealed class LibreOfficeTheoryAttribute : TheoryAttribute
{
    public LibreOfficeTheoryAttribute()
    {
        if (SofficeLocator.Find() is null)
            Skip = "LibreOffice is not installed.";
    }
}

public class LibreOfficeIntegrationTests
{
    private static readonly XNamespace V = "http://schemas.microsoft.com/office/visio/2012/main";

    [LibreOfficeFact]
    public async Task Separate_provider_instances_can_convert_concurrently()
    {
        using var t = new TempDir();
        using var first = new LibreOfficeProvider();
        using var second = new LibreOfficeProvider();
        var source = TestData.Path("Visio11PlanWithDimensions.vsd");
        var firstRequest = new ConversionRequest(source, Path.Combine(t.Path, "first.vsdx"), new ConversionOptions());
        var secondRequest = new ConversionRequest(source, Path.Combine(t.Path, "second.vsdx"), new ConversionOptions());

        var results = await Task.WhenAll(first.ConvertAsync(firstRequest, default), second.ConvertAsync(secondRequest, default));

        Assert.All(results, r => Assert.True(r.Status == ConversionStatus.SucceededWithWarnings, r.ErrorMessage));
        Assert.True(File.Exists(firstRequest.TargetPath));
        Assert.True(File.Exists(secondRequest.TargetPath));
    }

    public class LibreOfficeProviderSafetyTests
    {
        [Fact]
        public async Task Source_cannot_be_used_as_target()
        {
            using var t = new TempDir();
            var source = Path.Combine(t.Path, "drawing.vsd");
            File.Copy(TestData.Path("Visio11PlanWithDimensions.vsd"), source);
            var before = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source));
            using var provider = new LibreOfficeProvider();

            var result = await provider.ConvertAsync(
                new ConversionRequest(source, Path.Combine(t.Path, ".", "drawing.vsd"), new ConversionOptions()), default);

            Assert.Equal(ConversionStatus.Failed, result.Status);
            Assert.Equal(ConversionErrorKind.InvalidTarget, result.ErrorKind);
            Assert.Equal(before, System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source)));
        }
    }

    [LibreOfficeTheory]
    [InlineData("Visio11PlanWithDimensions.vsd", 1)]
    [InlineData("tdf76829-datetime-format.vsd", 2)]
    [InlineData("bitmaps2.vsd", 1)]
    public async Task Converts_real_vsd_files_to_valid_vsdx(string file, int expectedPages)
    {
        using var t = new TempDir();
        using var provider = new LibreOfficeProvider();
        var source = TestData.Path(file);
        var target = Path.Combine(t.Path, "out", Path.ChangeExtension(file, ".vsdx"));
        var hashBefore = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source)));

        var result = await provider.ConvertAsync(new ConversionRequest(source, target, new ConversionOptions()), default);

        Assert.True(result.Status == ConversionStatus.SucceededWithWarnings, result.ErrorMessage);
        Assert.Equal(hashBefore, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source))));

        using var zip = ZipFile.OpenRead(target);
        using var pagesStream = zip.GetEntry("visio/pages/pages.xml")!.Open();
        Assert.Equal(expectedPages, XDocument.Load(pagesStream).Descendants(V + "Page").Count());
        Assert.NotEmpty(result.Warnings);
    }

    [LibreOfficeFact]
    public async Task Bitmaps_are_embedded_as_media_parts()
    {
        using var t = new TempDir();
        using var provider = new LibreOfficeProvider();
        var target = Path.Combine(t.Path, "b.vsdx");
        var r = await provider.ConvertAsync(new ConversionRequest(TestData.Path("bitmaps2.vsd"), target, new ConversionOptions()), default);
        Assert.Equal(ConversionStatus.SucceededWithWarnings, r.Status);

        using var zip = ZipFile.OpenRead(target);
        Assert.Equal(2, zip.Entries.Count(e => e.FullName.StartsWith("visio/media/", StringComparison.Ordinal)));
    }

    [LibreOfficeFact]
    public async Task Truncated_file_fails_cleanly_without_creating_a_target()
    {
        using var t = new TempDir();
        var bytes = File.ReadAllBytes(TestData.Path("Visio11PlanWithDimensions.vsd"));
        var source = Path.Combine(t.Path, "truncated.vsd");
        File.WriteAllBytes(source, bytes[..20000]);
        var target = Path.Combine(t.Path, "truncated.vsdx");

        using var provider = new LibreOfficeProvider();
        var r = await provider.ConvertAsync(new ConversionRequest(source, target, new ConversionOptions()), default);

        Assert.Equal(ConversionStatus.Failed, r.Status);
        Assert.Equal(ConversionErrorKind.CorruptOrNotVisio, r.ErrorKind);
        Assert.False(File.Exists(target));
    }

    [LibreOfficeFact]
    public async Task Paths_with_spaces_and_umlauts_work()
    {
        using var t = new TempDir();
        var dir = Path.Combine(t.Path, "Mein Ordner ä ö ü");
        Directory.CreateDirectory(dir);
        var source = Path.Combine(dir, "Plan (Entwurf) #1.vsd");
        File.Copy(TestData.Path("Visio11PlanWithDimensions.vsd"), source);

        using var provider = new LibreOfficeProvider();
        var target = Path.ChangeExtension(source, ".vsdx");
        var r = await provider.ConvertAsync(new ConversionRequest(source, target, new ConversionOptions()), default);

        Assert.True(r.Status == ConversionStatus.SucceededWithWarnings, r.ErrorMessage);
        Assert.True(File.Exists(target));
    }
}
