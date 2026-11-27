using System.Text.Json;
using Vsd2Vsdx.Cli;
using Vsd2Vsdx.Core.Conversion;
using Vsd2Vsdx.Core.Reporting;

namespace Vsd2Vsdx.Tests;

public class CliParserTests
{
    [Fact]
    public void No_arguments_shows_help()
        => Assert.Equal(Command.Help, CliParser.Parse([]).Command);

    [Fact]
    public void Parses_folder_command_with_options()
    {
        var o = CliParser.Parse(["convert-folder", "/data/in", "--recursive", "-o", "/data/out", "--on-exists", "rename", "-j", "8"]);
        Assert.Equal(Command.ConvertFolder, o.Command);
        Assert.Equal(["/data/in"], o.Inputs);
        Assert.True(o.Recursive);
        Assert.Equal("/data/out", o.OutputDirectory);
        Assert.Equal(CollisionPolicy.Rename, o.Collision);
        Assert.Equal(8, o.Workers);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("convert")]                       // no input
    [InlineData("convert-folder")]                // no folder
    [InlineData("convert-folder,a,b")]            // two folders
    [InlineData("convert,a.vsd,--workers,0")]
    [InlineData("convert,a.vsd,--workers,abc")]
    [InlineData("convert,a.vsd,--on-exists,maybe")]
    [InlineData("convert,a.vsd,--timeout,-5")]
    [InlineData("convert,a.vsd,--bogus")]
    [InlineData("convert,a.vsd,-o")]              // missing value
    public void Rejects_invalid_arguments(string joined)
        => Assert.Throws<CliParseException>(() => CliParser.Parse(joined.Split(',')));

    [Fact]
    public void Double_dash_passes_remaining_as_files()
    {
        var o = CliParser.Parse(["convert", "--", "-weird-name.vsd"]);
        Assert.Equal(["-weird-name.vsd"], o.Inputs);
    }
}

public class OutputPathResolverTests
{
    [Fact]
    public void Defaults_to_next_to_the_source()
    {
        var r = OutputPathResolver.Resolve(Path.Combine("/data", "in", "a.vsd"), null, null);
        Assert.Equal(Path.GetFullPath(Path.Combine("/data", "in", "a.vsdx")), r);
    }

    [Fact]
    public void Preserves_structure_below_the_source_root()
    {
        var r = OutputPathResolver.Resolve(Path.Combine("/data", "in", "x", "a.vsd"), Path.Combine("/data", "out"), Path.Combine("/data", "in"));
        Assert.Equal(Path.GetFullPath(Path.Combine("/data", "out", "x", "a.vsdx")), r);
    }

    [Fact]
    public void A_source_outside_the_root_stays_inside_the_output_folder()
    {
        var r = OutputPathResolver.Resolve(Path.Combine("/elsewhere", "a.vsd"), Path.Combine("/data", "out"), Path.Combine("/data", "in"));
        Assert.Equal(Path.GetFullPath(Path.Combine("/data", "out", "a.vsdx")), r);
    }
}

public class ReportWriterTests
{
    private static BatchReport Report()
    {
        var now = DateTimeOffset.Parse("2026-01-02T03:04:05Z");
        return new BatchReport
        {
            StartedAt = now,
            FinishedAt = now.AddSeconds(90),
            ProviderId = "libreoffice",
            Results =
            [
                new ConversionResult
                {
                    SourcePath = "/in/a.vsd", TargetPath = "/out/a.vsdx", Status = ConversionStatus.SucceededWithWarnings,
                    Warnings = ["Layers lost"], Duration = TimeSpan.FromSeconds(1.5),
                },
                new ConversionResult
                {
                    SourcePath = "/in/=cmd.vsd", Status = ConversionStatus.Failed,
                    ErrorKind = ConversionErrorKind.CorruptOrNotVisio, ErrorMessage = "Broken; \"quoted\"",
                },
                new ConversionResult { SourcePath = "/in/c.vsd", Status = ConversionStatus.Skipped, ErrorMessage = "exists" },
            ],
        };
    }

    [Fact]
    public void Txt_contains_the_summary_and_errors()
    {
        var w = new StringWriter();
        ReportWriter.Write(Report(), w, ReportFormat.Txt);
        var s = w.ToString();
        Assert.Contains("Converted: 1", s);
        Assert.Contains("With warnings: 1", s);
        Assert.Contains("/in/a.vsd", s);
        Assert.Contains("Layers lost", s);
        Assert.Contains("Failed:    1", s);
        Assert.Contains("Skipped:   1", s);
        Assert.Contains("Broken; \"quoted\"", s);
        Assert.Contains("1:30", s);
    }

