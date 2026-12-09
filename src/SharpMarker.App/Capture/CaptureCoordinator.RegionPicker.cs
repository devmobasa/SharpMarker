using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Images;

namespace SharpMarker.App;

/// <summary>
/// The region picker's side in the App: it lists the compositor's windows when the picker opens, and crops the region it chose from the
/// frozen desktop the picker showed, so nothing is captured again and the overlay never hides.
/// </summary>
internal sealed partial class CaptureCoordinator
{
    private void PrepareRegionReview( PrepareRegionReview request )
    {
        if ( HeldFrozen( request.Frozen ) is not { } frozen )
        {
            _host.ApplyCompletion( request.Operation, request.Fail( WorkerNoticeId.FrozenScreenMissing ) );

            return;
        }

        var owned = _persistence.RetainSnapshot( request.Snapshot );
        var pending = _persistence.PendingAssets;
        var antialiasing = _controller.Antialiasing;
        // Text halos read the frozen desktop the picker showed.
        var colors = _controller.ExportColors.OverScreen( request.Viewport );
        _workers.Start( request, stop =>
        {
            var pixels = frozen.Pixels( stop ) ?? throw new ArgumentException( "The frozen screen is no longer available" );
            var assets = SnapshotAssets.Reader( owned, frozen, pending, stop );

            return RegionReviewPreparation.Prepare( pixels, request.Snapshot, request.Viewport, request.Region, assets, request.IncludeDrawings,
                stop, antialiasing, colors );
        }, owned );
    }

    private void InsertReviewedRegion( InsertReviewedRegion request )
    {
        var style = _controller.State.Session.Tools.StyleFor( Tool.Image );
        _workers.Start( request, stop => CapturedObject( ExportPixels.Crop( request.Png, request.Crop ), request.Scene, request.Bounds, style, stop ) );
    }

    /// <summary>The latest window listing, which shutdown waits for; each listing ends within the IPC timeout.</summary>
    private Task _windowWork = Task.CompletedTask;

    private void ListPickerWindows( ListWindows request )
    {
        if ( Overlay is not { } overlay )
        {
            return;
        }

        var output = overlay.CaptureGeometry;
        var viewport = _controller.State.Viewport.Size;
        _windowWork = Task.Run( async ( ) =>
        {
            try
            {
                var windows = await new WindowLister( )
                    .ListAsync( output, CancellationToken.None )
                    .ConfigureAwait( false );

                _completions.Post( new WindowsFound( request.Picker,
                    [.. windows.Select( window => new PickerWindow( InViewport( window.Visible, output, viewport ), window.Size ) )] ) );
            }
            catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
            {
                _logger.LogDebug( error, "The compositor's windows could not be listed; the picker selects regions only." );
            }
        } );
    }

    /// <summary>
    /// The view a region is cropped from: the frozen desktop it was picked on, with the other monitors' tiles when it is theirs too, so a blur
    /// across a seam samples them as the overlay does.
    /// </summary>
    private Viewport RegionSourceView( AssetId asset )
    {
        var view = _controller.State.Viewport;
        var tiles = view.Frozen is { } frozen && frozen.Asset == asset ? frozen.Tiles : [];

        return view with { Frozen = new( asset, true ) { Tiles = tiles } };
    }

    /// <summary>A region screenshot the picker chose: cropped from the frozen desktop, encoded and delivered on a worker.</summary>
    internal void CaptureFrozenRegion( CaptureScreen request, Rect2 region, AssetId asset )
    {
        if ( HeldFrozen( asset ) is not { } frozen )
        {
            _host.ApplyCompletion( request.Operation, request.Fail( WorkerNoticeId.FrozenScreenMissing ) );

            return;
        }

        var config = _host.Config.Capture;
        var name = ShownName( );
        var viewport = _controller.State.Viewport.Size;
        var snapshot = _controller.State.Session;
        var owned = config.IncludeDrawings ? _persistence.RetainSnapshot( snapshot ) : null;
        var pending = _persistence.PendingAssets;
        var antialiasing = _controller.Antialiasing;
        var sourceView = RegionSourceView( asset );
        var colors = _controller.ExportColors.OverScreen( sourceView );
        _workers.Start( request, async stop =>
        {
            byte[]? bytes;
            if ( owned is not null && frozen.Pixels( stop ) is { } desktop )
            {
                var image = RegionReviewPreparation.Prepare( desktop, snapshot, sourceView, region, SnapshotAssets.Reader( owned, frozen, pending, stop ), true,
                    stop, antialiasing, colors );

                var drawings = image.Region!.Drawings;
                if ( drawings is null )
                {
                    _logger.LogWarning( "{Notice}", image.Region.DrawingsFailure?.Diagnostic );

                    return new OperationFailure( WorkerNoticeId.OperationFailed );
                }

                bytes = CapturePixels.Encode( drawings.Png.ToArray( ), config.Format );
            }
            else
            {
                bytes = Crop( frozen, viewport, region, stop ) is { } pixels ? CapturePixels.Encode( pixels, config.Format ) : null;
            }

            if ( bytes is null )
            {
                return new OperationFailure( WorkerNoticeId.FrozenScreenCropFailed );
            }

            var result = await new CaptureDeliveryService( _logger, Clipboard, exitAfterCapture: _launch.ExitAfterCapture,
                    recents: context.Captures, time: _time )
                .DeliverAsync( bytes, request.Sink, config, name, stop, drawings: owned is not null && !snapshot.Document.Active.Shapes.IsEmpty )
                .ConfigureAwait( false );

            return result.Success ? new OperationMessage( result.Feedback, result.Exit, result.SavedPath ) : new OperationFailure( result.Feedback );
        }, owned );
    }

