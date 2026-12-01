using System.Diagnostics;
using System.ComponentModel;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;
using System.Security;
using System.Xml;
using Microsoft.Win32;
using Vsd2Vsdx.Core.Conversion;

namespace Vsd2Vsdx.Providers.Visio;

public sealed class VisioProvider : IConversionProvider
{
    private readonly IVisioWorker _worker;
    private readonly SemaphoreSlim _conversionGate = new(1, 1);

    public VisioProvider() : this(new VisioWorker()) { }

    internal VisioProvider(IVisioWorker worker) => _worker = worker;

    public string Id => "visio";
    public string DisplayName => "Microsoft Visio";
    public int Priority => 20;

    public ProviderCapabilities Capabilities =>
        ProviderCapabilities.Geometry | ProviderCapabilities.Text | ProviderCapabilities.Formatting
        | ProviderCapabilities.Images | ProviderCapabilities.MultiPage | ProviderCapabilities.PageSize
        | ProviderCapabilities.Layers | ProviderCapabilities.Masters | ProviderCapabilities.ConnectorGlue
        | ProviderCapabilities.ShapeData | ProviderCapabilities.LiveTextFields
        | ProviderCapabilities.DocumentMetadata;

    public ProviderAvailability CheckAvailability() => _worker.CheckAvailability();

    public async Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        ConversionResult Fail(ConversionErrorKind kind, string message)
            => ConversionResult.Fail(request, kind, message, Id, stopwatch.Elapsed);

        try
        {
            if (PathSafety.RefersToSameFile(request.SourcePath, request.TargetPath))
                return Fail(ConversionErrorKind.InvalidTarget, "The target path must not refer to the source file.");
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ConversionErrorKind.AccessDenied, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException)
        {
            return Fail(ConversionErrorKind.InvalidTarget, ex.Message);
        }

        var availability = CheckAvailability();
        if (!availability.IsAvailable)
            return Fail(ConversionErrorKind.ProviderUnavailable, availability.Detail);

        if (SourceInspector.Inspect(request.SourcePath) is { } sourceProblem)
            return Fail(sourceProblem.Kind, sourceProblem.Message);

        if (!Path.GetExtension(request.TargetPath).Equals(".vsdx", StringComparison.OrdinalIgnoreCase))
            return Fail(ConversionErrorKind.InvalidTarget, "The target file must use the .vsdx extension.");

        if (request.Options.Timeout <= TimeSpan.Zero)
            return Fail(ConversionErrorKind.InvalidTarget, "The conversion timeout must be greater than zero.");

