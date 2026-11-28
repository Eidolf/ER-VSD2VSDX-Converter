using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Win32;
using Vsd2Vsdx.Core.Conversion;
using System.Runtime.InteropServices;

namespace Vsd2Vsdx.Providers.LibreOffice;

/// <summary>Finds a LibreOffice executable: explicit path, bundled copy, environment, then standard install locations.</summary>
public static class SofficeLocator
{
    public const string EnvironmentVariable = "VSD2VSDX_SOFFICE";

    public static string? Find(string? explicitPath = null)
        => FindFrom(
            explicitPath,
            Environment.GetEnvironmentVariable(EnvironmentVariable),
            AppContext.BaseDirectory,
            Environment.GetEnvironmentVariable("PATH") ?? string.Empty);

    internal static string? FindFrom(string? explicitPath, string? configuredPath, string baseDirectory, string pathValue)
    {
        foreach (var candidate in Candidates(explicitPath, configuredPath, baseDirectory, pathValue))
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }
        return null;
    }

    private static IEnumerable<string?> Candidates(string? explicitPath, string? configuredPath, string baseDirectory, string pathValue)
    {
        yield return explicitPath;
        yield return configuredPath;

        var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        var exe = isWindows ? "soffice.exe" : "soffice";

        // A LibreOffice copy shipped next to the app (portable builds).
        yield return Path.Combine(baseDirectory, "libreoffice", "program", exe);
        yield return Path.Combine(baseDirectory, "LibreOfficePortable", "App", "libreoffice", "program", exe);

        // PATH
        foreach (var dir in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            yield return SafeCombine(dir, exe);
            if (!isWindows)
                yield return SafeCombine(dir, "libreoffice");
        }

        if (isWindows)
        {
            foreach (var root in new[]
                     {
                         Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                         Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                     }.Where(r => !string.IsNullOrEmpty(r)))
            {
                yield return Path.Combine(root, "LibreOffice", "program", exe);
            }
            yield return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "LibreOffice", "program", exe);
            yield return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "scoop", "apps", "libreoffice", "current", "program", exe);
            foreach (var candidate in WindowsRegistryCandidates())
                yield return candidate;
        }
        else
        {
            yield return "/usr/lib/libreoffice/program/soffice";
            yield return "/usr/lib64/libreoffice/program/soffice";
            yield return "/opt/libreoffice/program/soffice";
            yield return "/snap/bin/libreoffice";
            yield return "/Applications/LibreOffice.app/Contents/MacOS/soffice";
            foreach (var opt in SafeEnumerate("/opt", "libreoffice*"))
                yield return Path.Combine(opt, "program", "soffice");
        }
    }

    private static IEnumerable<string> WindowsRegistryCandidates()
    {
        if (!OperatingSystem.IsWindows())
            yield break;

        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                string? executable = null;
                string? searchPath = null;
                try
                {
                    using var root = RegistryKey.OpenBaseKey(hive, view);
                    using var appPath = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\soffice.exe");
                    executable = appPath?.GetValue(null) as string;
                    searchPath = appPath?.GetValue("Path") as string;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(executable))
                    yield return executable.Trim('"');
                if (!string.IsNullOrWhiteSpace(searchPath))
                    yield return SafeCombine(searchPath, "soffice.exe")!;
            }
        }
    }

    private static string? SafeCombine(string dir, string file)
    {
        try { return Path.Combine(dir.Trim('"'), file); }
        catch (ArgumentException) { return null; }
    }

    private static IEnumerable<string> SafeEnumerate(string dir, string pattern)
    {
        try { return Directory.Exists(dir) ? Directory.GetDirectories(dir, pattern) : []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }
}

/// <summary>
/// Runs headless LibreOffice to import a Visio file and save it as ODG.
///
/// LibreOffice allows only one running instance per user profile, so each concurrent
/// conversion leases its own profile directory from a pool. Profiles are reused across
/// files because creating one costs several seconds on first start.
/// </summary>
public sealed class SofficeRunner : IDisposable
{
    private readonly string _soffice;
    private readonly string _profileRoot;
    private readonly ConcurrentBag<string> _freeProfiles = [];
    private int _profileCounter;

    public SofficeRunner(string sofficePath, string? profileRoot = null)
    {
        _soffice = sofficePath;
        _profileRoot = profileRoot ?? Path.Combine(Path.GetTempPath(), "vsd2vsdx-lo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_profileRoot);
    }

    public sealed record RunResult(bool TimedOut, int ExitCode, string Output);

    public async Task<RunResult> ConvertToOdgAsync(string source, string outDir, TimeSpan timeout, CancellationToken ct)
    {
        var profile = LeaseProfile();
        try
        {
            var psi = new ProcessStartInfo(_soffice)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("--headless");
            psi.ArgumentList.Add("--norestore");
            psi.ArgumentList.Add("--nolockcheck");
            psi.ArgumentList.Add("--nodefault");
            psi.ArgumentList.Add("--nologo");
            psi.ArgumentList.Add("-env:UserInstallation=" + new Uri(profile).AbsoluteUri);
            psi.ArgumentList.Add("--convert-to");
            psi.ArgumentList.Add("odg");
            psi.ArgumentList.Add("--outdir");
            psi.ArgumentList.Add(outDir);
            psi.ArgumentList.Add(source);

            using var process = new Process { StartInfo = psi };
            process.Start();

            var stdout = process.StandardOutput.ReadToEndAsync(ct);
            var stderr = process.StandardError.ReadToEndAsync(ct);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeout);
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Kill(process);
                if (ct.IsCancellationRequested)
                    throw;
                return new RunResult(true, -1, "LibreOffice did not finish within " + timeout);
            }

            var output = (await SafeAwait(stdout) + Environment.NewLine + await SafeAwait(stderr)).Trim();
            return new RunResult(false, process.ExitCode, output);
        }
        finally
        {
            _freeProfiles.Add(profile);
        }
    }

    private static async Task<string> SafeAwait(Task<string> t)
    {
        try { return await t.ConfigureAwait(false); }
        catch (OperationCanceledException) { return string.Empty; }
    }

    private static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Already exited.
        }
    }

    private string LeaseProfile()
    {
        if (_freeProfiles.TryTake(out var p))
            return p;
        var dir = Path.Combine(_profileRoot, "profile-" + Interlocked.Increment(ref _profileCounter));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_profileRoot))
                Directory.Delete(_profileRoot, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A LibreOffice child might still hold a file; the OS temp cleanup will get it.
        }
    }
}
