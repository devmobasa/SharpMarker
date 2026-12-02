using SharpMarker.Domain;
using SharpMarker.Platform.Mac;
using SharpMarker.Services.Capture;

namespace SharpMarker.DesktopPreview;

/// <summary>One immutable layout for a capture batch. Every native read must still match it before and after acquisition.</summary>
internal sealed class PreviewDesktopCapture( MacScreenCapture capture, IMacCaptureCatalog? catalog, PreviewCaptureTarget selected,
    PreviewCaptureDisplay display, PreviewDesktopSnapshot? layout ) : IPreviewDesktopCapture
{
    public bool Available => true;

    public CaptureGeometry Geometry { get; } = PreviewCaptureLayout.Geometry( display );

    internal IReadOnlyList<PreviewCaptureDisplay> Displays { get; } = layout?.Displays.ToArray( ) ?? [display];

    internal bool ReadAndValidateLayout( )
    {
        if ( catalog is null || layout is null )
        {
            return true;
        }

        var current = catalog
            .Read( )
            .Displays
            .ToPreview( );

        return current.Length == layout.Displays.Length && layout.Displays.All( current.Contains );
    }

    public async Task<DirectCaptureResult> CaptureAsync( TimeSpan budget, CancellationToken stop, string? output = null )
    {
        stop.ThrowIfCancellationRequested( );
        var targetDisplay = output is null ? display : Displays.SingleOrDefault( item => PreviewCaptureLayout.Geometry( item ).Name == output );
        if ( targetDisplay is null || !ReadAndValidateLayout( ) )
        {
            return Changed( );
        }

        var target = new PreviewCaptureTarget( targetDisplay.Id, targetDisplay.PixelWidth, targetDisplay.PixelHeight, selected.ExcludedProcessId )
        {
            ExpectedDisplay = targetDisplay
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource( stop );
        timeout.CancelAfter( budget );
        var result = await capture
            .CaptureAuthorizedAsync( target.ToMac( ), timeout.Token )
            .ConfigureAwait( false );
        stop.ThrowIfCancellationRequested( );
        if ( result.Frame is not { } frame )
        {
            return new( null, false, result.Failure.Notice( ) );
        }

        if ( !ReadAndValidateLayout( ) )
        {
            return Changed( );
        }

        return new( new RasterPixels( frame.Width, frame.Height, frame.Bgra.AsMemory( ) ), true, null,
            Output: PreviewCaptureLayout.Geometry( targetDisplay ) );
    }

    private static DirectCaptureResult Changed( ) => new( null, false, new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) );
}
