using SharpMarker.Domain;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

/// <summary>Converts between the preview's capture types and ScreenCaptureKit's, at the edge of the Mac capture adapters.</summary>
internal static class MacCaptureConversion
{
    internal static MacCaptureTarget ToMac( this PreviewCaptureTarget target ) =>
        new( target.DisplayId, target.PixelWidth, target.PixelHeight, target.ExcludedProcessId ) { IncludeApplication = target.IncludeApplication };

    internal static PreviewCaptureTarget ToPreview( this MacCaptureTarget target ) =>
        new( target.DisplayId, target.PixelWidth, target.PixelHeight, target.ExcludedProcessId ) { IncludeApplication = target.IncludeApplication };

    internal static PreviewCaptureFailure ToPreview( this MacCaptureFailure failure ) => failure switch
    {
        MacCaptureFailure.None => PreviewCaptureFailure.None,
        MacCaptureFailure.PermissionDenied => PreviewCaptureFailure.PermissionDenied,
        MacCaptureFailure.Unavailable => PreviewCaptureFailure.Unavailable,
        MacCaptureFailure.DisplayChanged => PreviewCaptureFailure.DisplayChanged,
        MacCaptureFailure.OverlayUnavailable => PreviewCaptureFailure.OverlayUnavailable,
        _ => PreviewCaptureFailure.NativeFailure
    };

    internal static PreviewCaptureResult ToPreview( this MacCaptureResult result )
    {
        if ( result.Frame is not { } frame )
        {
            return new( null, result.Failure.ToPreview( ) );
        }

        return new( new RasterPixels( frame.Width, frame.Height, frame.Bgra.AsMemory( ) ) );
    }

    /// <summary>The notice a Mac capture failure gives, in the preview's terms.</summary>
    internal static PreviewCaptureNotice Notice( this MacCaptureFailure failure ) => new( failure.ToPreview( ) );
}
