using System.Reflection;
using Serilog;
using Serilog.Events;
using Vsd2Vsdx.Core.Conversion;
using Vsd2Vsdx.Core.Reporting;
using Vsd2Vsdx.Hosting;

namespace Vsd2Vsdx.Cli;

public static class ExitCodes
{
    public const int Success = 0;
    public const int SomeFailed = 1;
    public const int InvalidArguments = 2;
    public const int NoProvider = 3;
    public const int NoInput = 4;
    public const int ConvertedWithWarnings = 5;
    public const int Cancelled = 130;
}

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        CliOptions options;
        try
        {
            options = CliParser.Parse(args);
        }
        catch (CliParseException ex)
        {
            Console.Error.WriteLine("Error: " + ex.Message);
            return ExitCodes.InvalidArguments;
        }

        switch (options.Command)
        {
            case Command.Help:
                Console.WriteLine(CliParser.Usage);
                return ExitCodes.Success;
            case Command.Version:
                Console.WriteLine("vsd2vsdx " + Version);
                return ExitCodes.Success;
        }

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            // First Ctrl+C: finish running files cleanly. Second: hard exit.
            if (!cts.IsCancellationRequested)
            {
                e.Cancel = true;
                Console.Error.WriteLine();
                Console.Error.WriteLine("Cancelling... (press Ctrl+C again to abort immediately)");
                cts.Cancel();
            }
        };

        return await RunAsync(options, cts.Token).ConfigureAwait(false);
    }

    public static string Version =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";

    public static async Task<int> RunAsync(CliOptions options, CancellationToken ct, TextWriter? stdout = null, TextWriter? stderr = null)
    {
        stdout ??= Console.Out;
        stderr ??= Console.Error;

        (string WritePath, string Reason)? conflict;
        try
        {
            conflict = FindSourceWriteConflict(options);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            stderr.WriteLine("Error: could not safely resolve conversion paths: " + ex.Message);
            return ExitCodes.InvalidArguments;
        }

        if (conflict is { } writeConflict)
        {
            stderr.WriteLine($"Error: refusing to write {writeConflict.WritePath}: {writeConflict.Reason}.");
            return ExitCodes.InvalidArguments;
        }

        var consoleLevel = options.LogLevel ?? options.Mode switch
        {
            OutputMode.Quiet => LogEventLevel.Error,
            OutputMode.Verbose => LogEventLevel.Debug,
            _ => LogEventLevel.Warning, // per-file lines come from the progress output
        };
        using var log = AppHost.CreateLogger(new LoggingOptions
        {
            ConsoleLevel = consoleLevel,
            FilePath = options.LogFile,
            FileLevel = options.LogLevel ?? LogEventLevel.Debug,
        });

        var registry = AppHost.CreateRegistry(log, options.SofficePath);
        try
        {
            if (options.Command == Command.Providers)
            {
                foreach (var p in registry.Providers.OrderByDescending(p => p.Priority))
                {
                    var a = p.CheckAvailability();
                    stdout.WriteLine($"{p.Id,-14} {(a.IsAvailable ? "available  " : "unavailable")} {p.DisplayName}");
                    stdout.WriteLine($"{"",-14} {a.Detail}");
                    stdout.WriteLine($"{"",-14} preserves: {p.Capabilities}");
                }
                return ExitCodes.Success;
            }

            IConversionProvider provider;
            try
            {
                provider = registry.Resolve(options.Provider);
            }
            catch (ProviderResolutionException ex)
            {
                log.Error("{Message}", ex.Message);
                return ExitCodes.NoProvider;
            }
            log.Information("Selected provider {Provider}: {Availability}", provider.Id, provider.CheckAvailability().Detail);

            var recursive = options.Command == Command.ConvertFolder && options.Recursive;
            void OnScanError(string path, Exception ex) => log.Warning("Cannot read {Path}: {Error}", path, ex.Message);

            string? sourceRoot = null;
            List<string> sources;
            if (options.Command == Command.ConvertFolder)
            {
                var folder = options.Inputs[0];
                if (!Directory.Exists(folder))
                {
                    log.Error("Folder not found: {Folder}", folder);
                    return ExitCodes.InvalidArguments;
                }
                sourceRoot = folder;
                sources = SourceDiscovery.Enumerate(folder, recursive, OnScanError).ToList();
            }
            else
            {
                sources = SourceDiscovery.ExpandInputs(options.Inputs, recursive: false, OnScanError)
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
            }

            if (sources.Count == 0)
            {
                log.Error("No .vsd files found.");
                return ExitCodes.NoInput;
            }

            if (options.DryRun)
            {
                foreach (var s in sources)
                    stdout.WriteLine($"{s} -> {OutputPathResolver.Resolve(s, options.OutputDirectory, sourceRoot)}");
                return ExitCodes.Success;
            }

            log.Information("Converting {Count} file(s) with {Provider}, {Workers} worker(s)",
                sources.Count, provider.Id, options.Workers);

            var showProgress = options.Progress && options.Mode != OutputMode.Quiet;
            var progressPrinter = new ProgressPrinter(stdout, showProgress, interactive: !Console.IsOutputRedirected && stdout == Console.Out);

            var batch = new BatchConverter(provider);
            var report = await batch.RunAsync(
                sources,
                new BatchOptions
                {
                    OutputDirectory = options.OutputDirectory,
                    SourceRoot = sourceRoot,
                    Collision = options.Collision,
                    WorkerCount = options.Workers,
                    Conversion = new ConversionOptions { Timeout = options.Timeout },
                },
                new SyncProgress<BatchProgress>(p =>
                {
                    if (p.LastResult is { } r)
                    {
                        AppHost.LogResult(log, r);
                        if (r.Status == ConversionStatus.SucceededWithWarnings)
                        {
                            stderr.WriteLine($"WARNING {r.SourcePath}: converted with warnings; fidelity is not assured.");
                            foreach (var warning in r.Warnings)
                                stderr.WriteLine($"  {warning}");
                        }
                    }
                    progressPrinter.Update(p);
                }),
                ct).ConfigureAwait(false);

            progressPrinter.Finish();

            var reportFailed = false;
            foreach (var path in options.Reports)
            {
                try
                {
                    ReportWriter.Write(report, path);
                    log.Information("Report written to {Path}", path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    log.Error("Could not write report {Path}: {Error}", path, ex.Message);
                    reportFailed = true;
                }
            }

            if (options.Mode != OutputMode.Quiet)
            {
                stdout.WriteLine(
                    $"Done in {ReportWriter.FormatDuration(report.Elapsed)}: {report.Succeeded} converted ({report.SucceededWithWarnings} with warnings), {report.Failed} failed, {report.Skipped} skipped.");
                foreach (var f in report.Results.Where(r => r.Status == ConversionStatus.Failed && r.ErrorKind != ConversionErrorKind.Cancelled))
                    stdout.WriteLine($"  FAILED {f.SourcePath}: {f.ErrorMessage}");
            }

            if (report.Cancelled)
                return ExitCodes.Cancelled;
            if (report.Failed > 0 || reportFailed)
                return ExitCodes.SomeFailed;
            return report.SucceededWithWarnings > 0 ? ExitCodes.ConvertedWithWarnings : ExitCodes.Success;
        }
        finally
        {
            AppHost.DisposeProviders(registry);
        }
    }

    private static (string WritePath, string Reason)? FindSourceWriteConflict(CliOptions options)
    {
        if (options.Command is not (Command.Convert or Command.ConvertFolder))
            return null;

        var sources = options.Command == Command.ConvertFolder
            ? Directory.Exists(options.Inputs[0])
                ? SourceDiscovery.Enumerate(options.Inputs[0], options.Recursive).ToList()
                : []
            : SourceDiscovery.ExpandInputs(options.Inputs, recursive: false)
                .Distinct(StringComparer.Ordinal)
                .ToList();

        var writePaths = new List<string>();
        if (!string.IsNullOrEmpty(options.LogFile))
            writePaths.Add(options.LogFile);
        if (!options.DryRun)
        {
            writePaths.AddRange(options.Reports);
            writePaths.AddRange(sources.Select(source => OutputPathResolver.Resolve(source, options.OutputDirectory,
                options.Command == Command.ConvertFolder ? options.Inputs[0] : null)));
        }

        var sourcePaths = PathSafety.CreateSourceSet(sources);
        foreach (var writePath in writePaths)
        {
            try
            {
                if (sourcePaths.Contains(writePath))
                    return (writePath, "it refers to one of the source files");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return (writePath, "could not verify whether it aliases a source file: " + ex.Message);
            }
        }

        return null;
    }
}