        var workDirectory = Path.Combine(Path.GetTempPath(), "vsd2vsdx-visio-" + Guid.NewGuid().ToString("N"));
        string? stagingPath = null;
        try
        {
            Directory.CreateDirectory(workDirectory);
            var inputPath = Path.Combine(workDirectory, "input.vsd");
            var outputPath = Path.Combine(workDirectory, "output.vsdx");
            var sourceHash = await HashFileAsync(request.SourcePath, cancellationToken).ConfigureAwait(false);
            File.Copy(request.SourcePath, inputPath);

            var remaining = request.Options.Timeout - stopwatch.Elapsed;
            if (remaining <= TimeSpan.Zero || !await _conversionGate.WaitAsync(remaining, cancellationToken).ConfigureAwait(false))
                return Fail(ConversionErrorKind.Timeout, $"Conversion waited longer than {request.Options.Timeout.TotalSeconds:0} seconds for the Visio worker.");
            VisioWorkerResult run;
            try
            {
                remaining = request.Options.Timeout - stopwatch.Elapsed;
                if (remaining <= TimeSpan.Zero)
                    return Fail(ConversionErrorKind.Timeout, $"Conversion waited longer than {request.Options.Timeout.TotalSeconds:0} seconds for the Visio worker.");
                run = await _worker.ConvertAsync(inputPath, outputPath, workDirectory, remaining, cancellationToken)
                    .ConfigureAwait(false);
            }
            finally
            {
                _conversionGate.Release();
            }
            if (run.Cancelled)
                return Fail(ConversionErrorKind.Cancelled, "Conversion cancelled.");
            if (run.TimedOut)
                return Fail(ConversionErrorKind.Timeout, run.Error ?? $"Visio did not finish within {request.Options.Timeout.TotalSeconds:0} seconds.");
            if (!run.Succeeded)
                return Fail(run.ErrorKind, run.Error ?? "The Visio worker failed without a diagnostic.");

            var package = VsdxPackageInspector.Inspect(outputPath);
            if (package is null)
                return Fail(ConversionErrorKind.UnsupportedFeature, "Visio saved a file that failed VSDX package validation.");

            var currentHash = await HashFileAsync(request.SourcePath, cancellationToken).ConfigureAwait(false);
            if (!CryptographicOperations.FixedTimeEquals(sourceHash, currentHash))
                return Fail(ConversionErrorKind.InvalidTarget, "The source file changed during conversion; output was not published.");

            var targetPath = Path.GetFullPath(request.TargetPath);
            var targetDirectory = Path.GetDirectoryName(targetPath)
                ?? throw new IOException("The target has no parent directory.");
            Directory.CreateDirectory(targetDirectory);
            stagingPath = Path.Combine(targetDirectory, ".visio-" + Guid.NewGuid().ToString("N") + ".tmp");
            File.Copy(outputPath, stagingPath);
            File.Move(stagingPath, targetPath, overwrite: true);
            stagingPath = null;

            var version = run.Version ?? availability.Detail;
            var warnings = new List<string>
            {
                $"Microsoft Visio {version} (process {run.ProcessId}) reopened the saved VSDX; {package.PageCount} page(s), {package.ShapeCount} shapes, {package.ConnectCount} connection records, {package.LayerCount} layers, {package.MasterPropertyCount} master property rows and {package.TextObjectCount} nonempty text objects were validated. Fonts: {string.Join(", ", package.FontNames)}.",
            };
            if (run.CleanupWarning is not null)
                warnings.Add(run.CleanupWarning);
            warnings.Add(ConversionResult.UnverifiedFidelityWarning);
            return new ConversionResult
            {
                SourcePath = request.SourcePath,
                TargetPath = targetPath,
                Status = ConversionStatus.SucceededWithWarnings,
                Warnings = warnings,
                ProviderId = Id,
                Duration = stopwatch.Elapsed,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Fail(ConversionErrorKind.Cancelled, "Conversion cancelled.");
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
        catch (IOException ex)
        {
            return Fail(ConversionErrorKind.Unknown, ex.Message);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or JsonException)
        {
            return Fail(ConversionErrorKind.Unknown, ex.Message);
        }
        finally
        {
            if (stagingPath is not null)
                TryDeleteFile(stagingPath);
            TryDeleteDirectory(workDirectory);
        }
    }

    private static async Task<byte[]> HashFileAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous);
        return await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceError("Could not remove temporary Visio staging file {0}: {1}", path, ex.Message);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceError("Could not remove temporary Visio work directory {0}: {1}", path, ex.Message);
        }
    }
}

internal interface IVisioWorker
{
    ProviderAvailability CheckAvailability();
    Task<VisioWorkerResult> ConvertAsync(
        string sourcePath,
        string outputPath,
        string workDirectory,
        TimeSpan timeout,
        CancellationToken cancellationToken);
}

internal sealed record VisioWorkerResult(
    bool Succeeded,
    bool TimedOut = false,
    bool Cancelled = false,
    string? Version = null,
    string? Error = null,
    ConversionErrorKind ErrorKind = ConversionErrorKind.ComError,
    string? CleanupWarning = null,
    int? ProcessId = null);

