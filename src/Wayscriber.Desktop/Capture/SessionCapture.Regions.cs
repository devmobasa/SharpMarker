using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction;
using Wayscriber.Rendering;
using Wayscriber.Services.Capture;
using Wayscriber.Services.Images;
using ImageFormats = Wayscriber.Services.TokenNames;

namespace Wayscriber.Desktop;

internal sealed partial class SessionCapture
{
    internal Task WindowWork { get; private set; } = Task.CompletedTask;

    internal PreviewCaptureAssets CaptureDesktopAssets( Session snapshot ) => _frozen.CaptureAssets( _session.CaptureAssets( snapshot ) );

    internal void ExecuteRegionEffect( OperationRequest request ) => CaptureWork = RunRegionEffect( request );

    internal void ExecuteWindowsEffect( ListWindows request ) => WindowWork = ListPickerWindowsAsync( request );

    internal async Task RunRetainedCapture( OperationRequest request, PreviewCaptureAssets assets,
        Func<CancellationToken, Task<OperationCompletion>> worker, bool suppress = false, bool authorize = false )
    {
        using ( assets )
        {
            if ( authorize )
            {
                await RunAuthorizedCapture( request, worker, suppress );
            }
            else
            {
                await _session.RunOperation( request, worker, suppress );
            }
        }
    }

    internal Task RunRegionEffect( OperationRequest request )
    {
        _session.CheckOwner( );
        if ( request is PrepareReviewCuts cuts )
        {
            return _session.RunOperation( cuts, stop => Task.Run<OperationCompletion>(
                ( ) => OperationCompletion.Of( ReviewCutPreparation.Prepare( cuts, stop ) ), stop ) );
        }

        var style = _session.Snapshot.Tools.StyleFor( Tool.Image );
        if ( request is InsertReviewedRegion reviewed )
        {
            return _session.RunOperation( reviewed, stop => Task.Run<OperationCompletion>(
                ( ) => CapturedObject( ExportPixels.Crop( reviewed.Png, reviewed.Crop ), reviewed.Scene, reviewed.Bounds, style, stop ), stop ) );
        }

        if ( request is PrepareRegionReview review )
        {
            return PrepareRegionAsync( review );
        }

        var capture = ( CaptureRegionObject ) request;
        var assets = CaptureDesktopAssets( _session.Snapshot );
        var geometry = Display.FrozenDisplayGeometry( capture.Frozen );

        return RunRetainedCapture( request, assets, stop => Display.WithRegionGeometry( request, geometry, stop, ( ) => Task.Run<OperationCompletion>( ( ) =>
        {
            var pixels = CropFrozenRegion( assets, capture.Frozen, capture.Viewport.Size, capture.Region, stop );
            var png = pixels is { } raw ? CapturePixels.Png( raw ) : null;
            if ( png is null )
            {
                return capture.Fail( WorkerNoticeId.FrozenScreenCropFailed );
            }

            var bounds = WithinDesktop( capture.Region, capture.Viewport.Size )
                .Translate( capture.Viewport.TopLeft );

            return CapturedObject( png, capture.Scene, bounds, style, stop );
        }, stop ) ) );
    }

    private Task PrepareRegionAsync( PrepareRegionReview request )
    {
        var assets = CaptureDesktopAssets( request.Snapshot );
        var antialiasing = _session.Controller.Antialiasing;
        var colors = _session.Controller.ExportColors.OverScreen( request.Viewport );
        var geometry = Display.FrozenDisplayGeometry( request.Frozen );

        return RunRetainedCapture( request, assets, stop => Display.WithRegionGeometry( request, geometry, stop, ( ) => Task.Run<OperationCompletion>( ( ) =>
        {
            if ( assets.Pixels( request.Frozen, stop ) is not { } desktop )
            {
                return request.Fail( WorkerNoticeId.FrozenScreenMissing );
            }

            return OperationCompletion.Of( RegionReviewPreparation.Prepare( desktop, request.Snapshot, request.Viewport, request.Region,
                id => assets.Read( id, stop ), request.IncludeDrawings, stop, antialiasing, colors, hasFrozenAsset: id => id == request.Frozen ) );
        }, stop ) ) );
    }

