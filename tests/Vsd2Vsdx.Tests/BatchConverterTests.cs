using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Vsd2Vsdx.Core.Conversion;

namespace Vsd2Vsdx.Tests;

/// <summary>Fake engine: writes a marker file, or fails / throws for names containing "fail" / "throw".</summary>
internal sealed class FakeProvider(TimeSpan? delay = null) : IConversionProvider
{
    public ConcurrentBag<string> Targets { get; } = [];
    private int _running;
    public int MaxConcurrency;

    public string Id => "fake";
    public string DisplayName => "Fake";
    public int Priority => 0;
    public ProviderCapabilities Capabilities => ProviderCapabilities.Geometry;
    public ProviderAvailability CheckAvailability() => ProviderAvailability.Available("always");

    public async Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken ct)
    {
        var now = Interlocked.Increment(ref _running);
        InterlockedMax(ref MaxConcurrency, now);
        try
        {
            if (delay is { } d)
                await Task.Delay(d, ct);

            var name = Path.GetFileName(request.SourcePath);
            if (name.Contains("throw"))
                throw new InvalidOperationException("provider bug");
            if (name.Contains("fail"))
                return ConversionResult.Fail(request, ConversionErrorKind.CorruptOrNotVisio, "bad file", Id);

            Directory.CreateDirectory(Path.GetDirectoryName(request.TargetPath)!);
            await File.WriteAllTextAsync(request.TargetPath, "converted:" + name, ct);
            Targets.Add(request.TargetPath);
            return new ConversionResult { SourcePath = request.SourcePath, TargetPath = request.TargetPath, Status = ConversionStatus.Succeeded, ProviderId = Id };
        }
        finally
        {
            Interlocked.Decrement(ref _running);
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while ((current = Volatile.Read(ref target)) < value && Interlocked.CompareExchange(ref target, value, current) != current) { }
    }
}

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vsd2vsdx-test-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);

    public string File(string relative, string content = "x")
    {
        var p = System.IO.Path.Combine(Path, relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
        System.IO.File.WriteAllText(p, content);
        return p;
    }

    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch (IOException) { }
    }
}