internal sealed class VisioWorker : IVisioWorker
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly VisioInstallationLocator _locator;

    public VisioWorker() : this(new VisioInstallationLocator()) { }

    internal VisioWorker(VisioInstallationLocator locator) => _locator = locator;

    public ProviderAvailability CheckAvailability() => _locator.CheckAvailability();

    public async Task<VisioWorkerResult> ConvertAsync(
        string sourcePath,
        string outputPath,
        string workDirectory,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (!_locator.TryFind(out var installation, out var unavailable))
            return new VisioWorkerResult(false, Error: unavailable, ErrorKind: ConversionErrorKind.ProviderUnavailable);

        var processIdentities = GetVisioProcessIdentities();
        var configPath = Path.Combine(workDirectory, "config.json");
        var workerPath = Path.Combine(workDirectory, "visio-worker.ps1");
        var resultPath = Path.Combine(workDirectory, "result.json");
        var errorPath = Path.Combine(workDirectory, "error.json");
        var identityPath = Path.Combine(workDirectory, "visio-process.json");
        var stagePath = Path.Combine(workDirectory, "stage.txt");
        var cancellationPath = Path.Combine(workDirectory, "cancel.txt");
        await File.WriteAllTextAsync(configPath, JsonSerializer.Serialize(new WorkerConfig(processIdentities)), cancellationToken)
            .ConfigureAwait(false);
        await using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(
                         "Vsd2Vsdx.Providers.Visio.visio-worker.ps1")
                     ?? throw new InvalidOperationException("The embedded Visio worker script is missing."))
        await using (var target = new FileStream(workerPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await resource.CopyToAsync(target, cancellationToken).ConfigureAwait(false);

        var startInfo = new ProcessStartInfo(installation.PowerShellPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workDirectory,
        };
        startInfo.ArgumentList.Add("-NoLogo");
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-STA");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-File");
        startInfo.ArgumentList.Add(workerPath);
        startInfo.ArgumentList.Add("-Source");
        startInfo.ArgumentList.Add(sourcePath);
        startInfo.ArgumentList.Add("-Target");
        startInfo.ArgumentList.Add(outputPath);
        startInfo.ArgumentList.Add("-Work");
        startInfo.ArgumentList.Add(workDirectory);
        startInfo.ArgumentList.Add("-Cancel");
        startInfo.ArgumentList.Add(cancellationPath);
        startInfo.ArgumentList.Add("-Config");
        startInfo.ArgumentList.Add(configPath);

        using var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or UnauthorizedAccessException)
        {
            return new VisioWorkerResult(false, Error: "Could not start the Visio COM worker: " + ex.Message,
                ErrorKind: ex is UnauthorizedAccessException ? ConversionErrorKind.AccessDenied : ConversionErrorKind.ProviderUnavailable);
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        var timedOut = false;
        var cancelled = false;
        string? workerStopError = null;
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            await process.WaitForExitAsync(timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            cancelled = cancellationToken.IsCancellationRequested;
            timedOut = !cancelled;
            workerStopError = await StopWorkerAsync(process, cancellationPath).ConfigureAwait(false);
        }

        WorkerSuccess? workerSuccess = null;
        if (File.Exists(resultPath))
        {
            try
            {
                workerSuccess = JsonSerializer.Deserialize<WorkerSuccess>(
                    await File.ReadAllTextAsync(resultPath).ConfigureAwait(false), JsonOptions);
            }
            catch (JsonException)
            {
            }
        }
        var reportedIdentity = workerSuccess is null
            ? null
            : new WorkerProcessIdentity(workerSuccess.ProcessId, workerSuccess.StartTicks);
        var cleanup = await CleanupOwnedVisioProcessAsync(identityPath, processIdentities, reportedIdentity).ConfigureAwait(false);
        if (workerStopError is not null)
            return new VisioWorkerResult(false, timedOut, cancelled,
                Error: $"{workerStopError} {cleanup.Error}", ErrorKind: ConversionErrorKind.ComError);
        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);

        if (cleanup.Error is not null)
            return new VisioWorkerResult(false, timedOut, cancelled, Error: cleanup.Error, ErrorKind: ConversionErrorKind.ComError);
        if (cancelled)
            return new VisioWorkerResult(false, Cancelled: true);
        if (timedOut)
        {
            var stage = File.Exists(stagePath) ? (await File.ReadAllTextAsync(stagePath).ConfigureAwait(false)).Trim() : "unknown stage";
            return new VisioWorkerResult(false, TimedOut: true,
                Error: $"Visio conversion exceeded {timeout.TotalSeconds:0} seconds while {stage}. Worker output: {Tail(stderr, stdout)}");
        }

        if (process.ExitCode == 0 && workerSuccess is not null)
            return new VisioWorkerResult(true, Version: workerSuccess.Version, CleanupWarning: cleanup.Warning,
                ProcessId: workerSuccess.ProcessId);

        if (File.Exists(errorPath))
        {
            var error = JsonSerializer.Deserialize<WorkerError>(await File.ReadAllTextAsync(errorPath).ConfigureAwait(false), JsonOptions);
            if (error is not null)
                return new VisioWorkerResult(false, Error: FormatWorkerError(error), ErrorKind: ClassifyWorkerError(error));
        }

        return new VisioWorkerResult(false,
            Error: $"Visio worker exited with code {process.ExitCode}. {Tail(stderr, stdout)}",
            ErrorKind: ConversionErrorKind.ComError);
    }

    private static async Task<ProcessCleanup> CleanupOwnedVisioProcessAsync(
        string identityPath,
        IReadOnlyList<ProcessIdentity> existing,
        WorkerProcessIdentity? reportedIdentity)
    {
        WorkerProcessIdentity? identity = null;
        if (File.Exists(identityPath))
        {
            try
            {
                identity = JsonSerializer.Deserialize<WorkerProcessIdentity>(
                    await File.ReadAllTextAsync(identityPath).ConfigureAwait(false), JsonOptions);
            }
            catch (JsonException ex)
            {
                if (reportedIdentity is null)
                    return new ProcessCleanup("Could not verify the Visio process identity; refusing to terminate any process. " + ex.Message);
            }
        }

        if (identity is null)
            identity = reportedIdentity;
        if (identity is null)
            return ProcessCleanup.None;
        if (reportedIdentity is not null && (reportedIdentity.Id != identity.Id || reportedIdentity.StartTicks != identity.StartTicks))
            return new ProcessCleanup("The worker reported conflicting Visio process identities; refusing to terminate either process.");
        if (existing.Any(x => x.Id == identity.Id))
            return new ProcessCleanup("The worker reported a Visio process that was already running; refusing to terminate it.");

        try
        {
            using var visio = Process.GetProcessById(identity.Id);
            if (!string.Equals(visio.ProcessName, "VISIO", StringComparison.OrdinalIgnoreCase)
                || visio.StartTime.ToUniversalTime().Ticks.ToString() != identity.StartTicks)
                return new ProcessCleanup("The recorded Visio process identity no longer matches; refusing to terminate it.");

            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await visio.WaitForExitAsync(wait.Token).ConfigureAwait(false);
                return ProcessCleanup.None;
            }
            catch (OperationCanceledException)
            {
                visio.Kill();
                using var killedWait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                try
                {
                    await visio.WaitForExitAsync(killedWait.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return new ProcessCleanup($"Owned Visio process {identity.Id} did not exit after termination.");
                }
                return new ProcessCleanup(null, $"Owned Visio process {identity.Id} failed to quit normally and was terminated.");
            }
        }
        catch (ArgumentException)
        {
            return ProcessCleanup.None;
        }
        catch (InvalidOperationException)
        {
            return ProcessCleanup.None;
        }
        catch (Win32Exception ex)
        {
            return new ProcessCleanup($"Could not verify or stop owned Visio process {identity.Id}: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return new ProcessCleanup($"Could not verify or stop owned Visio process {identity.Id}: {ex.Message}");
        }
    }

    private static IReadOnlyList<ProcessIdentity> GetVisioProcessIdentities()
    {
        var identities = new List<ProcessIdentity>();
        foreach (var process in Process.GetProcessesByName("VISIO"))
        {
            using (process)
            {
                try { identities.Add(new ProcessIdentity(process.Id, process.StartTime.ToUniversalTime().Ticks.ToString())); }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or UnauthorizedAccessException)
                {
                    Trace.TraceWarning("Could not snapshot existing Visio process {0}: {1}", process.Id, ex.Message);
                }
            }
        }
        return identities;
    }

    private static ConversionErrorKind ClassifyWorkerError(WorkerError error)
    {
        if (error.HResult is "0x80070005" or "0x80030005")
            return ConversionErrorKind.AccessDenied;
        if (error.Stage == "Opening VSD")
            return ConversionErrorKind.CorruptOrNotVisio;
        return ConversionErrorKind.ComError;
    }

    private static string FormatWorkerError(WorkerError error)
    {
        var code = string.IsNullOrEmpty(error.HResult) ? "" : $" (HRESULT {error.HResult})";
        return $"Visio failed while {error.Stage}{code}: {error.Message}";
    }

    private static string Tail(string first, string second)
    {
        var combined = string.Join(Environment.NewLine, new[] { first, second }.Where(x => !string.IsNullOrWhiteSpace(x))).Trim();
        return combined.Length <= 2000 ? combined : combined[^2000..];
    }

    private static async Task<string?> StopWorkerAsync(Process process, string cancellationPath)
    {
        try
        {
            await File.WriteAllTextAsync(cancellationPath, "cancel", CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("Could not request graceful Visio worker shutdown: {0}", ex.Message);
        }

        using var gracePeriod = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            await process.WaitForExitAsync(gracePeriod.Token).ConfigureAwait(false);
            return null;
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or UnauthorizedAccessException)
            {
                return $"Could not stop the Visio worker process: {ex.Message}";
            }

            using var terminationWait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await process.WaitForExitAsync(terminationWait.Token).ConfigureAwait(false);
                return null;
            }
            catch (OperationCanceledException)
            {
                return "The Visio worker process did not exit after termination was requested.";
            }
        }
    }

    private sealed record WorkerConfig(IReadOnlyList<ProcessIdentity> Existing);
    private sealed record ProcessIdentity(int Id, string StartTicks);
    private sealed record WorkerProcessIdentity(int Id, string StartTicks);
    private sealed record WorkerSuccess(string Version, int ProcessId, string StartTicks);
    private sealed record WorkerError(string Stage, string Message, string? HResult);
    private sealed record ProcessCleanup(string? Error = null, string? Warning = null)
    {
        public static ProcessCleanup None { get; } = new();
    }
}

