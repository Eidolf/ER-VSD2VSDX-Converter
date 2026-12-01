using Serilog;
using Serilog.Core;
using Serilog.Events;
using Vsd2Vsdx.Core.Conversion;
using Vsd2Vsdx.Providers.LibreOffice;
using Vsd2Vsdx.Providers.Visio;

namespace Vsd2Vsdx.Hosting;

public sealed record LoggingOptions
{
    public LogEventLevel ConsoleLevel { get; init; } = LogEventLevel.Information;
    public bool Console { get; init; } = true;

    /// <summary>Null disables file logging. Rolls daily and at 10 MB; keeps 14 files.</summary>
    public string? FilePath { get; init; }
    public LogEventLevel FileLevel { get; init; } = LogEventLevel.Debug;
}

/// <summary>Wiring shared by CLI and GUI, so both behave identically.</summary>
public static class AppHost
{
    public const string AppName = "vsd2vsdx";

    public static string DefaultLogDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), AppName, "logs");

    /// <summary>Plugins live next to the executable, which keeps the portable build self-contained.</summary>
    public static string PluginDirectory => Path.Combine(AppContext.BaseDirectory, "plugins");

    public static Logger CreateLogger(LoggingOptions options)
    {
        var config = new LoggerConfiguration().MinimumLevel.Verbose();

        if (options.Console)
        {
            // Logs go to stderr so stdout stays clean for progress / scripting.
            config = config.WriteTo.Console(
                restrictedToMinimumLevel: options.ConsoleLevel,
                outputTemplate: "{Level:u3} {Message:lj}{NewLine}{Exception}",
                standardErrorFromLevel: LogEventLevel.Verbose);
        }

        if (!string.IsNullOrEmpty(options.FilePath))
        {
            config = config.WriteTo.File(
                options.FilePath,
                restrictedToMinimumLevel: options.FileLevel,
                rollingInterval: RollingInterval.Day,
                rollOnFileSizeLimit: true,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                retainedFileCountLimit: 14,
                shared: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}");
        }

        return config.CreateLogger();
    }

    /// <summary>
    /// Registers the built-in Visio and LibreOffice providers and any plugins (e.g. a separately
    /// installed, separately licensed Aspose plugin). Plugin errors are logged, never fatal.
    /// </summary>
    public static ProviderRegistry CreateRegistry(ILogger log, string? sofficePath = null, string? pluginDirectory = null)
    {
        var registry = new ProviderRegistry();
        registry.Register(new VisioProvider());
        registry.Register(new LibreOfficeProvider(sofficePath));

        var plugins = PluginLoader.LoadFrom(pluginDirectory ?? PluginDirectory);
        foreach (var error in plugins.Errors)
            log.Warning("Plugin could not be loaded: {Error}", error);
        foreach (var p in plugins.Providers)
        {
            try
            {
                registry.Register(p);
                log.Debug("Loaded plugin provider {Id} ({Name})", p.Id, p.DisplayName);
            }
            catch (InvalidOperationException ex)
            {
                log.Warning("Plugin provider ignored: {Error}", ex.Message);
            }
        }

        return registry;
    }

    public static void LogResult(ILogger log, ConversionResult r)
    {
        switch (r.Status)
        {
            case ConversionStatus.Succeeded:
            case ConversionStatus.SucceededWithWarnings:
                log.Information("Converted {Source} -> {Target} in {Seconds:0.0}s", r.SourcePath, r.TargetPath, r.Duration.TotalSeconds);
                foreach (var w in r.Warnings)
                    log.Debug("  {Source}: {Warning}", r.SourcePath, w);
                break;
            case ConversionStatus.Skipped:
                log.Information("Skipped {Source}: {Reason}", r.SourcePath, r.ErrorMessage);
                break;
            default:
                log.Error("Failed {Source} after {Seconds:0.0}s: [{Kind}] {Error}",
                    r.SourcePath, r.Duration.TotalSeconds, r.ErrorKind, r.ErrorMessage);
                break;
        }
    }

    public static void DisposeProviders(ProviderRegistry registry)
    {
        foreach (var p in registry.Providers.OfType<IDisposable>())
            p.Dispose();
    }
}
