namespace Vsd2Vsdx.Core.Conversion;

/// <summary>Diagram features a provider is able to carry over into the VSDX output.</summary>
[Flags]
public enum ProviderCapabilities
{
    None = 0,
    Geometry = 1 << 0,
    Text = 1 << 1,
    Formatting = 1 << 2,
    Images = 1 << 3,
    MultiPage = 1 << 4,
    PageSize = 1 << 5,
    Layers = 1 << 6,
    Masters = 1 << 7,
    ConnectorGlue = 1 << 8,
    ShapeData = 1 << 9,
    LiveTextFields = 1 << 10,
    DocumentMetadata = 1 << 11,
}

public enum ConversionStatus
{
    Succeeded,
    Failed,
    Skipped,
    SucceededWithWarnings,
}

/// <summary>Why a conversion failed. Lets the UI/CLI/report group failures meaningfully.</summary>
public enum ConversionErrorKind
{
    None,
    SourceNotFound,
    CorruptOrNotVisio,
    PasswordProtected,
    UnsupportedFeature,
    AccessDenied,
    DiskFull,
    Timeout,
    ProviderUnavailable,
    Cancelled,
    Unknown,
    InvalidTarget,
    ComError,
}

public sealed record ConversionOptions
{
    /// <summary>Maximum time a single file may take before the engine is killed.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(5);
}

public sealed record ConversionRequest(string SourcePath, string TargetPath, ConversionOptions Options);

public sealed record ConversionResult
{
    public const string UnverifiedFidelityWarning = "Independent verification of conversion fidelity and Visio compatibility is not recorded.";

    public required string SourcePath { get; init; }
    public string? TargetPath { get; init; }
    public required ConversionStatus Status { get; init; }
    public ConversionErrorKind ErrorKind { get; init; } = ConversionErrorKind.None;
    public string? ErrorMessage { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public string? ProviderId { get; init; }
    public TimeSpan Duration { get; init; }

    public static ConversionResult Fail(ConversionRequest req, ConversionErrorKind kind, string message, string? providerId = null, TimeSpan duration = default)
        => new()
        {
            SourcePath = req.SourcePath,
            Status = ConversionStatus.Failed,
            ErrorKind = kind,
            ErrorMessage = message,
            ProviderId = providerId,
            Duration = duration,
        };
}

public sealed record ProviderAvailability(bool IsAvailable, string Detail)
{
    public static ProviderAvailability Available(string detail) => new(true, detail);
    public static ProviderAvailability Unavailable(string detail) => new(false, detail);
}