internal sealed class VisioInstallationLocator
{
    private const string ProgId = "Visio.InvisibleApp";

    public ProviderAvailability CheckAvailability()
        => TryFind(out var installation, out var detail)
            ? ProviderAvailability.Available($"Microsoft Visio {installation.Version} ({installation.ExecutablePath})")
            : ProviderAvailability.Unavailable(detail);

    public bool TryFind(out VisioInstallation installation, out string detail)
    {
        installation = default!;
        if (!OperatingSystem.IsWindows())
        {
            detail = "Microsoft Visio COM automation is available only on Windows.";
            return false;
        }

        try
        {
            var windowsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var foundProgId = false;
            var missingExecutable = false;
            var missingPowerShell = false;
            foreach (var is64BitView in GetRegistryViewOrder(Environment.Is64BitOperatingSystem, Environment.Is64BitProcess))
            {
                var view = is64BitView ? RegistryView.Registry64 : RegistryView.Registry32;
                var executable = FindVisioExecutable(view, out var registered);
                foundProgId |= registered;
                if (executable is null || !File.Exists(executable))
                {
                    missingExecutable |= registered;
                    continue;
                }

                var powerShell = GetPowerShellPath(windowsDirectory, Environment.Is64BitOperatingSystem, is64BitView);
                if (!File.Exists(powerShell))
                {
                    missingPowerShell = true;
                    continue;
                }

                var version = FileVersionInfo.GetVersionInfo(executable).FileVersion ?? "unknown version";
                installation = new VisioInstallation(executable, version, powerShell);
                detail = $"Microsoft Visio {version} ({executable})";
                return true;
            }

            if (missingPowerShell)
                detail = "Windows PowerShell 5.1 matching the Visio installation architecture was not found; it is required to host the isolated Visio COM worker.";
            else if (missingExecutable)
                detail = "Visio COM is registered, but VISIO.EXE could not be located.";
            else if (!foundProgId)
                detail = $"The {ProgId} COM class is not registered.";
            else
                detail = "Visio COM is registered, but VISIO.EXE could not be located.";
            return false;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException or ArgumentException or SecurityException)
        {
            detail = "Visio detection failed: " + ex.Message;
            return false;
        }
    }

