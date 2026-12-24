using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Capture;

/// <summary>
/// Draws the overlay's drawing over each output a capture read, before the window crop and the multi-output stitch: the toolbar's output with
/// its own viewport, and each other monitor taking part with the viewport and page it shows. Any other output is left as it was read.
/// </summary>
/// <param name="lifecycle">Brings the overlay back once every output is read, so that nothing is drawn while it is hidden.</param>
/// <param name="others">The other monitors taking part, which a capture across monitors draws on too.</param>
public sealed class AnnotatedDesktopCapture(
    Session snapshot,
    Viewport viewport,
    CaptureGeometry geometry,
    Func<AssetId, ReadOnlyMemory<byte>?> assets,
    bool antialiasing = true,
    InkColors? colors = null,
    AcquisitionLifecycle? lifecycle = null,
    IReadOnlyList<MonitorView>? others = null )
{
    /// <summary>Something to draw: on the active page, or on a page another monitor keeps of its own.</summary>
    public static bool HasContent( Session snapshot ) =>
        HasContent( snapshot, snapshot.Document.Active ) || KeptPages( snapshot ).Any( page => HasContent( snapshot, page ) );

    private static bool HasContent( Session snapshot, Scene scene ) => !scene.Shapes.IsEmpty || !snapshot.Document.BackdropOf( scene ).IsLive;

    /// <summary>The pages other monitors keep of their own, which are still in the document.</summary>
    private static IEnumerable<Scene> KeptPages( Session snapshot ) => snapshot
        .ViewPages.Values.Select( page => snapshot.Document.Scenes.FirstOrDefault( scene => scene.Id == page ) )
        .OfType<Scene>( );

    /// <summary>Every output the capture needs is read: the overlay comes back before the first of them is drawn on.</summary>
    internal Task PixelsAcquiredAsync( CancellationToken stop ) => lifecycle?.PixelsAcquired( stop ) ?? Task.CompletedTask;

    /// <summary>The read of <paramref name="output"/> with the drawing shown there; without pixels when the two would not match.</summary>
    public DirectCaptureResult Draw( DirectCaptureResult read, CaptureGeometry output, CancellationToken stop )
    {
        if ( !read.Verified || read.Pixels is not { } pixels )
        {
            return read;
        }

        if ( output.Name != geometry.Name )
        {
            return DrawOther( read, pixels, output.Name, stop );
        }

        return Compose( read, pixels, snapshot, snapshot.Document.Active, viewport, assets, antialiasing, colors, stop );
    }

    /// <summary>
    /// Another monitor taking part, with the drawing it shows: the page it keeps, or the active page, at its own place. A monitor showing
    /// its frozen tile is refused, as its live read no longer matches what it shows; an output not taking part is left as it was read.
    /// </summary>
    private DirectCaptureResult DrawOther( DirectCaptureResult read, RasterPixels pixels, string? output, CancellationToken stop )
    {
        if ( others?.FirstOrDefault( view => view.Output == output ) is not { } view )
        {
            return read;
        }

        if ( view.Viewport.Frozen is not null )
        {
            return new( null, false, WorkerNoticeId.FrozenCaptureUnreliable );
        }

        var page = view.Page is { } kept ? snapshot.Document.Scenes.FirstOrDefault( scene => scene.Id == kept ) : null;

        return Compose( read, pixels, snapshot, page ?? snapshot.Document.Active, view.Viewport, assets, antialiasing, colors, stop );
    }

    /// <summary>One output's read with the drawing of <paramref name="scene"/> rendered over it as <paramref name="shown"/> shows it.</summary>
    public static DirectCaptureResult Compose( DirectCaptureResult read, RasterPixels pixels, Session snapshot, Scene scene, Viewport shown,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, bool antialiasing, InkColors? colors, CancellationToken stop )
    {
        var backdrop = snapshot.Document.BackdropOf( scene );
        if ( backdrop.IsLive &&
             (shown is { Zoom: > 1 } or { Frozen: not null }) &&
             (shown.Frozen is not { Verified: true } frozen || assets( frozen.Asset ) is not { IsEmpty: false }) )
        {
            return new( null, false, WorkerNoticeId.FrozenCaptureUnreliable );
        }

        if ( ExportPreparationService.MissingImage( scene, snapshot.Document.Assets, assets ) is { } missing )
        {
            return new( null, false, missing );
        }

        var desktopShown = shown.Frozen is null ? shown with { Frozen = new( CapturePixels.Desktop, true ) } : shown;
        var annotated = DocumentRaster.RenderOverDesktop( scene, backdrop, desktopShown, CapturePixels.Desktop, pixels, assets,
            asset => snapshot.Document.Assets.GetValueOrDefault( asset ), antialiasing, stop, colors );

        return read with { Pixels = annotated };
    }
}
