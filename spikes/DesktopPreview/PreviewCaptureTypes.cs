using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The display a capture reads, its size in device pixels and the process it leaves out: the preview's own capture target, so shared
/// code names no platform's capture types.
/// </summary>
internal sealed record PreviewCaptureTarget( uint DisplayId, int PixelWidth, int PixelHeight, int ExcludedProcessId )
{
    /// <summary>Eyedropper reads and recordings include the application; clean screenshots leave it out.</summary>
    internal bool IncludeApplication { get; init; }

    internal Func<IDisposable>? SuppressRecordingControls { get; init; }

    /// <summary>
    /// The display as it was when the target was chosen. A capture refuses the display if its place or rotation changed since, even when
    /// its pixel size stayed the same; null leaves that check out.
    /// </summary>
    internal PreviewCaptureDisplay? ExpectedDisplay { get; init; }

    internal static PreviewCaptureTarget ForRecording( PreviewDisplay display, Func<IDisposable> suppressControls )
    {
        var width = checked(( int ) Math.Round( display.LogicalSize.Width * display.BackingScale ));
        var height = checked(( int ) Math.Round( display.LogicalSize.Height * display.BackingScale ));

        return new( checked(( uint ) display.Id), width, height, Environment.ProcessId )
        { IncludeApplication = true, SuppressRecordingControls = suppressControls };
    }
}

/// <summary>Why a capture produced no pixels.</summary>
internal enum PreviewCaptureFailure
{
    None, PermissionDenied, Unavailable, DisplayChanged, OverlayUnavailable, NativeFailure
}

/// <summary>A captured display's pixels, or why there are none.</summary>
internal sealed record PreviewCaptureResult( RasterPixels? Pixels = null, PreviewCaptureFailure Failure = PreviewCaptureFailure.None );

/// <summary>What a capture that produced no pixels tells the person.</summary>
internal sealed record PreviewCaptureNotice( PreviewCaptureFailure Reason ) : WorkerNotice
{
    /// <summary>The notice for a capture this build or this system cannot make.</summary>
    internal static PreviewCaptureNotice Unavailable { get; } = new( PreviewCaptureFailure.Unavailable );

    /// <summary>The macOS version screen capture needs. MacCaptureSupport holds the same number for the backend; a test keeps them equal.</summary>
    internal const int MinimumMacMajorVersion = 14;

    public override string Format( UiText text ) => Reason switch
    {
        PreviewCaptureFailure.PermissionDenied =>
            "Screen Recording access is denied. Open System Settings > Privacy & Security > Screen Recording, " +
            $"enable {BuildInfo.ProductName}, then quit and reopen the app. macOS requires a relaunch before access takes effect. " +
            "After reopening, use Retry capture.",
        PreviewCaptureFailure.DisplayChanged => "The selected display changed or its device pixels could not be verified. Retry the capture.",
        PreviewCaptureFailure.OverlayUnavailable => "The overlay window could not be excluded. Retry after showing the drawing once.",
        PreviewCaptureFailure.Unavailable => UnavailableText( ),
        _ => "ScreenCaptureKit could not capture the selected display. Retry the capture."
    };

    /// <summary>On macOS capture needs a newer system; elsewhere the build has no screen capture of this kind yet.</summary>
    private static string UnavailableText( )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            return $"Screen capture requires macOS {MinimumMacMajorVersion} or later.";
        }

        return $"Screen capture is not available yet in {PreviewBuild.BuildName}.";
    }
}