    [SupportedOSPlatform("windows")]
    private static string? FindVisioExecutable(RegistryView view, out bool registered)
    {
        using var classesRoot = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, view);
        using var progIdKey = classesRoot.OpenSubKey(ProgId + "\\CLSID");
        var clsid = progIdKey?.GetValue(null) as string;
        if (string.IsNullOrWhiteSpace(clsid))
        {
            registered = false;
            return null;
        }

        registered = true;
        using var localServerKey = classesRoot.OpenSubKey("CLSID\\" + clsid + "\\LocalServer32");
        var localServer = localServerKey?.GetValue(null) as string;
        if (string.IsNullOrWhiteSpace(localServer))
            return null;

        var value = Environment.ExpandEnvironmentVariables(localServer.Trim());
        if (value.StartsWith('"'))
        {
            var endQuote = value.IndexOf('"', 1);
            if (endQuote > 1)
                return value[1..endQuote];
        }

        var exe = value.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe >= 0 ? value[..(exe + 4)].Trim('"') : value;
    }

    internal static bool[] GetRegistryViewOrder(bool is64BitOperatingSystem, bool is64BitProcess)
        => is64BitOperatingSystem
            ? is64BitProcess
                ? [true, false]
                : [false, true]
            : [false];

    internal static string GetPowerShellPath(string windowsDirectory, bool is64BitOperatingSystem, bool is64BitView)
    {
        var systemDirectory = is64BitOperatingSystem && !is64BitView
            ? "SysWOW64"
            : "System32";
        return Path.Combine(windowsDirectory, systemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
    }

    internal sealed record VisioInstallation(string ExecutablePath, string Version, string PowerShellPath);
}

