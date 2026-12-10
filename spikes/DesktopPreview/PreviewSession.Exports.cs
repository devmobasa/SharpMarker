using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal readonly PreviewExportService Exports;

    internal Func<(Viewport Viewport, float Scale)>? ExportGeometryRequested { get; set; }

    /// <summary>Snapshot all live owner state before starting any worker or native delivery.</summary>
    internal Task RunCanvasEffect( OperationRequest request )
    {
        CheckOwner( );
        var controller = Controller;
        try
        {
            if ( request is ExportCanvas export )
            {
                return StartCanvasPreparation( export, export.Snapshot, export.Scene, export.Annotated, preview: false );
            }

            if ( request is StartReviewPreparation review )
            {
                return StartCanvasPreparation( review, review.Snapshot, review.Snapshot.Document.ActiveScene, review.Annotated, preview: true );
            }

            var delivery = ( DeliverReview ) request;
            var config = Controller.State.Config.Capture;
            var name = PreviewExportService.Name( controller.State.Session, controller.State.Session.Document.ActiveScene );

            return RunOperation( delivery, async stop =>
            {
                var png = await Task
                    .Run( ( ) => ExportPixels.Crop( delivery.Png, delivery.Crop ), stop )
                    .ConfigureAwait( false );

                return await Exports
                    .DeliverAsync( png, PreviewExportService.Sink( delivery ), config, name, stop, delivery.ScreenshotDrawings )
                    .ConfigureAwait( false );
            } );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( ReferenceEquals( controller, Controller ) )
            {
                using var failure = request.Fail( error.Message );
                Handle( new Completed( Now, request.Operation, failure ) );
            }

            return Task.CompletedTask;
        }
    }

    private Task StartCanvasPreparation( OperationRequest request, Session snapshot, SceneId scene, bool annotated, bool preview )
    {
        var controller = Controller;
        var (viewport, scale) = ExportGeometryRequested?.Invoke( ) ?? (Controller.State.Viewport, Scale);
        if ( !ReferenceEquals( controller, Controller ) )
        {
            return Task.CompletedTask;
        }

        var config = Controller.State.Config.Capture;
        var colors = Controller.ExportColors;
        var antialiasing = Controller.Antialiasing;
        var name = PreviewExportService.Name( snapshot, scene );
        var fresh = annotated && snapshot.Document.BackdropOf( snapshot.Document.Active ).IsLive && viewport is { Zoom: <= 1, Frozen: null };
        var target = fresh ? ReadCaptureTarget( ) : null;
        if ( _disposed || !ReferenceEquals( controller, Controller ) )
        {
            return Task.CompletedTask;
        }

        var assets = CaptureDesktopAssets( snapshot );

        return RunRetainedCapture( request, assets, async stop =>
        {
            IPreviewDesktopCapture? direct = null;
            if ( fresh )
            {
                var desktop = PrepareExportDesktop( target, viewport, stop );
                if ( desktop.Failure is { } failure )
                {
                    return request.Fail( failure );
                }

                direct = desktop.Desktop;
            }

            var prepared = await Exports.PrepareAsync( snapshot, scene, viewport, scale, annotated, antialiasing, colors, stop,
                id => assets.Read( id, stop ), direct?.Geometry, direct, preview );
            var completion = prepared switch
            {
                ReviewImage image => FinishImage( image ),
                ExportPreparationFailure failure => Task.FromResult( FailPreparation( failure.Notice ) ),
                null => Task.FromResult( FailPreparation( new FixedWorkerNotice( WorkerNoticeId.PngExportFailed ) ) )
            };

            return await completion
                .ConfigureAwait( false );

            OperationCompletion FailPreparation( WorkerNotice failure )
            {
                ReportPreparation( failure );

                return request.Fail( failure );
            }

            async Task<OperationCompletion> FinishImage( ReviewImage image )
            {
                ReportPreparation( null );

                if ( request is not ExportCanvas export )
                {
                    return OperationCompletion.Of( image );
                }

                return await Exports
                    .DeliverAsync( image.Png.ToArray( ), PreviewExportService.Sink( export ), config, name, stop )
                    .ConfigureAwait( false );
            }

            void ReportPreparation( WorkerNotice? failure )
            {
                if ( fresh && IsOperationCurrent( controller, request.Operation, stop ) )
                {
                    ReportExportCapture( failure );
                }
            }
        }, suppress: fresh, authorize: fresh );
    }

    private ExportDesktop PrepareExportDesktop( PreviewCaptureTarget? target, Viewport viewport, CancellationToken stop )
    {
        if ( ScreenCapture is not { } capture || target is null )
        {
            return new( null, PreviewCaptureNotice.Unavailable );
        }

        var granted = capture.HasAccess;
        stop.ThrowIfCancellationRequested( );
        if ( !granted )
        {
            var notice = new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied );
            ReportExportCapture( notice );

            return new( null, notice );
        }

        var desktop = capture.CreateDesktop( target, viewport.Size, capture.ReadDesktop( ) );
        stop.ThrowIfCancellationRequested( );

        return desktop is null ? new( null, new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) ) : new( desktop, null );
    }

    private void ReportExportCapture( WorkerNotice? failure )
    {
        CapturePermissionDenied = failure is PreviewCaptureNotice { Reason: PreviewCaptureFailure.PermissionDenied };
        TellHostNotice( failure?.Format( Controller.UiText ) ?? "" );
    }

    private sealed record ExportDesktop( IPreviewDesktopCapture? Desktop, WorkerNotice? Failure );
}
