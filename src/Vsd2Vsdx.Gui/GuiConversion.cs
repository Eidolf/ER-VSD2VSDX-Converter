using System.Text;
using Serilog;
using Vsd2Vsdx.Core.Conversion;
using Vsd2Vsdx.Core.Reporting;
using Vsd2Vsdx.Hosting;

namespace Vsd2Vsdx.Gui;

public static class GuiConversion
{
    public static string? FindSelectedLibreOffice(string path)
    {
        if (File.Exists(path))
        {
            var name = Path.GetFileName(path);
            return (OperatingSystem.IsWindows()
                    ? name.Equals("soffice.exe", StringComparison.OrdinalIgnoreCase)
                    : name is "soffice" or "libreoffice")
                ? Path.GetFullPath(path) : null;
        }

        var executable = OperatingSystem.IsWindows() ? "soffice.exe" : "soffice";
        foreach (var relative in new[] { executable, Path.Combine("program", executable),
                     Path.Combine("App", "libreoffice", "program", executable),
                     Path.Combine("libreoffice", "program", executable) })
        {
            var candidate = Path.Combine(path, relative);
            if (File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }
        return null;
    }

    public static async Task<(BatchReport Report, string? ReportPath, string? ReportError)> RunAsync(
        string source, bool folder, string destination, string? soffice, string providerId,
        ILogger log, IProgress<BatchProgress>? progress = null)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(destination))
            throw new ArgumentException("Bitte Quelle und Zielordner auswählen.");
        if (!Directory.Exists(destination))
            throw new DirectoryNotFoundException("Der Zielordner existiert nicht: " + destination);
        if (folder && !Directory.Exists(source))
            throw new DirectoryNotFoundException("Der Quellordner existiert nicht: " + source);
        if (!folder && (!File.Exists(source) || !Path.GetExtension(source).Equals(".vsd", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Bitte eine vorhandene .vsd-Datei auswählen.");
        if (soffice is not null && FindSelectedLibreOffice(soffice) is null)
            throw new ArgumentException("Die ausgewählte LibreOffice-Datei ist nicht mehr vorhanden.");

        var scanErrors = new List<string>();
        var sources = folder
            ? SourceDiscovery.Enumerate(source, true, (path, ex) => scanErrors.Add($"{path}: {ex.Message}")).ToList()
            : new List<string> { source };
        if (scanErrors.Count > 0)
            throw new IOException("Der Quellordner konnte nicht vollständig gelesen werden:\n" + string.Join("\n", scanErrors));
        if (sources.Count == 0)
            throw new ArgumentException("Keine .vsd-Dateien im Quellordner gefunden.");

        var registry = AppHost.CreateRegistry(log, soffice);
        try
        {
            var provider = registry.Resolve(providerId);
            if (soffice is not null && provider.Id == "libreoffice" &&
                !string.Equals(Path.GetFullPath(soffice), provider.CheckAvailability().Detail,
                    OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new IOException("Die ausgewählte LibreOffice-Datei ist nicht mehr verfügbar. Bitte erneut auswählen.");
            var report = await new BatchConverter(provider).RunAsync(sources, new BatchOptions
            {
                OutputDirectory = destination,
                SourceRoot = folder ? source : null,
                Collision = CollisionPolicy.Skip,
            }, progress);

            try
            {
                var reportPath = Path.Combine(destination, $"vsd2vsdx-report-{Guid.NewGuid():N}.txt");
                if (PathSafety.CreateSourceSet(sources).Contains(reportPath))
                    throw new IOException("Der Berichtspfad verweist auf eine Quelldatei.");
                using var stream = new FileStream(reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                using var writer = new StreamWriter(stream, new UTF8Encoding(false));
                ReportWriter.Write(report, writer, ReportFormat.Txt);
                return (report, reportPath, null);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return (report, null, ex.Message);
            }
        }
        finally
        {
            AppHost.DisposeProviders(registry);
        }
    }
}
