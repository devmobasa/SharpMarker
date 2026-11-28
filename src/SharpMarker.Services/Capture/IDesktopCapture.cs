using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Capture;

/// <summary>
/// Reads the overlay's output in process, as the compositor shows it. The application implements it over the overlay's own Wayland
/// connection; a worker awaits it after the overlay is hidden.
/// </summary>
public interface IDesktopCapture
{
    /// <summary>Whether the compositor offers direct capture at all, so a caller can refuse before starting any selection.</summary>
    bool Available { get; }

    /// <summary>
    /// Captures the overlay's output, or the output named <paramref name="output"/>, within <paramref name="budget"/>. Capture failures are
    /// results; only cancellation throws.
    /// </summary>
    Task<DirectCaptureResult> CaptureAsync( TimeSpan budget, CancellationToken stop, string? output = null );
}

/// <param name="Pixels">Upright, tightly packed, opaque BGRA at native size, when the capture succeeded.</param>
/// <param name="Verified">The whole output, unchanged since the capture was asked for, at its native size.</param>
/// <param name="Failure">Why there are no pixels, formatted only at the owner boundary.</param>
/// <param name="Unavailable">The compositor offers no direct capture or it is turned off; a fallback is not a failure then.</param>
/// <param name="Backend">The protocol that captured: <c>ext</c> or <c>wlr</c>.</param>
/// <param name="Output">The output as it was when read; a caller that mapped coordinates onto other geometry must not use the pixels.</param>
public sealed record DirectCaptureResult(
    RasterPixels? Pixels,
    bool Verified,
    WorkerNotice? Failure,
    bool Unavailable = false,
    string? Backend = null,
    CaptureGeometry? Output = null )
{
}
