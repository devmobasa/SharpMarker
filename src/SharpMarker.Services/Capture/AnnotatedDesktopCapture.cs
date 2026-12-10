using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Capture;

/// <summary>
/// Composites the overlay's drawing over each output it reads, before the existing window crop and multi-output stitch: the toolbar's
/// output with its own viewport, and each other monitor taking part with the viewport and page it shows. Any other output is read as it is.
/// </summary>
/// <param name="others">The other monitors taking part, which a capture across monitors draws on too.</param>
public sealed class AnnotatedDesktopCapture(
    IDesktopCapture desktop,
    Session snapshot,
    Viewport viewport,
    CaptureGeometry geometry,
    Func<AssetId, ReadOnlyMemory<byte>?> assets,
    bool antialiasing = true,
    InkColors? colors = null,
    AcquisitionLifecycle? lifecycle = null,
    IReadOnlyList<MonitorView>? others = null ) : IDesktopCapture
{
    public bool Available => desktop.Available;

    /// <summary>Something to draw: on the active page, or on a page another monitor keeps of its own.</summary>
    public static bool HasContent( Session snapshot ) =>
        HasContent( snapshot, snapshot.Document.Active ) || KeptPages( snapshot ).Any( page => HasContent( snapshot, page ) );

    private static bool HasContent( Session snapshot, Scene scene ) => !scene.Shapes.IsEmpty || !snapshot.Document.BackdropOf( scene ).IsLive;

    /// <summary>The pages other monitors keep of their own, which are still in the document.</summary>
    private static IEnumerable<Scene> KeptPages( Session snapshot ) => snapshot
        .ViewPages.Values.Select( page => snapshot.Document.Scenes.FirstOrDefault( scene => scene.Id == page ) )
        .OfType<Scene>( );

    public async Task<DirectCaptureResult> CaptureAsync( TimeSpan budget, CancellationToken stop, string? output = null )
    {
        var read = await desktop
            .CaptureAsync( budget, stop, output )
            .ConfigureAwait( false );

        if ( output is not null && output != geometry.Name )
        {
            return Other( read, output, stop );
        }

        if ( !read.Verified || read.Pixels is not { } pixels || read.Output is { } actual && actual != geometry )
        {
            return read;
        }

        if ( lifecycle is not null )
        {
            await lifecycle
                .PixelsAcquired( stop )
                .ConfigureAwait( false );
        }

        return Compose( read, pixels, snapshot, snapshot.Document.Active, viewport, assets, antialiasing, colors, stop );
    }

    /// <summary>
    /// Another monitor taking part, with the drawing it shows: the page it keeps, or the active page, at its own place. A monitor showing
    /// its frozen tile is refused, as its live read no longer matches what it shows; an output not taking part is read as it is.
    /// </summary>
    private DirectCaptureResult Other( DirectCaptureResult read, string output, CancellationToken stop )
    {
        if ( others?.FirstOrDefault( view => view.Output == output ) is not { } view || !read.Verified || read.Pixels is not { } pixels )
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

        var png = CapturePixels.Png( pixels );
        if ( png is null )
        {
            throw new ArgumentException( "The desktop pixels are invalid" );
        }

        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
        var desktopShown = shown.Frozen is null ? shown with { Frozen = new( id, true ) } : shown;

        ReadOnlyMemory<byte>? Read( AssetId asset ) => asset == id ? png : assets( asset );

        var rendered = DocumentRaster.Render( scene, backdrop, desktopShown, pixels.Width, pixels.Height, Read,
            asset => snapshot.Document.Assets.GetValueOrDefault( asset ), antialiasing: antialiasing, stop: stop, colors: colors );

        if ( !backdrop.IsLive )
        {
            rendered = ExportPixels.OverDesktop( pixels, rendered );
        }

        stop.ThrowIfCancellationRequested( );
        var annotated = CapturePixels.Decode( rendered );
        if ( annotated is null )
        {
            throw new ArgumentException( "The screenshot could not be rendered" );
        }

        return read with { Pixels = annotated };
    }
}
