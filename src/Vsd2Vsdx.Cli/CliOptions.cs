using Serilog.Events;
using Vsd2Vsdx.Core.Conversion;

namespace Vsd2Vsdx.Cli;

public enum Command { Convert, ConvertFolder, Providers, Help, Version }

public enum OutputMode { Normal, Quiet, Verbose }

public sealed record CliOptions
{
    public Command Command { get; init; }
    public List<string> Inputs { get; init; } = [];
    public bool Recursive { get; init; }
    public string? OutputDirectory { get; init; }
    public CollisionPolicy Collision { get; init; } = CollisionPolicy.Skip;
    public int Workers { get; init; } = BatchOptions.DefaultWorkerCount;
    public string? Provider { get; init; }
    public string? SofficePath { get; init; }
    public OutputMode Mode { get; init; } = OutputMode.Normal;
    public bool Progress { get; init; } = true;
    public string? LogFile { get; init; }
    public LogEventLevel? LogLevel { get; init; }
    public List<string> Reports { get; init; } = [];
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(5);
    public bool DryRun { get; init; }
}

public sealed class CliParseException(string message) : Exception(message);

/// <summary>Small hand-written parser: no extra dependency, and error messages we control.</summary>
public static class CliParser
{
    public const string Usage = """
        vsd2vsdx - convert legacy Visio .vsd files to .vsdx (Visio preferred when available)

        Usage:
          vsd2vsdx convert <file|pattern>... [options]
          vsd2vsdx convert-folder <folder> [--recursive] [options]
          vsd2vsdx providers
          vsd2vsdx --help | --version

        Examples:
          vsd2vsdx convert file.vsd
          vsd2vsdx convert *.vsd
          vsd2vsdx convert-folder C:\Input
          vsd2vsdx convert-folder /data/input --recursive -o /data/output

        Options:
          -r, --recursive            Include sub-folders (convert-folder).
          -o, --output <dir>         Write .vsdx files here, keeping the folder
                                     structure. Default: next to each source file.
              --on-exists <mode>     skip (default) | overwrite | rename
          -j, --workers <n>          Parallel conversions. Default: CPU cores / 2, max 4.
              --provider <id>        Conversion engine. Default: best available.
              --soffice <path>       Path to LibreOffice's soffice executable.
              --timeout <seconds>    Per-file time limit. Default: 300.
              --report <file>        Write a report; format from extension
                                     (.txt, .csv, .json). May be repeated.
              --log-file <file>      Also log to a file (rotated daily and at 10 MB).
              --log-level <level>    error | warning | info | debug
          -q, --quiet                Errors and conversion warnings only, no progress.
          -v, --verbose              Debug output.
              --no-progress          No progress line (for CI logs).
              --dry-run              List the files that would be converted.

        Exit codes:
          0  all files converted without warnings (or skipped)
          1  at least one file failed
          2  invalid arguments
          3  no conversion engine available
          4  no input files found
          5  at least one file converted with warnings
          130 cancelled (Ctrl+C)
        """;

    public static CliOptions Parse(string[] args)
    {
        if (args.Length == 0)
            return new CliOptions { Command = Command.Help };

        var first = args[0];
        var command = first switch
        {
            "convert" => Command.Convert,
            "convert-folder" => Command.ConvertFolder,
            "providers" => Command.Providers,
            "-h" or "--help" or "help" or "/?" => Command.Help,
            "--version" => Command.Version,
            _ => throw new CliParseException($"Unknown command '{first}'. Run 'vsd2vsdx --help'."),
        };

        var o = new CliOptions { Command = command };
        if (command is Command.Help or Command.Version)
            return o;

        for (var i = 1; i < args.Length; i++)
        {
            var a = args[i];
            string Value()
            {
                if (i + 1 >= args.Length || (args[i + 1].StartsWith('-') && args[i + 1].Length > 1))
                    throw new CliParseException($"Option '{a}' needs a value.");
                return args[++i];
            }

            switch (a)
            {
                case "-r" or "--recursive": o = o with { Recursive = true }; break;
                case "-o" or "--output": o = o with { OutputDirectory = Value() }; break;
                case "--on-exists":
                    var v = Value();
                    o = o with
                    {
                        Collision = v.ToLowerInvariant() switch
                        {
                            "skip" => CollisionPolicy.Skip,
                            "overwrite" => CollisionPolicy.Overwrite,
                            "rename" => CollisionPolicy.Rename,
                            _ => throw new CliParseException($"--on-exists must be skip, overwrite or rename (got '{v}')."),
                        },
                    };
                    break;
                case "-j" or "--workers":
                    var w = Value();
                    if (!int.TryParse(w, out var n) || n < 1 || n > 64)
                        throw new CliParseException($"--workers must be a number from 1 to 64 (got '{w}').");
                    o = o with { Workers = n };
                    break;
                case "--provider": o = o with { Provider = Value() }; break;
                case "--soffice": o = o with { SofficePath = Value() }; break;
                case "--timeout":
                    var t = Value();
                    if (!int.TryParse(t, out var s) || s < 1)
                        throw new CliParseException($"--timeout must be a positive number of seconds (got '{t}').");
                    o = o with { Timeout = TimeSpan.FromSeconds(s) };
                    break;
                case "--report": o.Reports.Add(Value()); break;
                case "--log-file": o = o with { LogFile = Value() }; break;
                case "--log-level":
                    var l = Value();
                    o = o with
                    {
                        LogLevel = l.ToLowerInvariant() switch
                        {
                            "error" => LogEventLevel.Error,
                            "warning" or "warn" => LogEventLevel.Warning,
                            "info" or "information" => LogEventLevel.Information,
                            "debug" => LogEventLevel.Debug,
                            _ => throw new CliParseException($"--log-level must be error, warning, info or debug (got '{l}')."),
                        },
                    };
                    break;
                case "-q" or "--quiet": o = o with { Mode = OutputMode.Quiet }; break;
                case "-v" or "--verbose": o = o with { Mode = OutputMode.Verbose }; break;
                case "--no-progress": o = o with { Progress = false }; break;
                case "--dry-run": o = o with { DryRun = true }; break;
                case "--": o.Inputs.AddRange(args.Skip(i + 1)); i = args.Length; break;
                default:
                    if (a.StartsWith('-') && a.Length > 1)
                        throw new CliParseException($"Unknown option '{a}'. Run 'vsd2vsdx --help'.");
                    o.Inputs.Add(a);
                    break;
            }
        }

        if (command == Command.Convert && o.Inputs.Count == 0)
            throw new CliParseException("'convert' needs at least one file.");
        if (command == Command.ConvertFolder && o.Inputs.Count != 1)
            throw new CliParseException("'convert-folder' needs exactly one folder.");

        return o;
    }
}