    [Fact]
    public void Csv_escapes_quotes_and_preserves_a_safe_absolute_path()
    {
        var w = new StringWriter();
        ReportWriter.Write(Report(), w, ReportFormat.Csv);
        var lines = w.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length);
        Assert.Contains("\"Broken; \"\"quoted\"\"\"", lines[2]);
        Assert.Contains("\"/in/=cmd.vsd\"", lines[2]);
    }

    [Theory]
    [InlineData("=cmd", "\"'=cmd\"")]
    [InlineData("+cmd", "\"'+cmd\"")]
    [InlineData("-cmd", "\"'-cmd\"")]
    [InlineData("@cmd", "\"'@cmd\"")]
    [InlineData("\tcmd", "\"'\tcmd\"")]
    [InlineData("\rcmd", "\"'\rcmd\"")]
    public void Csv_neutralises_fields_starting_with_formula_characters(string value, string expected)
        => Assert.Equal(expected, ReportWriter.Csv(value));

    [Fact]
    public void Json_is_valid_and_has_the_expected_shape()
    {
        var w = new StringWriter();
        ReportWriter.Write(Report(), w, ReportFormat.Json);
        using var doc = JsonDocument.Parse(w.ToString());
        var root = doc.RootElement;
        Assert.Equal("libreoffice", root.GetProperty("provider").GetString());
        Assert.Equal(1, root.GetProperty("summary").GetProperty("succeeded").GetInt32());
        Assert.Equal(1, root.GetProperty("summary").GetProperty("succeededWithWarnings").GetInt32());
        Assert.Equal("succeededWithWarnings", root.GetProperty("results")[0].GetProperty("status").GetString());
        Assert.Equal(3, root.GetProperty("results").GetArrayLength());
        Assert.Equal("corruptOrNotVisio", root.GetProperty("results")[1].GetProperty("errorKind").GetString());
    }

    public class CliIntegrationTests
    {
        [Theory]
        [InlineData("--report")]
        [InlineData("--log-file")]
        public async Task Refuses_report_or_log_paths_that_alias_an_input_before_writing(string option)
        {
            using var t = new TempDir();
            var source = t.File("drawing.vsd", "preserve me");
            var options = CliParser.Parse(["convert", source, option, source]);
            var stderr = new StringWriter();

            var code = await Program.RunAsync(options, default, new StringWriter(), stderr);

            Assert.Equal(ExitCodes.InvalidArguments, code);
            Assert.Contains("refusing to write", stderr.ToString());
            Assert.Equal("preserve me", File.ReadAllText(source));
        }

        [Theory]
        [InlineData("--report")]
        [InlineData("--log-file")]
        public async Task Refuses_report_or_log_hard_links_to_an_input_before_writing(string option)
        {
            if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
                return;

            using var t = new TempDir();
            var source = t.File("drawing.vsd", "preserve me");
            var alias = Path.Combine(t.Path, "alias.vsd");
            Assert.True(TestHardLink.Create(alias, source));
            var options = CliParser.Parse(["convert", source, option, alias]);

            var code = await Program.RunAsync(options, default, new StringWriter(), new StringWriter());

            Assert.Equal(ExitCodes.InvalidArguments, code);
            Assert.Equal("preserve me", File.ReadAllText(source));
        }

        [LibreOfficeFact]
        public async Task Warnings_are_visible_in_quiet_mode_and_reported_with_a_distinct_exit_code()
        {
            using var t = new TempDir();
            var source = Path.Combine(t.Path, "drawing.vsd");
            File.Copy(TestData.Path("Visio11PlanWithDimensions.vsd"), source);
            var report = Path.Combine(t.Path, "report.json");
            var options = CliParser.Parse(["convert", source, "--quiet", "--log-level", "error", "--report", report]);
            var stderr = new StringWriter();

            var code = await Program.RunAsync(options, default, new StringWriter(), stderr);

            Assert.Equal(ExitCodes.ConvertedWithWarnings, code);
            Assert.Contains("converted with warnings", stderr.ToString());
            Assert.Contains("additional losses may be undetected", stderr.ToString());
            using var json = JsonDocument.Parse(File.ReadAllText(report));
            Assert.Equal("succeededWithWarnings", json.RootElement.GetProperty("results")[0].GetProperty("status").GetString());
            Assert.NotEmpty(json.RootElement.GetProperty("results")[0].GetProperty("warnings").EnumerateArray());
        }

        [LibreOfficeFact]
        public async Task Report_write_failure_does_not_return_success()
        {
            using var t = new TempDir();
            var source = Path.Combine(t.Path, "drawing.vsd");
            File.Copy(TestData.Path("Visio11PlanWithDimensions.vsd"), source);
            var options = CliParser.Parse(["convert", source, "--quiet", "--report", t.Path]);

            var code = await Program.RunAsync(options, default, new StringWriter(), new StringWriter());

            Assert.Equal(ExitCodes.SomeFailed, code);
        }
    }

    [Fact]
    public void Json_file_has_no_bom_csv_does()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vsd2vsdx-report-" + Guid.NewGuid().ToString("N"));
        try
        {
            var json = Path.Combine(dir, "r.json");
            var csv = Path.Combine(dir, "r.csv");
            ReportWriter.Write(Report(), json);
            ReportWriter.Write(Report(), csv);
            Assert.False(File.ReadAllBytes(json).Take(3).SequenceEqual<byte>([0xEF, 0xBB, 0xBF]));
            Assert.True(File.ReadAllBytes(csv).Take(3).SequenceEqual<byte>([0xEF, 0xBB, 0xBF]));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
