using System.Diagnostics;
using System.Threading.Channels;

namespace Vsd2Vsdx.Core.Conversion;

public enum CollisionPolicy
{
    /// <summary>Replace an existing .vsdx.</summary>
    Overwrite,
    /// <summary>Leave an existing .vsdx alone and report the file as skipped.</summary>
    Skip,
    /// <summary>Write "name (1).vsdx", "name (2).vsdx", ... instead.</summary>
    Rename,
}

public sealed record BatchOptions
{
    /// <summary>Null = write next to each source file.</summary>
    public string? OutputDirectory { get; init; }

    /// <summary>Root the relative directory structure is computed from when <see cref="OutputDirectory"/> is set.</summary>
    public string? SourceRoot { get; init; }

    public CollisionPolicy Collision { get; init; } = CollisionPolicy.Skip;

    public int WorkerCount { get; init; } = DefaultWorkerCount;

    public ConversionOptions Conversion { get; init; } = new();

    /// <summary>
    /// LibreOffice instances use a lot of memory, so more workers than cores rarely
    /// helps. Capped at 4 by default; users can raise it explicitly.
    /// </summary>
    public static int DefaultWorkerCount => Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
}

public sealed record BatchProgress(
    int Total,
    int Completed,
    int Succeeded,
    int Failed,
    int Skipped,
    TimeSpan Elapsed,
    TimeSpan? EstimatedRemaining,
    ConversionResult? LastResult);

public sealed class BatchReport
{
    public required DateTimeOffset StartedAt { get; init; }
    public required DateTimeOffset FinishedAt { get; init; }
    public required string ProviderId { get; init; }
    public required IReadOnlyList<ConversionResult> Results { get; init; }
    public bool Cancelled { get; init; }

    public int Total => Results.Count;
    public int Succeeded => Results.Count(r => r.Status is ConversionStatus.Succeeded or ConversionStatus.SucceededWithWarnings);
    public int SucceededWithWarnings => Results.Count(r => r.Status == ConversionStatus.SucceededWithWarnings);
    public int Failed => Results.Count(r => r.Status == ConversionStatus.Failed);
    public int Skipped => Results.Count(r => r.Status == ConversionStatus.Skipped);
    public TimeSpan Elapsed => FinishedAt - StartedAt;
}

/// <summary>
/// Runs many conversions with a fixed number of workers. A failing file never stops
/// the batch: every exception is turned into a failed result for that file.
/// </summary>
public sealed class BatchConverter(IConversionProvider provider)
{
    public async Task<BatchReport> RunAsync(
        IReadOnlyList<string> sources,
        BatchOptions options,
        IProgress<BatchProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.WorkerCount, 1);

        var started = DateTimeOffset.Now;
        var clock = Stopwatch.StartNew();
        var results = new ConversionResult?[sources.Count];
        var sourcePaths = PathSafety.CreateSourceSet(sources);

        // Targets reserved during this run: two sources can map to the same target
        // (e.g. "a.vsd" and "a.VSD" on Linux, or Rename racing with itself).
        var reserved = new HashSet<string>(PathComparer);
        var reserveLock = new object();

        int completed = 0, succeeded = 0, failed = 0, skipped = 0;
        var progressLock = new object();

        void Report(ConversionResult r)
        {
            lock (progressLock)
            {
                completed++;
                switch (r.Status)
                {
                    case ConversionStatus.Succeeded:
                    case ConversionStatus.SucceededWithWarnings: succeeded++; break;
                    case ConversionStatus.Failed: failed++; break;
                    case ConversionStatus.Skipped: skipped++; break;
                }
                var elapsed = clock.Elapsed;
                TimeSpan? eta = completed > 0 && completed < sources.Count
                    ? TimeSpan.FromTicks(elapsed.Ticks / completed * (sources.Count - completed))
                    : completed == sources.Count ? TimeSpan.Zero : null;
                var snapshot = new BatchProgress(sources.Count, completed, succeeded, failed, skipped, elapsed, eta, r);
                progress?.Report(snapshot);
            }
        }

        progress?.Report(new BatchProgress(sources.Count, 0, 0, 0, 0, TimeSpan.Zero, null, null));

        // A bounded channel feeds indices to the workers; only the paths are held in
        // memory, never file contents.
        var channel = Channel.CreateBounded<int>(new BoundedChannelOptions(options.WorkerCount * 2)
        {
            SingleWriter = true,
        });

