using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

/// <summary>Converts between the preview's capture types and ScreenCaptureKit's, at the edge of the Mac capture adapters.</summary>
internal static class MacCaptureConversion
{
    internal static MacCaptureTarget ToMac( this PreviewCaptureTarget target ) => new( target.DisplayId, target.PixelWidth, target.PixelHeight,
        target.ExcludedProcessId )
    {
        IncludeApplication = target.IncludeApplication,
        ExpectedDisplay = target.ExpectedDisplay?.ToMac( )
    };

    internal static PreviewCaptureTarget ToPreview( this MacCaptureTarget target ) => new( target.DisplayId, target.PixelWidth, target.PixelHeight,
        target.ExcludedProcessId )
    {
        IncludeApplication = target.IncludeApplication,
        ExpectedDisplay = target.ExpectedDisplay?.ToPreview( )
    };

    internal static PreviewDesktopSnapshot ToPreview( this MacDesktopSnapshot desktop ) => new( desktop.Displays.ToPreview( ),
        Converted( desktop.Windows, ToPreview ), desktop.FrontmostProcessId );

    /// <summary>The displays alone, for checks that never look at the windows.</summary>
    internal static ImmutableArray<PreviewCaptureDisplay> ToPreview( this ImmutableArray<MacCaptureDisplay> displays ) => Converted( displays, ToPreview );

    /// <summary>Converts each item in order. An uninitialized array stays uninitialized, so a read that never touches it still does not fail.</summary>
    private static ImmutableArray<TPreview> Converted<TMac, TPreview>( ImmutableArray<TMac> items, Func<TMac, TPreview> convert )
    {
        if ( items.IsDefault )
        {
            return default;
        }

        return [.. items.Select( convert )];
    }

    internal static PreviewCaptureDisplay ToPreview( this MacCaptureDisplay display ) => new( display.Id, display.Bounds.ToPreview( ), display.PixelWidth,
        display.PixelHeight, display.Rotation );

    internal static MacCaptureDisplay ToMac( this PreviewCaptureDisplay display ) => new( display.Id, display.Bounds.ToMac( ), display.PixelWidth,
        display.PixelHeight, display.Rotation );

    internal static PreviewCaptureWindow ToPreview( this MacCaptureWindow window ) => new( window.Id, window.ProcessId, window.Layer, window.Alpha,
        window.Bounds.ToPreview( ) );

    internal static PreviewCaptureBounds ToPreview( this MacCaptureBounds bounds ) => new( bounds.X, bounds.Y, bounds.Width, bounds.Height );

    internal static MacCaptureBounds ToMac( this PreviewCaptureBounds bounds ) => new( bounds.X, bounds.Y, bounds.Width, bounds.Height );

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
