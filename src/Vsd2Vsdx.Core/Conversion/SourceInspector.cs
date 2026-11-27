namespace Vsd2Vsdx.Core.Conversion;

public static class ErrorClassifier
{
    // Windows: ERROR_HANDLE_DISK_FULL (39), ERROR_DISK_FULL (112). Unix: ENOSPC (28), EDQUOT (122).
    private static readonly int[] DiskFullCodes = [39, 112, 28, 122];

    public static bool IsDiskFull(IOException ex)
    {
        var code = ex.HResult & 0xFFFF;
        return DiskFullCodes.Contains(code)
            || ex.Message.Contains("No space left", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("not enough space", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("Disk quota", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Cheap checks before an expensive engine run, so obvious problems get precise
/// error messages instead of a generic "could not be loaded".
/// </summary>
public static class SourceInspector
{
    public sealed record Problem(ConversionErrorKind Kind, string Message);

    private static readonly byte[] OleMagic = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];

    public static Problem? Inspect(string path)
    {
        try
        {
            if (!File.Exists(path))
                return new Problem(ConversionErrorKind.SourceNotFound, "File not found.");

            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length == 0)
                return new Problem(ConversionErrorKind.CorruptOrNotVisio, "The file is empty.");

            var header = new byte[8];
            var read = fs.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
            var ext = Path.GetExtension(path).ToLowerInvariant();

            if (ext is ".vsd" or ".vss" or ".vst")
            {
                if (read < 8 || !header.AsSpan().SequenceEqual(OleMagic))
                {
                    // A .vsdx renamed to .vsd is a zip; say so, it is a common mix-up.
                    if (read >= 2 && header[0] == 'P' && header[1] == 'K')
                        return new Problem(ConversionErrorKind.CorruptOrNotVisio, "The file is a ZIP package (probably already VSDX), not a legacy VSD.");
                    return new Problem(ConversionErrorKind.CorruptOrNotVisio, "Not a Visio binary file (OLE header missing).");
                }
            }

            return null;
        }
        catch (UnauthorizedAccessException ex)
        {
            return new Problem(ConversionErrorKind.AccessDenied, "No permission to read the file: " + ex.Message);
        }
        catch (IOException ex)
        {
            return new Problem(ConversionErrorKind.AccessDenied, "The file could not be opened: " + ex.Message);
        }
    }
}