        var producer = Task.Run(async () =>
        {
            try
            {
                for (var i = 0; i < sources.Count; i++)
                    await channel.Writer.WriteAsync(i, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Fall through: remaining files are marked cancelled below.
            }
            finally
            {
                channel.Writer.Complete();
            }
        }, CancellationToken.None);

        var workers = Enumerable.Range(0, options.WorkerCount).Select(_ => Task.Run(async () =>
        {
            await foreach (var i in channel.Reader.ReadAllAsync(CancellationToken.None).ConfigureAwait(false))
            {
                ConversionResult result;
                if (cancellationToken.IsCancellationRequested)
                {
                    result = Cancelled(sources[i]);
                }
                else
                {
                    result = await ConvertOneAsync(sources[i], sourcePaths, options, reserved, reserveLock, cancellationToken).ConfigureAwait(false);
                }
                results[i] = result;
                Report(result);
            }
        }, CancellationToken.None)).ToArray();

        await producer.ConfigureAwait(false);
        await Task.WhenAll(workers).ConfigureAwait(false);

        // Files never handed to a worker because of cancellation.
        for (var i = 0; i < results.Length; i++)
        {
            if (results[i] is null)
            {
                results[i] = Cancelled(sources[i]);
                Report(results[i]!);
            }
        }

        return new BatchReport
        {
            StartedAt = started,
            FinishedAt = DateTimeOffset.Now,
            ProviderId = provider.Id,
            Results = results!,
            Cancelled = cancellationToken.IsCancellationRequested,
        };
    }

    private async Task<ConversionResult> ConvertOneAsync(
        string source, PathSafety.SourcePathSet sourcePaths, BatchOptions options, HashSet<string> reserved, object reserveLock, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        string? target = null;
        try
        {
            var desired = OutputPathResolver.Resolve(source, options.OutputDirectory, options.SourceRoot);

            try
            {
                if (sourcePaths.Contains(desired))
                {
                    return new ConversionResult
                    {
                        SourcePath = source,
                        TargetPath = desired,
                        Status = ConversionStatus.Failed,
                        ErrorKind = ConversionErrorKind.InvalidTarget,
                        ErrorMessage = "The target refers to a source file in this batch.",
                        ProviderId = provider.Id,
                        Duration = sw.Elapsed,
                    };
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return new ConversionResult
                {
                    SourcePath = source,
                    TargetPath = desired,
                    Status = ConversionStatus.Failed,
                    ErrorKind = ConversionErrorKind.InvalidTarget,
                    ErrorMessage = ex.Message,
                    ProviderId = provider.Id,
                    Duration = sw.Elapsed,
                };
            }

            lock (reserveLock)
            {
                target = options.Collision switch
                {
                    CollisionPolicy.Overwrite => reserved.Add(desired) ? desired : null,
                    CollisionPolicy.Skip => File.Exists(desired) || !reserved.Add(desired) ? null : desired,
                    CollisionPolicy.Rename => ReserveRenamed(desired, reserved),
                    _ => throw new ArgumentOutOfRangeException(nameof(options)),
                };
            }

            if (target is null)
            {
                return new ConversionResult
                {
                    SourcePath = source,
                    TargetPath = desired,
                    Status = ConversionStatus.Skipped,
                    ErrorMessage = File.Exists(desired)
                        ? "Target already exists."
                        : "Another file in this batch converts to the same target.",
                    ProviderId = provider.Id,
                    Duration = sw.Elapsed,
                };
            }

            var request = new ConversionRequest(source, target, options.Conversion);
            var result = await provider.ConvertAsync(request, ct).ConfigureAwait(false);
            if (result.Status is ConversionStatus.Succeeded or ConversionStatus.SucceededWithWarnings)
            {
                var warnings = result.Warnings.Contains(ConversionResult.UnverifiedFidelityWarning)
                    ? result.Warnings
                    : result.Warnings.Append(ConversionResult.UnverifiedFidelityWarning).ToArray();
                return result with { Status = ConversionStatus.SucceededWithWarnings, Warnings = warnings };
            }
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return Cancelled(source);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A provider bug must not end the batch; record it against this file.
            var kind = ex switch
            {
                UnauthorizedAccessException => ConversionErrorKind.AccessDenied,
                IOException io when ErrorClassifier.IsDiskFull(io) => ConversionErrorKind.DiskFull,
                _ => ConversionErrorKind.Unknown,
            };
            return new ConversionResult
            {
                SourcePath = source,
                TargetPath = target,
                Status = ConversionStatus.Failed,
                ErrorKind = kind,
                ErrorMessage = ex.Message,
                ProviderId = provider.Id,
                Duration = sw.Elapsed,
            };
        }
    }

    private static string ReserveRenamed(string desired, HashSet<string> reserved)
    {
        if (!File.Exists(desired) && reserved.Add(desired))
            return desired;

        var dir = Path.GetDirectoryName(desired) ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(desired);
        var ext = Path.GetExtension(desired);
        for (var n = 1; ; n++)
        {
            var candidate = Path.Combine(dir, $"{stem} ({n}){ext}");
            if (!File.Exists(candidate) && reserved.Add(candidate))
                return candidate;
        }
    }

    private ConversionResult Cancelled(string source) => new()
    {
        SourcePath = source,
        Status = ConversionStatus.Failed,
        ErrorKind = ConversionErrorKind.Cancelled,
        ErrorMessage = "Cancelled before conversion.",
        ProviderId = provider.Id,
    };

    internal static StringComparer PathComparer =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
}

public static class OutputPathResolver
{
    /// <summary>
    /// Maps a source file to its .vsdx target: next to the source, or under
    /// <paramref name="outputDirectory"/> keeping the path relative to <paramref name="sourceRoot"/>.
    /// </summary>
    public static string Resolve(string source, string? outputDirectory, string? sourceRoot)
    {
        var fullSource = Path.GetFullPath(source);
        var fileName = Path.ChangeExtension(Path.GetFileName(fullSource), ".vsdx");

        if (string.IsNullOrEmpty(outputDirectory))
            return Path.Combine(Path.GetDirectoryName(fullSource)!, fileName);

        var outDir = Path.GetFullPath(outputDirectory);
        if (string.IsNullOrEmpty(sourceRoot))
            return Path.Combine(outDir, fileName);

        var relative = Path.GetRelativePath(Path.GetFullPath(sourceRoot), fullSource);
        // A file outside the root would yield "..\.." and escape the output folder.
        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            return Path.Combine(outDir, fileName);

        return Path.Combine(outDir, Path.ChangeExtension(relative, ".vsdx"));
    }
}

public static class SourceDiscovery
{
    public static readonly string[] Extensions = [".vsd"];