public class BatchConverterTests
{
    private sealed class WarningProvider : IConversionProvider
    {
        public string Id => "warning";
        public string DisplayName => "Warning";
        public int Priority => 0;
        public ProviderCapabilities Capabilities => ProviderCapabilities.None;
        public ProviderAvailability CheckAvailability() => ProviderAvailability.Available("test");
        public Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken ct)
            => Task.FromResult(new ConversionResult
            {
                SourcePath = request.SourcePath,
                TargetPath = request.TargetPath,
                Status = ConversionStatus.Succeeded,
                Warnings = ["Feature may be lost."],
            });
    }

    [Fact]
    public async Task Successful_provider_result_with_warnings_is_not_reported_as_unqualified_success()
    {
        using var t = new TempDir();
        var report = await new BatchConverter(new WarningProvider()).RunAsync([t.File("a.vsd")], new BatchOptions());

        Assert.Equal(ConversionStatus.SucceededWithWarnings, Assert.Single(report.Results).Status);
        Assert.Equal(1, report.Succeeded);
        Assert.Equal(1, report.SucceededWithWarnings);
        Assert.Equal(0, report.Failed);
    }

    [Fact]
    public async Task Failures_and_exceptions_do_not_stop_the_batch()
    {
        using var t = new TempDir();
        var sources = new[] { t.File("a.vsd"), t.File("fail.vsd"), t.File("throw.vsd"), t.File("b.vsd") };

        var report = await new BatchConverter(new FakeProvider()).RunAsync(sources, new BatchOptions { WorkerCount = 2 });

        Assert.Equal(4, report.Total);
        Assert.Equal(2, report.Succeeded);
        Assert.Equal(2, report.Failed);
        // Results stay in input order regardless of completion order.
        Assert.Equal(sources, report.Results.Select(r => r.SourcePath));
        Assert.Equal(ConversionErrorKind.Unknown, report.Results[2].ErrorKind);
        Assert.Contains("provider bug", report.Results[2].ErrorMessage);
    }

    [Fact]
    public async Task Skip_policy_leaves_existing_targets_untouched()
    {
        using var t = new TempDir();
        var src = t.File("a.vsd");
        var existing = t.File("a.vsdx", "original");

        var report = await new BatchConverter(new FakeProvider()).RunAsync([src], new BatchOptions { Collision = CollisionPolicy.Skip });

        Assert.Equal(ConversionStatus.Skipped, report.Results[0].Status);
        Assert.Equal("original", File.ReadAllText(existing));
    }

    [Fact]
    public async Task Overwrite_policy_replaces_existing_targets()
    {
        using var t = new TempDir();
        var src = t.File("a.vsd");
        var existing = t.File("a.vsdx", "original");

        var report = await new BatchConverter(new FakeProvider()).RunAsync([src], new BatchOptions { Collision = CollisionPolicy.Overwrite });

        Assert.Equal(ConversionStatus.SucceededWithWarnings, report.Results[0].Status);
        Assert.Contains(ConversionResult.UnverifiedFidelityWarning, report.Results[0].Warnings);
        Assert.Equal("converted:a.vsd", File.ReadAllText(existing));
    }

    [Fact]
    public async Task Rename_policy_picks_a_free_name_also_within_one_batch()
    {
        using var t = new TempDir();
        t.File("a.vsdx", "original");
        var out1 = t.File(Path.Combine("x", "a.vsd"));
        var out2 = t.File(Path.Combine("y", "a.vsd"));
        var outDir = Path.Combine(t.Path);

        // No source root: both map to <outDir>/a.vsdx, which already exists.
        var report = await new BatchConverter(new FakeProvider()).RunAsync(
            [out1, out2], new BatchOptions { OutputDirectory = outDir, Collision = CollisionPolicy.Rename, WorkerCount = 2 });

        var targets = report.Results.Select(r => Path.GetFileName(r.TargetPath)).OrderBy(x => x).ToList();
        Assert.Equal(["a (1).vsdx", "a (2).vsdx"], targets);
        Assert.Equal("original", File.ReadAllText(Path.Combine(t.Path, "a.vsdx")));
    }

    [Fact]
    public async Task Two_sources_mapping_to_one_target_do_not_overwrite_each_other_with_skip()
    {
        using var t = new TempDir();
        var a = t.File(Path.Combine("x", "a.vsd"));
        var b = t.File(Path.Combine("y", "a.vsd"));

        var report = await new BatchConverter(new FakeProvider()).RunAsync(
            [a, b], new BatchOptions { OutputDirectory = Path.Combine(t.Path, "out"), Collision = CollisionPolicy.Skip });

        Assert.Equal(1, report.Succeeded);
        Assert.Equal(1, report.Skipped);
    }

    [Fact]
    public async Task A_target_hard_linked_to_any_batch_source_is_rejected_before_provider_write()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
            return;

        using var t = new TempDir();
        var first = t.File("first.vsd", "first source");
        var second = t.File("second.vsd", "second source");
        var aliasedTarget = Path.Combine(t.Path, "first.vsdx");
        Assert.True(TestHardLink.Create(aliasedTarget, second));

        var report = await new BatchConverter(new FakeProvider()).RunAsync([first, second], new BatchOptions());

        Assert.Equal(ConversionErrorKind.InvalidTarget, report.Results[0].ErrorKind);
        Assert.Equal("second source", File.ReadAllText(second));
    }

    [Fact]
    public async Task Respects_the_worker_count()
    {
        using var t = new TempDir();
        var sources = Enumerable.Range(0, 20).Select(i => t.File($"f{i}.vsd")).ToArray();
        var fake = new FakeProvider(TimeSpan.FromMilliseconds(20));

        await new BatchConverter(fake).RunAsync(sources, new BatchOptions { WorkerCount = 3 });

        Assert.InRange(fake.MaxConcurrency, 2, 3);
    }

    [Fact]
    public async Task Cancellation_marks_remaining_files_and_reports_every_file()
    {
        using var t = new TempDir();
        var sources = Enumerable.Range(0, 50).Select(i => t.File($"f{i}.vsd")).ToArray();
        using var cts = new CancellationTokenSource();
        var progressCount = 0;

        var report = await new BatchConverter(new FakeProvider(TimeSpan.FromMilliseconds(10))).RunAsync(
            sources,
            new BatchOptions { WorkerCount = 2 },
            new InlineProgress(p =>
            {
                if (p.LastResult is not null && Interlocked.Increment(ref progressCount) == 5)
                    cts.Cancel();
            }),
            cts.Token);

        Assert.True(report.Cancelled);
        Assert.Equal(50, report.Total);
        Assert.All(report.Results, r => Assert.NotNull(r));
        Assert.Contains(report.Results, r => r.ErrorKind == ConversionErrorKind.Cancelled);
        Assert.Equal(50, progressCount);
    }

    [Fact]
    public async Task Progress_reaches_the_total_with_zero_eta()
    {
        using var t = new TempDir();
        var sources = Enumerable.Range(0, 5).Select(i => t.File($"f{i}.vsd")).ToArray();
        BatchProgress? last = null;

        await new BatchConverter(new FakeProvider()).RunAsync(sources, new BatchOptions(), new InlineProgress(p => last = p));

        Assert.NotNull(last);
        Assert.Equal(5, last!.Completed);
        Assert.Equal(5, last.Succeeded);
        Assert.Equal(TimeSpan.Zero, last.EstimatedRemaining);
    }

    [Fact]
    public async Task Concurrent_workers_publish_progress_in_completion_order()
    {
        using var t = new TempDir();
        var sources = Enumerable.Range(0, 8).Select(i => t.File($"f{i}.vsd")).ToArray();
        var completed = new ConcurrentQueue<int>();
        var progress = new UnlockedProgress(p =>
        {
            if (p.Completed == 1)
                Thread.Sleep(50);
            completed.Enqueue(p.Completed);
        });

        await new BatchConverter(new FakeProvider(TimeSpan.FromMilliseconds(10))).RunAsync(
            sources, new BatchOptions { WorkerCount = 4 }, progress);

        Assert.Equal(Enumerable.Range(0, sources.Length + 1), completed);
    }

    private sealed class UnlockedProgress(Action<BatchProgress> handler) : IProgress<BatchProgress>
    {
        public void Report(BatchProgress value) => handler(value);
    }

    private sealed class InlineProgress(Action<BatchProgress> a) : IProgress<BatchProgress>
    {
        private readonly object _l = new();
        public void Report(BatchProgress value) { lock (_l) a(value); }
    }
}

