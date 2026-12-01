using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using Vsd2Vsdx.Core.Conversion;
using Vsd2Vsdx.Providers.Visio;
using Xunit.Abstractions;

namespace Vsd2Vsdx.Tests;

public sealed class VisioProviderTests
{
    [Fact]
    public void Searches_both_registry_views_with_the_current_process_view_first()
    {
        Assert.Equal(
            [true, false],
            VisioInstallationLocator.GetRegistryViewOrder(is64BitOperatingSystem: true, is64BitProcess: true));
        Assert.Equal(
            [false, true],
            VisioInstallationLocator.GetRegistryViewOrder(is64BitOperatingSystem: true, is64BitProcess: false));
        Assert.Equal(
            [false],
            VisioInstallationLocator.GetRegistryViewOrder(is64BitOperatingSystem: false, is64BitProcess: false));
    }

    [Fact]
    public void Uses_PowerShell_matching_the_registered_Visio_architecture()
    {
        var windowsDirectory = Path.Combine("C:", "Windows");

        Assert.Equal(
            Path.Combine(windowsDirectory, "SysWOW64", "WindowsPowerShell", "v1.0", "powershell.exe"),
            VisioInstallationLocator.GetPowerShellPath(windowsDirectory, true, is64BitView: false));
        Assert.Equal(
            Path.Combine(windowsDirectory, "System32", "WindowsPowerShell", "v1.0", "powershell.exe"),
            VisioInstallationLocator.GetPowerShellPath(windowsDirectory, true, is64BitView: true));
        Assert.Equal(
            Path.Combine(windowsDirectory, "System32", "WindowsPowerShell", "v1.0", "powershell.exe"),
            VisioInstallationLocator.GetPowerShellPath(windowsDirectory, false, is64BitView: false));
    }

    [Fact]
    public void Reports_COM_availability_and_wins_auto_provider_selection_when_available()
    {
        var provider = new VisioProvider(new FakeVisioWorker());
        var registry = new ProviderRegistry();
        registry.Register(provider);
        registry.Register(new AvailableProvider("libreoffice", 10));

        Assert.Equal("visio", registry.Resolve().Id);
        Assert.Equal(20, provider.Priority);
        Assert.True(provider.CheckAvailability().IsAvailable);
        Assert.NotEmpty(new VisioProvider().CheckAvailability().Detail);
    }

    [Fact]
    public async Task Reports_missing_source_without_starting_Visio()
    {
        var worker = new FakeVisioWorker();
        using var temp = new TempDir();
        var provider = new VisioProvider(worker);
        var result = await provider.ConvertAsync(
            new ConversionRequest(Path.Combine(temp.Path, "missing.vsd"), Path.Combine(temp.Path, "output.vsdx"), new ConversionOptions()),
            CancellationToken.None);

        Assert.Equal(ConversionErrorKind.SourceNotFound, result.ErrorKind);
        Assert.Equal(0, worker.Calls);
    }

    [Fact]
    public async Task Reports_corrupt_source_without_starting_Visio()
    {
        using var temp = new TempDir();
        var source = temp.File("broken.vsd", "not a Visio file");
        var worker = new FakeVisioWorker();
        var result = await new VisioProvider(worker).ConvertAsync(
            new ConversionRequest(source, Path.Combine(temp.Path, "output.vsdx"), new ConversionOptions()),
            CancellationToken.None);

        Assert.Equal(ConversionErrorKind.CorruptOrNotVisio, result.ErrorKind);
        Assert.Equal(0, worker.Calls);
    }

