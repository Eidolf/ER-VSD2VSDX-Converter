using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Vsd2Vsdx.Core.Conversion;

public static class PathSafety
{
    public static SourcePathSet CreateSourceSet(IEnumerable<string> sources)
    {
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;
        var paths = new HashSet<string>(comparison);
        foreach (var source in sources)
        {
            try
            {
                paths.Add(Path.GetFullPath(source));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
            {
                // The batch worker reports invalid source paths as per-file failures.
            }
        }
        var identities = new HashSet<FileIdentity>();
        string? identityError = null;
        foreach (var path in paths)
        {
            if (!File.Exists(path))
                continue;
            try
            {
                identities.Add(GetIdentity(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                identityError ??= ex.Message;
            }
        }

        return new SourcePathSet(paths, identities, identityError);
    }

    public static bool RefersToSameFile(string first, string second)
    {
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var firstPath = Path.GetFullPath(first);
        var secondPath = Path.GetFullPath(second);
        if (string.Equals(firstPath, secondPath, comparison))
            return true;

        if (!File.Exists(firstPath) || !File.Exists(secondPath))
            return false;

        var firstIdentity = GetIdentity(firstPath);
        var secondIdentity = GetIdentity(secondPath);
        return firstIdentity == secondIdentity;
    }

    public sealed class SourcePathSet
    {
        private readonly HashSet<string> _paths;
        private readonly HashSet<FileIdentity> _identities;
        private readonly string? _identityError;

        internal SourcePathSet(HashSet<string> paths, HashSet<FileIdentity> identities, string? identityError)
        {
            _paths = paths;
            _identities = identities;
            _identityError = identityError;
        }

        public bool Contains(string path)
        {
            var fullPath = Path.GetFullPath(path);
            if (_paths.Contains(fullPath))
                return true;
            if (!File.Exists(fullPath))
                return false;
            if (_identityError is not null)
                throw new IOException("Could not verify source file identities: " + _identityError);
            return _identities.Contains(GetIdentity(fullPath));
        }
    }

    private static FileIdentity GetIdentity(string path)
    {
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (OperatingSystem.IsWindows())
        {
            if (!GetFileInformationByHandle(handle, out var info))
                throw new IOException($"Could not verify file identity for '{path}'.", Marshal.GetExceptionForHR(Marshal.GetHRForLastWin32Error()));
            return new FileIdentity(info.VolumeSerialNumber, ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow);
        }

        if (OperatingSystem.IsLinux())
        {
            if (Statx(AtCurrentWorkingDirectory, path, 0, StatxBasicStats, out var info) != 0)
                throw new IOException($"Could not verify file identity for '{path}'.", Marshal.GetExceptionForHR(Marshal.GetHRForLastWin32Error()));
            return new FileIdentity(((ulong)info.DeviceMajor << 32) | info.DeviceMinor, info.Inode);
        }

        throw new IOException($"File identity verification is not supported on {RuntimeInformation.OSDescription}; refusing an unverified write target.");
    }

    internal readonly record struct FileIdentity(ulong Device, ulong Inode);

    private const int AtCurrentWorkingDirectory = -100;
    private const uint StatxBasicStats = 0x7ff;

    [DllImport("libc", EntryPoint = "statx", SetLastError = true)]
    private static extern int Statx(
        int directoryFileDescriptor,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        int flags,
        uint mask,
        out LinuxStatx statx);

    [StructLayout(LayoutKind.Sequential)]
    private struct LinuxStatx
    {
        public uint Mask;
        public uint BlockSize;
        public ulong Attributes;
        public uint LinkCount;
        public uint UserId;
        public uint GroupId;
        public ushort Mode;
        public ushort Spare0;
        public ulong Inode;
        public ulong Size;
        public ulong Blocks;
        public ulong AttributesMask;
        public LinuxStatxTimestamp AccessTime;
        public LinuxStatxTimestamp BirthTime;
        public LinuxStatxTimestamp ChangeTime;
        public LinuxStatxTimestamp ModifyTime;
        public uint DeviceIdMajor;
        public uint DeviceIdMinor;
        public uint DeviceMajor;
        public uint DeviceMinor;
        public ulong MountId;
        public uint DirectIoMemoryAlignment;
        public uint DirectIoOffsetAlignment;
        public ulong Spare0_0;
        public ulong Spare0_1;
        public ulong Spare0_2;
        public ulong Spare0_3;
        public ulong Spare0_4;
        public ulong Spare0_5;
        public ulong Spare0_6;
        public ulong Spare0_7;
        public ulong Spare0_8;
        public ulong Spare0_9;
        public ulong Spare0_10;
        public ulong Spare0_11;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LinuxStatxTimestamp
    {
        public long Seconds;
        public uint Nanoseconds;
        public int Reserved;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out ByHandleFileInformation information);

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }
}
