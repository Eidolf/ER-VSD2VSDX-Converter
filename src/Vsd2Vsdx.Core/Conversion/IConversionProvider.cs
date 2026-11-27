namespace Vsd2Vsdx.Core.Conversion;

/// <summary>
/// A conversion engine. UI, CLI and batch processing depend only on this interface,
/// so engines can be added or replaced without touching them.
/// </summary>
/// <remarks>
/// Implementations must be thread-safe: the batch engine calls <see cref="ConvertAsync"/>
/// concurrently from several workers. They must never modify the source file and must
/// only create <see cref="ConversionRequest.TargetPath"/> once the output is complete
/// (write to a temporary file, then move).
/// </remarks>
public interface IConversionProvider
{
    /// <summary>Stable identifier used on the command line and in reports, e.g. "libreoffice".</summary>
    string Id { get; }

    string DisplayName { get; }

    /// <summary>Higher wins when the user does not pick a provider explicitly.</summary>
    int Priority { get; }

    ProviderCapabilities Capabilities { get; }

    /// <summary>Checks whether the engine is installed / licensed. Must be cheap and must not throw.</summary>
    ProviderAvailability CheckAvailability();

    /// <summary>Converts one file. Expected failures are returned as a failed result, not thrown.</summary>
    Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken cancellationToken);
}