    [Theory]
    [InlineData(true, false, ConversionErrorKind.ComError, ConversionErrorKind.Timeout)]
    [InlineData(false, false, ConversionErrorKind.ComError, ConversionErrorKind.ComError)]
    [InlineData(false, false, ConversionErrorKind.AccessDenied, ConversionErrorKind.AccessDenied)]
    public async Task Returns_worker_timeout_and_COM_failures_without_output(
        bool timedOut,
        bool succeeded,
        ConversionErrorKind workerError,
        ConversionErrorKind expected)
    {
        using var temp = new TempDir();
        var source = Path.Combine(temp.Path, "source.vsd");
        File.Copy(TestData.Path("Visio11PlanWithDimensions.vsd"), source);
        var target = Path.Combine(temp.Path, "output.vsdx");
        var worker = new FakeVisioWorker
        {
            Result = new VisioWorkerResult(succeeded, TimedOut: timedOut, Error: "worker failure", ErrorKind: workerError),
        };
        var result = await new VisioProvider(worker).ConvertAsync(
            new ConversionRequest(source, target, new ConversionOptions()), CancellationToken.None);

        Assert.Equal(expected, result.ErrorKind);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task Rejects_worker_output_that_is_not_a_valid_VSDX_package()
    {
        using var temp = new TempDir();
        var source = Path.Combine(temp.Path, "source.vsd");
        File.Copy(TestData.Path("Visio11PlanWithDimensions.vsd"), source);
        var target = Path.Combine(temp.Path, "output.vsdx");

        var result = await new VisioProvider(new FakeVisioWorker()).ConvertAsync(
            new ConversionRequest(source, target, new ConversionOptions()), CancellationToken.None);

        Assert.Equal(ConversionErrorKind.UnsupportedFeature, result.ErrorKind);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task Publishes_only_validated_output_and_preserves_source_bytes()
    {
        using var temp = new TempDir();
        var source = Path.Combine(temp.Path, "source.vsd");
        File.Copy(TestData.Path("Visio11PlanWithDimensions.vsd"), source);
        var before = SHA256.HashData(File.ReadAllBytes(source));
        var target = Path.Combine(temp.Path, "output.vsdx");

        var result = await new VisioProvider(new FakeVisioWorker { CreateValidPackage = true }).ConvertAsync(
            new ConversionRequest(source, target, new ConversionOptions()), CancellationToken.None);

        Assert.Equal(ConversionStatus.SucceededWithWarnings, result.Status);
        Assert.Equal("visio", result.ProviderId);
        Assert.True(File.Exists(target));
        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(source)));
        Assert.Contains(result.Warnings, warning => warning.Contains("1 page", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Serializes_conversion_calls_to_a_single_COM_worker()
    {
        using var temp = new TempDir();
        var source = Path.Combine(temp.Path, "source.vsd");
        File.Copy(TestData.Path("Visio11PlanWithDimensions.vsd"), source);
        var worker = new FakeVisioWorker { CreateValidPackage = true, Delay = TimeSpan.FromMilliseconds(50) };
        var provider = new VisioProvider(worker);
        var requests = Enumerable.Range(0, 2).Select(index =>
        {
            var input = Path.Combine(temp.Path, $"source-{index}.vsd");
            File.Copy(source, input);
            return provider.ConvertAsync(
                new ConversionRequest(input, Path.Combine(temp.Path, $"output-{index}.vsdx"), new ConversionOptions()),
                CancellationToken.None);
        });

        var results = await Task.WhenAll(requests);

        Assert.All(results, result => Assert.Equal(ConversionStatus.SucceededWithWarnings, result.Status));
        Assert.Equal(1, worker.MaximumConcurrency);
    }

    private sealed class FakeVisioWorker : IVisioWorker
    {
        private int _activeCalls;
        private int _maximumConcurrency;

        public int Calls { get; private set; }
        public bool CreateValidPackage { get; init; }
        public TimeSpan Delay { get; init; }
        public int MaximumConcurrency => _maximumConcurrency;
        public VisioWorkerResult Result { get; init; } = new(true, Version: "test");

        public ProviderAvailability CheckAvailability() => ProviderAvailability.Available("test Visio");

        public async Task<VisioWorkerResult> ConvertAsync(
            string sourcePath,
            string outputPath,
            string workDirectory,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            Calls++;
            var active = Interlocked.Increment(ref _activeCalls);
            InterlockedExtensions.Max(ref _maximumConcurrency, active);
            try
            {
                if (Delay > TimeSpan.Zero)
                    await Task.Delay(Delay, cancellationToken);
                if (CreateValidPackage)
                    CreatePackage(outputPath);
                return Result;
            }
            finally
            {
                Interlocked.Decrement(ref _activeCalls);
            }
        }

        private static void CreatePackage(string path)
        {
            using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
            Add(archive, "[Content_Types].xml", "<Types/>");
            Add(archive, "_rels/.rels", "<Relationships/>");
            Add(archive, "visio/document.xml", "<VisioDocument><Fonts><Font NameU=\"Arial\"/></Fonts></VisioDocument>");
            Add(archive, "visio/pages/pages.xml", "<Pages><Page ID=\"1\"/></Pages>");
            Add(archive, "visio/pages/page1.xml",
                "<PageContents><PageSheet><Section N=\"Layer\"><Row IX=\"0\"/></Section></PageSheet><Shapes><Shape ID=\"1\"><Text>shape</Text></Shape></Shapes></PageContents>");
        }

        private static void Add(ZipArchive archive, string name, string content)
        {
            using var stream = new StreamWriter(archive.CreateEntry(name).Open());
            stream.Write(content);
        }
    }

    private sealed class AvailableProvider(string id, int priority) : IConversionProvider
    {
        public string Id => id;
        public string DisplayName => id;
        public int Priority => priority;
        public ProviderCapabilities Capabilities => ProviderCapabilities.None;
        public ProviderAvailability CheckAvailability() => ProviderAvailability.Available("test");
        public Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private static class InterlockedExtensions
    {
        public static void Max(ref int location, int value)
        {
            int current;
            do
            {
                current = Volatile.Read(ref location);
                if (current >= value)
                    return;
            } while (Interlocked.CompareExchange(ref location, value, current) != current);
        }
    }
}

public sealed class VisioProviderEndToEndTests(ITestOutputHelper output)
{
    [VisioEndToEndFact]
    public async Task Converts_real_VSD_and_closes_its_own_Visio_process()
    {
        var provider = new VisioProvider();
        var sources = GetSources();
        Assert.NotEmpty(sources);
        var existingProcesses = GetVisioProcessIdentities();

        foreach (var source in sources)
        {
            using var temp = new TempDir();
            var target = Path.Combine(temp.Path, Path.GetFileNameWithoutExtension(source) + ".vsdx");
            var sourceHash = SHA256.HashData(await File.ReadAllBytesAsync(source));
            var result = await provider.ConvertAsync(
                new ConversionRequest(source, target, new ConversionOptions { Timeout = TimeSpan.FromSeconds(120) }),
                CancellationToken.None);

            Assert.True(result.Status == ConversionStatus.SucceededWithWarnings,
                $"{source}: {result.ErrorKind} {result.ErrorMessage}");
            var metrics = VsdxPackageInspector.Inspect(target);
            Assert.NotNull(metrics);
            Assert.True(metrics!.PageCount > 0);
            Assert.True(metrics.ShapeCount > 0);
            Assert.Equal(sourceHash, SHA256.HashData(await File.ReadAllBytesAsync(source)));
            output.WriteLine($"{Path.GetFileName(source)}: {result.Warnings[0]} duration={result.Duration.TotalSeconds:0.0}s");
            Assert.Equal(existingProcesses, GetVisioProcessIdentities());
        }
    }

    [VisioEndToEndFact]
    public async Task Times_out_real_Visio_worker_and_cleans_up_its_process()
    {
        var source = GetSources().First();
        using var temp = new TempDir();
        var existingProcesses = GetVisioProcessIdentities();
        var result = await new VisioProvider().ConvertAsync(
            new ConversionRequest(
                source,
                Path.Combine(temp.Path, "timeout.vsdx"),
                new ConversionOptions { Timeout = TimeSpan.FromSeconds(2) }),
            CancellationToken.None);

        Assert.Equal(ConversionErrorKind.Timeout, result.ErrorKind);
        Assert.Equal(existingProcesses, GetVisioProcessIdentities());
        Assert.False(File.Exists(Path.Combine(temp.Path, "timeout.vsdx")));
        output.WriteLine($"{Path.GetFileName(source)}: {result.ErrorMessage}");
    }

    private static IReadOnlyList<string> GetSources()
    {
        var fixtureSources = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Data"), "*.vsd", SearchOption.TopDirectoryOnly);
        var configuredDirectory = Environment.GetEnvironmentVariable("VSD2VSDX_VISIO_TEST_DIR");
        if (!string.IsNullOrWhiteSpace(configuredDirectory) && Directory.Exists(configuredDirectory))
        {
            var configured = Directory.GetFiles(configuredDirectory, "*.vsd", SearchOption.TopDirectoryOnly);
            if (configured.Length > 0)
                return fixtureSources.Concat(configured).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        var configuredSource = Environment.GetEnvironmentVariable("VSD2VSDX_VISIO_TEST_SOURCE");
        if (configuredSource is { Length: > 0 })
            return [configuredSource];
        return fixtureSources
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IReadOnlyList<string> GetVisioProcessIdentities()
        => Process.GetProcessesByName("VISIO")
            .Select(process =>
            {
                using (process)
                    return $"{process.Id}:{process.StartTime.ToUniversalTime().Ticks}";
            })
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
}

public sealed class VisioEndToEndFactAttribute : FactAttribute
{
    public VisioEndToEndFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("VSD2VSDX_RUN_VISIO_E2E") != "1")
            Skip = "Set VSD2VSDX_RUN_VISIO_E2E=1 to run the licensed local Visio COM end-to-end test.";
        else if (!OperatingSystem.IsWindows())
            Skip = "Microsoft Visio COM automation is Windows-only.";
        else if (!new VisioProvider().CheckAvailability().IsAvailable)
            Skip = "Microsoft Visio COM is not registered on this machine.";
    }
}
