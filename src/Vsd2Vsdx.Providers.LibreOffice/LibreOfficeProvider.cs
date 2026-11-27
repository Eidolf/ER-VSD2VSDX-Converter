using System.Diagnostics;
using Vsd2Vsdx.Core.Conversion;
using Vsd2Vsdx.Core.Vsdx;

namespace Vsd2Vsdx.Providers.LibreOffice;

/// <summary>
/// LibreOffice conversion path: LibreOffice (libvisio) imports the VSD and saves ODG,
/// <see cref="OdgReader"/> maps that into the neutral model, and <see cref="VsdxWriter"/>
/// writes the VSDX. LibreOffice itself cannot export VSDX (see docs/FEASIBILITY.md).
/// </summary>
public sealed class LibreOfficeProvider : IConversionProvider, IDisposable
{
    private readonly string? _explicitPath;
    private readonly Lazy<string?> _soffice;
    private readonly Lazy<SofficeRunner?> _runner;

    public LibreOfficeProvider() : this(null) { }

    public LibreOfficeProvider(string? sofficePath)
    {
        _explicitPath = sofficePath;
        _soffice = new Lazy<string?>(() => SofficeLocator.Find(_explicitPath));
        _runner = new Lazy<SofficeRunner?>(() => _soffice.Value is { } p ? new SofficeRunner(p) : null);
    }

    public string Id => "libreoffice";
    public string DisplayName => "LibreOffice";
    public int Priority => 10;

    public ProviderCapabilities Capabilities =>
        ProviderCapabilities.Geometry | ProviderCapabilities.Text | ProviderCapabilities.Formatting
        | ProviderCapabilities.Images | ProviderCapabilities.MultiPage | ProviderCapabilities.PageSize;

    /// <summary>Limitations that cannot be checked reliably after the Visio import.</summary>
    public static readonly IReadOnlyList<string> KnownLimitations =
    [
        ConversionResult.UnverifiedFidelityWarning,
        "Original layers, master/stencil links and connector glue cannot be preserved by this conversion path.",
        "Live text fields, shape data, hyperlinks, macros and ShapeSheet formulas may not be preserved.",
        "The original file has not been checked for every unsupported feature; additional losses may be undetected.",
    ];

    public ProviderAvailability CheckAvailability()
        => _soffice.Value is { } path
            ? ProviderAvailability.Available(path)
            : ProviderAvailability.Unavailable(
                $"LibreOffice was not found. Install it, place a portable copy in a 'libreoffice' folder next to the app, or set {SofficeLocator.EnvironmentVariable}.");

    public async Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        ConversionResult Fail(ConversionErrorKind kind, string message)
            => ConversionResult.Fail(request, kind, message, Id, sw.Elapsed);

        try
        {
            if (PathSafety.RefersToSameFile(request.SourcePath, request.TargetPath))
                return Fail(ConversionErrorKind.InvalidTarget, "The target path must not refer to the source file.");
        }
        catch (IOException ex)
        {
            return Fail(ConversionErrorKind.InvalidTarget, ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ConversionErrorKind.AccessDenied, ex.Message);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return Fail(ConversionErrorKind.InvalidTarget, ex.Message);
        }

        if (_runner.Value is not { } runner)
            return Fail(ConversionErrorKind.ProviderUnavailable, CheckAvailability().Detail);

        var precheck = SourceInspector.Inspect(request.SourcePath);
        if (precheck is { } problem)
            return Fail(problem.Kind, problem.Message);

        // All intermediate files live in a private temp dir; the target is only touched
        // by the final move, so a failed or cancelled run never leaves a partial .vsdx.
        var work = Path.Combine(Path.GetTempPath(), "vsd2vsdx-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(work);

            // Copy the source under a neutral name: avoids LibreOffice choking on unusual
            // characters in paths and makes sure the original is never opened for writing.
            var input = Path.Combine(work, "input" + Path.GetExtension(request.SourcePath).ToLowerInvariant());
            File.Copy(request.SourcePath, input);

            var run = await runner.ConvertToOdgAsync(input, work, request.Options.Timeout, cancellationToken).ConfigureAwait(false);
            if (run.TimedOut)
                return Fail(ConversionErrorKind.Timeout, $"Conversion took longer than {request.Options.Timeout.TotalSeconds:0} s and was stopped.");

            // soffice returns exit code 0 even when loading fails, so the output file is
            // the only trustworthy success signal.
            var odg = Path.Combine(work, "input.odg");
            if (!File.Exists(odg))
            {
                return Fail(ConversionErrorKind.CorruptOrNotVisio,
                    run.Output.Contains("could not be loaded", StringComparison.OrdinalIgnoreCase)
                        ? "LibreOffice could not read the file. It is damaged, encrypted, or not a Visio drawing."
                        : "LibreOffice produced no output. " + run.Output);
            }

            var reader = new OdgReader();
            var diagram = reader.Read(odg);

            var tmpTarget = Path.Combine(work, "output.vsdx");
            new VsdxWriter().Write(diagram, tmpTarget);

            var targetDir = Path.GetDirectoryName(Path.GetFullPath(request.TargetPath));
            if (!string.IsNullOrEmpty(targetDir))
                Directory.CreateDirectory(targetDir);
            File.Move(tmpTarget, request.TargetPath, overwrite: true);

            var warnings = new List<string>(KnownLimitations);
            warnings.AddRange(reader.Warnings.Distinct());

            return new ConversionResult
            {
                SourcePath = request.SourcePath,
                TargetPath = request.TargetPath,
                Status = ConversionStatus.SucceededWithWarnings,
                Warnings = warnings,
                ProviderId = Id,
                Duration = sw.Elapsed,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Fail(ConversionErrorKind.Cancelled, "Cancelled.");
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ConversionErrorKind.AccessDenied, ex.Message);
        }
        catch (IOException ex) when (ErrorClassifier.IsDiskFull(ex))
        {
            return Fail(ConversionErrorKind.DiskFull, "Not enough disk space: " + ex.Message);
        }
        catch (FileNotFoundException ex)
        {
            return Fail(ConversionErrorKind.SourceNotFound, ex.Message);
        }
        catch (Exception ex) when (ex is System.Xml.XmlException or InvalidDataException)
        {
            return Fail(ConversionErrorKind.UnsupportedFeature, "The imported drawing could not be translated: " + ex.Message);
        }
        catch (IOException ex)
        {
            return Fail(ConversionErrorKind.Unknown, ex.Message);
        }
        finally
        {
            TryDeleteDirectory(work);
        }
    }

    private static void TryDeleteDirectory(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Leave it to the OS temp cleanup rather than fail a finished conversion.
        }
    }

    public void Dispose()
    {
        if (_runner.IsValueCreated)
            _runner.Value?.Dispose();
    }
}