public class SourceDiscoveryTests
{
    [Fact]
    public void Finds_vsd_files_case_insensitively_and_only_recurses_when_asked()
    {
        using var t = new TempDir();
        t.File("a.vsd");
        t.File("B.VSD");
        t.File("c.vsdx");
        t.File("notes.txt");
        t.File(Path.Combine("sub", "deep", "d.vsd"));

        var flat = SourceDiscovery.Enumerate(t.Path, recursive: false).Select(Path.GetFileName).ToList();
        var deep = SourceDiscovery.Enumerate(t.Path, recursive: true).Select(Path.GetFileName).ToList();

        Assert.Equal(["a.vsd", "B.VSD"], flat);
        Assert.Equal(["a.vsd", "B.VSD", "d.vsd"], deep);
    }

    [Fact]
    public void Expands_wildcards()
    {
        using var t = new TempDir();
        t.File("a.vsd");
        t.File("b.vsd");
        t.File("c.txt");
        var found = SourceDiscovery.ExpandInputs([Path.Combine(t.Path, "*.vsd")], recursive: false).Select(Path.GetFileName).ToList();
        Assert.Equal(["a.vsd", "b.vsd"], found);
    }
}

internal static class TestHardLink
{
    public static bool Create(string linkPath, string existingPath)
    {
        if (OperatingSystem.IsWindows())
            return CreateHardLinkWindows(linkPath, existingPath, IntPtr.Zero);
        return OperatingSystem.IsLinux() && CreateHardLinkUnix(existingPath, linkPath) == 0;
    }

