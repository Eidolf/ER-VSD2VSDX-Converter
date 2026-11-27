using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vsd2Vsdx.Core.Conversion;

namespace Vsd2Vsdx.Core.Reporting;

public enum ReportFormat { Txt, Csv, Json }

public static class ReportWriter
{
    public static ReportFormat FormatFromPath(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".csv" => ReportFormat.Csv,
        ".json" => ReportFormat.Json,
        _ => ReportFormat.Txt,
    };

    public static void Write(BatchReport report, string path, ReportFormat? format = null)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var fmt = format ?? FormatFromPath(path);
        // Excel only reads umlauts in a CSV correctly when a BOM is present, but a BOM
        // breaks strict JSON parsers, so write it for CSV only.
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: fmt == ReportFormat.Csv);
        using var w = new StreamWriter(path, false, encoding);
        Write(report, w, fmt);
    }

    public static void Write(BatchReport report, TextWriter w, ReportFormat format)
    {
        switch (format)
        {
            case ReportFormat.Txt: WriteTxt(report, w); break;
            case ReportFormat.Csv: WriteCsv(report, w); break;
            case ReportFormat.Json: WriteJson(report, w); break;
        }
    }

    private static void WriteTxt(BatchReport r, TextWriter w)
    {
        w.WriteLine("VSD to VSDX conversion report");
        w.WriteLine(new string('=', 40));
        w.WriteLine($"Started:   {r.StartedAt:yyyy-MM-dd HH:mm:ss}");
        w.WriteLine($"Finished:  {r.FinishedAt:yyyy-MM-dd HH:mm:ss}");
        w.WriteLine($"Duration:  {FormatDuration(r.Elapsed)}");
        w.WriteLine($"Engine:    {r.ProviderId}");
        if (r.Cancelled)
            w.WriteLine("Status:    CANCELLED");
        w.WriteLine();
        w.WriteLine($"Total:     {r.Total}");
        w.WriteLine($"Converted: {r.Succeeded}");
        w.WriteLine($"  With warnings: {r.SucceededWithWarnings}");
        w.WriteLine($"Failed:    {r.Failed}");
        w.WriteLine($"Skipped:   {r.Skipped}");

        var failed = r.Results.Where(x => x.Status == ConversionStatus.Failed).ToList();
        if (failed.Count > 0)
        {
            w.WriteLine();
            w.WriteLine("Failed files");
            w.WriteLine(new string('-', 40));
            foreach (var f in failed)
            {
                w.WriteLine(f.SourcePath);
                w.WriteLine($"    [{f.ErrorKind}] {f.ErrorMessage}");
            }
        }

        var skipped = r.Results.Where(x => x.Status == ConversionStatus.Skipped).ToList();
        if (skipped.Count > 0)
        {
            w.WriteLine();
            w.WriteLine("Skipped files");
            w.WriteLine(new string('-', 40));
            foreach (var s in skipped)
                w.WriteLine($"{s.SourcePath}  ({s.ErrorMessage})");
        }

        var warned = r.Results.Where(x => x.Warnings.Count > 0).ToList();
        if (warned.Count > 0)
        {
            w.WriteLine();
            w.WriteLine("Conversion warnings by file");
            w.WriteLine(new string('-', 40));
            foreach (var result in warned)
            {
                w.WriteLine(result.SourcePath);
                foreach (var warning in result.Warnings)
                    w.WriteLine($"    {warning}");
            }
        }
    }

    private static void WriteCsv(BatchReport r, TextWriter w)
    {
        w.WriteLine("Source;Target;Status;ErrorKind;Error;DurationSeconds;Warnings");
        foreach (var x in r.Results)
        {
            w.WriteLine(string.Join(';',
                Csv(x.SourcePath),
                Csv(x.TargetPath),
                Csv(x.Status.ToString()),
                Csv(x.ErrorKind == ConversionErrorKind.None ? "" : x.ErrorKind.ToString()),
                Csv(x.ErrorMessage),
                x.Duration.TotalSeconds.ToString("0.000", CultureInfo.InvariantCulture),
                Csv(string.Join(" | ", x.Warnings))));
        }
    }

    /// <summary>
    /// Quotes a CSV field. Fields starting with = + - @ are prefixed with ' so a
    /// crafted file name cannot become a spreadsheet formula.
    /// </summary>
    internal static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return "";
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static void WriteJson(BatchReport r, TextWriter w)
    {
        var dto = new
        {
            startedAt = r.StartedAt,
            finishedAt = r.FinishedAt,
            durationSeconds = Math.Round(r.Elapsed.TotalSeconds, 3),
            provider = r.ProviderId,
            cancelled = r.Cancelled,
            summary = new { total = r.Total, succeeded = r.Succeeded, succeededWithWarnings = r.SucceededWithWarnings, failed = r.Failed, skipped = r.Skipped },
            results = r.Results.Select(x => new
            {
                source = x.SourcePath,
                target = x.TargetPath,
                status = x.Status,
                errorKind = x.ErrorKind == ConversionErrorKind.None ? null : (ConversionErrorKind?)x.ErrorKind,
                error = x.ErrorMessage,
                durationSeconds = Math.Round(x.Duration.TotalSeconds, 3),
                warnings = x.Warnings,
            }),
        };
        w.Write(JsonSerializer.Serialize(dto, JsonOptions));
        w.WriteLine();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string FormatDuration(TimeSpan t)
        => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : t.ToString(@"m\:ss", CultureInfo.InvariantCulture);
}