    private Task CaptureFrozenRegionAsync( CaptureScreen request, Rect2 region, AssetId frozen )
    {
        var snapshot = _session.Controller.State.Session;
        var assets = CaptureDesktopAssets( snapshot );
        var config = _session.Controller.State.Config.Capture;
        var displayCapture = Display.DisplayCapture is not null;
        if ( displayCapture )
        {
            config = config with { Format = ImageFormats.Png };
        }

        var geometry = Display.FrozenDisplayGeometry( frozen );
        var viewport = _session.Controller.State.Viewport with { Frozen = new( frozen, true ) };
        var antialiasing = _session.Controller.Antialiasing;
        var colors = _session.Controller.ExportColors.OverScreen( viewport );
        var name = PreviewExportService.Name( snapshot, snapshot.Document.ActiveScene );

        return RunRetainedCapture( request, assets, async stop =>
        {
            if ( !Display.RegionGeometryValid( geometry ) )
            {
                return request.Fail( WorkerNoticeId.CaptureDisplayChanged );
            }

            var bytes = await Task.Run( ( ) => EncodeRegion( assets, frozen, viewport, region, snapshot, config, antialiasing, colors, stop ), stop );
            stop.ThrowIfCancellationRequested( );
            if ( bytes is null )
            {
                return request.Fail( WorkerNoticeId.FrozenScreenCropFailed );
            }

            if ( !Display.RegionGeometryValid( geometry ) )
            {
                return request.Fail( WorkerNoticeId.CaptureDisplayChanged );
            }

            if ( displayCapture )
            {
                return await _exports.DeliverCaptureAsync( bytes, bytes, request.Sink, config, name, stop, config.IncludeDrawings );
            }

            return ScreenCapture is { } service
                ? await service.DeliverAsync( bytes, request.Sink, config, name, stop, config.IncludeDrawings )
                : request.Fail( WorkerNoticeId.FrozenScreenCropFailed );
        } );
    }

    private static byte[]? EncodeRegion( PreviewCaptureAssets assets, AssetId frozen, Viewport viewport, Rect2 region, Session snapshot,
        CaptureConfig config, bool antialiasing, InkColors colors, CancellationToken stop )
    {
        if ( config.IncludeDrawings && assets.Pixels( frozen, stop ) is { } desktop )
        {
            var image = RegionReviewPreparation.Prepare( desktop, snapshot, viewport, region, id => assets.Read( id, stop ), true,
                stop, antialiasing, colors, hasFrozenAsset: id => id == frozen );

            return image.Region?.Drawings is { } drawings ? CapturePixels.Encode( drawings.Png.ToArray( ), config.Format ) : null;
        }

        var pixels = CropFrozenRegion( assets, frozen, viewport.Size, region, stop );

        return pixels is { } raw ? CapturePixels.Encode( raw, config.Format ) : null;
    }

    private OperationCompletion<ShapeClipboardResult> CapturedObject( byte[] png, SceneId scene, Rect2 bounds, Style style, CancellationToken stop )
    {
        var admitted = _session.ImageCodec.Run( stop, ( ) => ImageImporter.Admit( png, stop ) );
        if ( admitted.Asset is not { } asset || admitted.Png is not { } bytes )
        {
            return new OperationFailure( admitted.Failure ?? new FixedWorkerNotice( WorkerNoticeId.CapturedImageInsertFailed ) );
        }

        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Placement = new( new( bounds.Left, bounds.Top ), 0 ),
            Size = new( bounds.Width, bounds.Height ),
            Style = style
        };

        return new PastedShapes( scene, [shape], [new( asset, bytes )], asset.Id.Sha256Hex, "Capture region", ObjectPlacement.Exact, PasteOrigin.Capture );
    }

    private static RasterPixels? CropFrozenRegion( PreviewCaptureAssets assets, AssetId frozen, Size2 size, Rect2 region, CancellationToken stop )
    {
        if ( assets.Pixels( frozen, stop ) is not { } pixels || WithinDesktop( region, size ) is not { Width: >= 1, Height: >= 1 } within )
        {
            return null;
        }

        return ScreenTextService.PixelRegion( within, size, pixels.Width, pixels.Height ) is { } crop
            ? CapturePixels.Crop( pixels, crop )
            : null;
    }

    private static Rect2 WithinDesktop( Rect2 region, Size2 size ) => region.Intersect( new( 0, 0, size.Width, size.Height ) ) ?? new( 0, 0, 0, 0 );

    internal async Task ListPickerWindowsAsync( ListWindows request )
    {
        var controller = _session.Controller;
        var service = ScreenCapture;
        var target = ReadCaptureTarget( );
        var viewport = controller.State.Viewport.Size;
        if ( service is null || target is null || _session.IsDisposed || !ReferenceEquals( controller, _session.Controller ) )
        {
            return;
        }

        try
        {
            var desktop = await Task.Run( service.ReadDesktop, _session.Links.Lifetime );
            if ( !_session.IsDisposed && ReferenceEquals( controller, _session.Controller ) && desktop is not null &&
                 PreviewCaptureLayout.Selected( desktop.Displays, target, viewport ) is { } display )
            {
                _session.Apply( controller.ShowPickerWindows( request.Picker, PreviewCaptureLayout.PickerWindows( desktop, display, viewport ) ) );
                _session.NotifyOperationChanged( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            _session.Links.Failures.Report( PreviewFailureNames.WindowList, error );
        }
    }
}