    [DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int CreateHardLinkUnix(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string existingPath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string linkPath);

    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkWindows(string linkPath, string existingPath, IntPtr securityAttributes);
}

public class SourceInspectorTests
{
    [Fact]
    public void Rejects_empty_text_and_zip_files_with_specific_messages()
    {
        using var t = new TempDir();
        Assert.Contains("empty", SourceInspector.Inspect(t.File("e.vsd", ""))!.Message);
        Assert.Contains("OLE", SourceInspector.Inspect(t.File("t.vsd", "hello world"))!.Message);
        Assert.Contains("ZIP", SourceInspector.Inspect(t.File("z.vsd", "PK\u0003\u0004rest"))!.Message);
        Assert.Equal(ConversionErrorKind.SourceNotFound, SourceInspector.Inspect(Path.Combine(t.Path, "missing.vsd"))!.Kind);
    }

    public class PathSafetyTests
    {
        [Fact]
        public void Detects_hard_link_aliases()
        {
            if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
                return;

            using var t = new TempDir();
            var source = t.File("source.vsd", "data");
            var alias = Path.Combine(t.Path, "alias.vsd");
            Assert.True(TestHardLink.Create(alias, source));

            Assert.True(PathSafety.RefersToSameFile(source, alias));
            Assert.False(PathSafety.RefersToSameFile(source, t.File("other.vsd", "data")));
        }
    }

    [Fact]
    public void Accepts_a_real_vsd()
        => Assert.Null(SourceInspector.Inspect(TestData.Path("Visio11PlanWithDimensions.vsd")));
}

public class ProviderRegistryTests
{
    private sealed class Stub(string id, int priority, bool available) : IConversionProvider
    {
        public string Id => id;
        public string DisplayName => id;
        public int Priority => priority;
        public ProviderCapabilities Capabilities => ProviderCapabilities.None;
        public ProviderAvailability CheckAvailability() => new(available, available ? "ok" : "missing licence");
        public Task<ConversionResult> ConvertAsync(ConversionRequest r, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public void Picks_the_highest_priority_available_provider()
    {
        var r = new ProviderRegistry();
        r.Register(new Stub("libreoffice", 10, true));
        r.Register(new Stub("aspose", 100, false));
        Assert.Equal("libreoffice", r.Resolve().Id);

        var r2 = new ProviderRegistry();
        r2.Register(new Stub("libreoffice", 10, true));
        r2.Register(new Stub("aspose", 100, true));
        Assert.Equal("aspose", r2.Resolve().Id);
    }

    [Fact]
    public void Explains_why_a_requested_provider_is_unavailable()
    {
        var r = new ProviderRegistry();
        r.Register(new Stub("aspose", 100, false));
        var ex = Assert.Throws<ProviderResolutionException>(() => r.Resolve("aspose"));
        Assert.Contains("missing licence", ex.Message);
        Assert.Throws<ProviderResolutionException>(() => r.Resolve("nope"));
    }

    [Fact]
    public void Rejects_duplicate_ids()
    {
        var r = new ProviderRegistry();
        r.Register(new Stub("x", 1, true));
        Assert.Throws<InvalidOperationException>(() => r.Register(new Stub("X", 2, true)));
    }

    [Fact]
    public void Plugin_loader_tolerates_missing_and_broken_plugins()
    {
        using var t = new TempDir();
        Assert.Empty(PluginLoader.LoadFrom(Path.Combine(t.Path, "nope")).Providers);

        t.File(Path.Combine("Broken", "Broken.dll"), "not an assembly");
        var report = PluginLoader.LoadFrom(t.Path);
        Assert.Empty(report.Providers);
        Assert.Single(report.Errors);
    }
}

internal static class TestData
{
    public static string Path(string name) => System.IO.Path.Combine(AppContext.BaseDirectory, "Data", name);
}