    /// <summary>
    /// Capture region as image object: the region the picker chose, cropped from the frozen desktop and placed exactly over the desktop it
    /// shows, in scene coordinates.
    /// </summary>
    private void CaptureObject( CaptureRegionObject request )
    {
        if ( HeldFrozen( request.Frozen ) is not { } frozen )
        {
            _host.ApplyCompletion( request.Operation, request.Fail( WorkerNoticeId.FrozenScreenMissing ) );

            return;
        }

        var style = _controller.State.Session.Tools.StyleFor( Tool.Image );

        OperationCompletion<ShapeClipboardResult> Work( CancellationToken stop )
        {
            var png = Crop( frozen, request.Viewport.Size, request.Region, stop ) is { } pixels ? CapturePixels.Png( pixels ) : null;
            if ( png is null )
            {
                return new OperationFailure( WorkerNoticeId.FrozenScreenCropFailed );
            }

            // The crop is in the monitor's own desktop; the object stands on that monitor's part of the canvas.
            var region = Within( request.Region, request.Viewport.Size )
                .Translate( request.Viewport.TopLeft );

            return CapturedObject( png, request.Scene, region, style, stop );
        }

        _workers.Start( request, Work );
    }

    private OperationCompletion<ShapeClipboardResult> CapturedObject( byte[] png, SceneId scene, Rect2 region, Style style, CancellationToken stop )
    {
        var admitted = _imageDecodeSlot.Run( stop, ( ) => ImageImporter.Admit( png, stop ) );
        if ( admitted.Asset is not { } image || admitted.Png is not { } bytes )
        {
            return new OperationFailure( admitted.Failure ?? new FixedWorkerNotice( WorkerNoticeId.CapturedImageInsertFailed ) );
        }

        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = image.Id,
            Style = style,
            Placement = new( new( region.Left, region.Top ), 0 ),
            Size = new( region.Width, region.Height )
        };

        return new PastedShapes( scene, [shape], [new( image, bytes )], image.Id.Sha256Hex, "Capture region", ObjectPlacement.Exact, PasteOrigin.Capture );
    }

    /// <summary>
    /// A window relative to the output, in the coordinates of the viewport that shows the whole output: the same where the overlay has the
    /// output's logical size, scaled on each axis where it does not.
    /// </summary>
    internal static Rect2 InViewport( Rect2 window, CaptureGeometry output, Size2 viewport )
    {
        var across = output.LogicalWidth > 0 ? viewport.Width / output.LogicalWidth : 1;
        var down = output.LogicalHeight > 0 ? viewport.Height / output.LogicalHeight : 1;

        return new( window.Left * across, window.Top * down, window.Right * across, window.Bottom * down );
    }

    /// <summary>The frozen desktop the picker showed, if it is still the one held.</summary>
    private FrozenDesktop? HeldFrozen( AssetId asset ) => _frozenAsset is { } frozen && frozen.Id == asset ? frozen : null;

    /// <summary>
    /// A region of the frozen desktop, given in its own coordinates, which span the overlay's <paramref name="viewport"/>, at the raster's own
    /// scale: the frozen desktop covers the whole output the overlay covers.
    /// </summary>
    private static RasterPixels? Crop( FrozenDesktop frozen, Size2 viewport, Rect2 region, CancellationToken stop )
    {
        var within = Within( region, viewport );
        if ( within.Width < 1 || within.Height < 1 || frozen.Pixels( stop ) is not { } pixels )
        {
            return null;
        }

        var desktop = new CaptureGeometry( null, 0, 0, ( int ) MathF.Round( viewport.Width ), ( int ) MathF.Round( viewport.Height ), pixels.Width,
            pixels.Height );

        return CapturePixels.Crop( pixels, desktop, within );
    }

    /// <summary>The region cut to the desktop, so a drag that ran past an edge under zoom keeps only desktop.</summary>
    private static Rect2 Within( Rect2 region, Size2 viewport ) => region.Intersect( new( 0, 0, viewport.Width, viewport.Height ) ) ?? new( 0, 0, 0, 0 );
}