internal sealed record VsdxPackageMetrics(
    int PageCount,
    int ShapeCount,
    int ConnectCount,
    int LayerCount,
    int MasterPropertyCount,
    int TextObjectCount,
    IReadOnlyList<string> FontNames);

internal static class VsdxPackageInspector
{
    private static readonly string[] RequiredParts =
    [
        "[Content_Types].xml",
        "_rels/.rels",
        "visio/document.xml",
        "visio/pages/pages.xml",
    ];

    public static VsdxPackageMetrics? Inspect(string path)
    {
        try
        {
            using var archive = ZipFile.OpenRead(path);
            var parts = archive.Entries.ToDictionary(x => x.FullName, StringComparer.OrdinalIgnoreCase);
            if (RequiredParts.Any(x => !parts.ContainsKey(x)))
                return null;

            foreach (var entry in archive.Entries.Where(x => x.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                                                               || x.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
            {
                using var stream = entry.Open();
                using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                while (reader.Read()) { }
            }
            foreach (var entry in archive.Entries.Where(x => !x.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                                                               && !x.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
            {
                using var stream = entry.Open();
                stream.CopyTo(Stream.Null);
            }
            if (!HasValidRelationships(archive, parts))
                return null;

            var pagesXml = LoadXml(parts["visio/pages/pages.xml"]);
            var pageParts = parts.Keys.Where(x => x.StartsWith("visio/pages/page", StringComparison.OrdinalIgnoreCase)
                                                  && x.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                                                  && !x.EndsWith("pages.xml", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            var pageCount = pagesXml.SelectNodes("//*[local-name()='Page']")?.Count ?? 0;
            if (pageCount == 0 || pageParts.Length < pageCount)
                return null;

            var shapes = 0;
            var connects = 0;
            var layers = pagesXml.SelectNodes("//*[local-name()='PageSheet']/*[local-name()='Section'][@N='Layer']/*[local-name()='Row']")?.Count ?? 0;
            var texts = 0;
            var fonts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddFonts(pagesXml, fonts);
            foreach (var pagePart in pageParts)
            {
                var page = LoadXml(parts[pagePart]);
                var shapeNodes = page.SelectNodes("//*[local-name()='Shape']");
                shapes += shapeNodes?.Count ?? 0;
                connects += page.SelectNodes("//*[local-name()='Connect']")?.Count ?? 0;
                AddFonts(page, fonts);
                if (shapeNodes is not null)
                {
                    foreach (XmlNode shape in shapeNodes)
                    {
                        if (!string.IsNullOrWhiteSpace(shape.SelectSingleNode("./*[local-name()='Text']")?.InnerText))
                            texts++;
                    }
                }
            }

            var masterProperties = 0;
            var document = LoadXml(parts["visio/document.xml"]);
            AddFonts(document, fonts);
            foreach (var master in parts.Values.Where(x => x.FullName.StartsWith("visio/masters/", StringComparison.OrdinalIgnoreCase)
                                                             && x.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                                                             && !x.FullName.EndsWith("masters.xml", StringComparison.OrdinalIgnoreCase)))
            {
                var xml = LoadXml(master);
                masterProperties += xml.SelectNodes("//*[local-name()='Section'][@N='Property']/*[local-name()='Row']")?.Count ?? 0;
                AddFonts(xml, fonts);
            }

            return new VsdxPackageMetrics(pageCount, shapes, connects, layers, masterProperties, texts,
                fonts.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray());
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or XmlException or ArgumentException)
        {
            return null;
        }
    }

    private static XmlDocument LoadXml(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        var document = new XmlDocument { XmlResolver = null };
        document.Load(stream);
        return document;
    }

    private static void AddFonts(XmlDocument document, ISet<string> fonts)
    {
        foreach (XmlNode font in document.SelectNodes("//*[local-name()='Cell'][@N='Font']") ?? new EmptyXmlNodeList())
        {
            var name = font.Attributes?["V"]?.Value;
            if (!string.IsNullOrWhiteSpace(name))
                fonts.Add(name);
        }
    }

    private static bool HasValidRelationships(ZipArchive archive, IReadOnlyDictionary<string, ZipArchiveEntry> parts)
    {
        foreach (var relationships in archive.Entries.Where(x => x.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
        {
            var xml = LoadXml(relationships);
            var owner = GetRelationshipOwner(relationships.FullName);
            var ownerDirectory = owner.Contains('/') ? owner[..owner.LastIndexOf('/')] : "";
            foreach (XmlNode relationship in xml.SelectNodes("//*[local-name()='Relationship']") ?? new EmptyXmlNodeList())
            {
                var target = relationship.Attributes?["Target"]?.Value;
                if (string.IsNullOrWhiteSpace(target))
                    return false;
                if (string.Equals(relationship.Attributes?["TargetMode"]?.Value, "External", StringComparison.OrdinalIgnoreCase))
                    continue;

                target = Uri.UnescapeDataString(target.Split('#', '?')[0]).Replace('\\', '/');
                var joined = target.StartsWith('/')
                    ? target.TrimStart('/')
                    : string.IsNullOrEmpty(ownerDirectory) ? target : ownerDirectory + "/" + target;
                var segments = new List<string>();
                foreach (var segment in joined.Split('/'))
                {
                    if (segment is "" or ".")
                        continue;
                    if (segment == "..")
                    {
                        if (segments.Count == 0)
                            return false;
                        segments.RemoveAt(segments.Count - 1);
                        continue;
                    }
                    segments.Add(segment);
                }

                if (!parts.ContainsKey(string.Join('/', segments)))
                    return false;
            }
        }
        return true;
    }

    private static string GetRelationshipOwner(string relationshipPart)
    {
        if (relationshipPart.Equals("_rels/.rels", StringComparison.OrdinalIgnoreCase))
            return "";
        var marker = relationshipPart.LastIndexOf("/_rels/", StringComparison.OrdinalIgnoreCase);
        if (marker < 0 || !relationshipPart.EndsWith(".rels", StringComparison.OrdinalIgnoreCase))
            return "";
        var directory = relationshipPart[..marker];
        var name = relationshipPart[(marker + "/_rels/".Length)..^".rels".Length];
        return directory + "/" + name;
    }

    private sealed class EmptyXmlNodeList : XmlNodeList
    {
        public override XmlNode? Item(int index) => null;
        public override int Count => 0;
        public override System.Collections.IEnumerator GetEnumerator() => Array.Empty<XmlNode>().GetEnumerator();
    }
}