    /// <summary>
    /// Lists Visio files under <paramref name="folder"/>, lazily, so huge trees do not
    /// need to be enumerated up front. Unreadable subfolders are reported, not fatal.
    /// </summary>
    public static IEnumerable<string> Enumerate(string folder, bool recursive, Action<string, Exception>? onError = null)
    {
        var pending = new Stack<string>();
        pending.Push(folder);

        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            List<string> files;
            List<string> subdirs;
            try
            {
                files = Directory.EnumerateFiles(dir)
                    .Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                subdirs = recursive
                    ? Directory.EnumerateDirectories(dir)
                        // Do not follow symlinks / junctions: avoids cycles.
                        .Where(d => (new DirectoryInfo(d).Attributes & FileAttributes.ReparsePoint) == 0)
                        .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                        .ToList()
                    : [];
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                onError?.Invoke(dir, ex);
                continue;
            }

            foreach (var f in files)
                yield return f;
            foreach (var d in subdirs)
                pending.Push(d);
        }
    }

    /// <summary>
    /// Expands command-line style inputs: files, directories (non-recursive unless
    /// asked), and wildcard patterns such as "*.vsd" (Windows shells don't expand them).
    /// </summary>
    public static IEnumerable<string> ExpandInputs(IEnumerable<string> inputs, bool recursive, Action<string, Exception>? onError = null)
    {
        foreach (var input in inputs)
        {
            if (input.IndexOfAny(['*', '?']) >= 0)
            {
                var dir = Path.GetDirectoryName(input);
                if (string.IsNullOrEmpty(dir))
                    dir = ".";
                var pattern = Path.GetFileName(input);
                IEnumerable<string> matches;
                try
                {
                    matches = Directory.EnumerateFiles(dir, pattern).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                    onError?.Invoke(input, ex);
                    continue;
                }
                foreach (var m in matches)
                    yield return m;
            }
            else if (Directory.Exists(input))
            {
                foreach (var f in Enumerate(input, recursive, onError))
                    yield return f;
            }
            else
            {
                // Pass missing files through; the converter reports them as "not found".
                yield return input;
            }
        }
    }
}