/// <summary>
/// Calls the handler synchronously on the reporting thread. <see cref="Progress{T}"/>
/// would post to the thread pool, and console updates could then arrive out of order.
/// </summary>
internal sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
{
    private readonly object _lock = new();
    public void Report(T value)
    {
        lock (_lock)
            handler(value);
    }
}

internal sealed class ProgressPrinter(TextWriter output, bool enabled, bool interactive)
{
    private int _lastWidth;
    private DateTime _lastPrint = DateTime.MinValue;

    public void Update(BatchProgress p)
    {
        if (!enabled)
            return;

        var eta = p.EstimatedRemaining is { } e && p.Completed < p.Total ? $", ~{ReportWriter.FormatDuration(e)} left" : "";
        var line = $"[{p.Completed}/{p.Total}] {p.Succeeded} converted, {p.Failed} failed, {p.Skipped} skipped, {ReportWriter.FormatDuration(p.Elapsed)} elapsed{eta}";

        if (interactive)
        {
            output.Write("\r" + line.PadRight(_lastWidth));
            _lastWidth = line.Length;
        }
        else
        {
            // In logs, one line per file is noise for big batches; print at most every 5 s.
            var now = DateTime.UtcNow;
            if (p.Completed == p.Total || now - _lastPrint > TimeSpan.FromSeconds(5))
            {
                output.WriteLine(line);
                _lastPrint = now;
            }
        }
    }

    public void Finish()
    {
        if (enabled && interactive)
            output.WriteLine();
    }
}
