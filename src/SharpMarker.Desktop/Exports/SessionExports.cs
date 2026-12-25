using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;

namespace SharpMarker.Desktop;

internal sealed partial class SessionExports
{
    private readonly PreviewSession _session;

    private readonly PreviewExportService _service;

    private readonly IPreviewShapeClipboard _transport;

    private readonly TimeProvider _time;

    internal SessionExports( PreviewSession session, PreviewExportService service, IPreviewShapeClipboard transport, TimeProvider time )
    {
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( service );
        ArgumentNullException.ThrowIfNull( transport );
        ArgumentNullException.ThrowIfNull( time );

        _session = session;
        _service = service;
        _transport = transport;
        _time = time;
    }

    internal PreviewExportService Service => _service;

    internal Func<(Viewport Viewport, float Scale)>? ExportGeometryRequested { get; set; }

    /// <summary>Snapshot all live owner state before starting any worker or native delivery.</summary>
    internal Task RunCanvasEffect( OperationRequest request )
    {
        _session.CheckOwner( );
        var controller = _session.Controller;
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
            var config = _session.Controller.State.Config.Capture;
            var name = PreviewExportService.Name( controller.State.Session, controller.State.Session.Document.ActiveScene );

            return _session.RunOperation( delivery, async stop =>
            {
                var png = await Task
                    .Run( ( ) => ExportPixels.Crop( delivery.Png, delivery.Crop ), stop )
                    .ConfigureAwait( false );

                return await _service
                    .DeliverAsync( png, PreviewExportService.Sink( delivery ), config, name, stop, delivery.ScreenshotDrawings )
                    .ConfigureAwait( false );
            } );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( ReferenceEquals( controller, _session.Controller ) )
            {
                using var failure = request.Fail( error.Message );
                _session.Handle( new Completed( _session.Now, request.Operation, failure ) );
            }

            return Task.CompletedTask;
        }
    }

    private Task StartCanvasPreparation( OperationRequest request, Session snapshot, SceneId scene, bool annotated, bool preview )
    {
        var controller = _session.Controller;
        var (viewport, scale) = ExportGeometryRequested?.Invoke( ) ?? (_session.Controller.State.Viewport, _session.Scale);
        if ( !ReferenceEquals( controller, _session.Controller ) )
        {
            return Task.CompletedTask;
        }

        var config = _session.Controller.State.Config.Capture;
        var colors = _session.Controller.ExportColors;
        var antialiasing = _session.Controller.Antialiasing;
        var name = PreviewExportService.Name( snapshot, scene );
        var fresh = annotated && snapshot.Document.BackdropOf( snapshot.Document.Active ).IsLive && viewport is { Zoom: <= 1, Frozen: null };
        var target = fresh ? _session.ReadCaptureTarget( ) : null;
        if ( _session.IsDisposed || !ReferenceEquals( controller, _session.Controller ) )
        {
            return Task.CompletedTask;
        }

        var assets = _session.CaptureDesktopAssets( snapshot );

        return _session.RunRetainedCapture( request, assets, async stop =>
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

            var prepared = await _service.PrepareAsync( snapshot, scene, viewport, scale, annotated, antialiasing, colors, stop,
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

                return await _service
                    .DeliverAsync( image.Png.ToArray( ), PreviewExportService.Sink( export ), config, name, stop )
                    .ConfigureAwait( false );
            }

            void ReportPreparation( WorkerNotice? failure )
            {
                if ( fresh && _session.IsOperationCurrent( controller, request.Operation, stop ) )
                {
                    ReportExportCapture( failure );
                }
            }
        }, suppress: fresh, authorize: fresh );
    }

    private ExportDesktop PrepareExportDesktop( PreviewCaptureTarget? target, Viewport viewport, CancellationToken stop )
    {
        if ( _session.ScreenCapture is not { } capture || target is null )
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
        _session.SetCapturePermissionDenied( failure is PreviewCaptureNotice { Reason: PreviewCaptureFailure.PermissionDenied } );
        _session.TellHostNotice( failure?.Format( _session.Controller.UiText ) ?? "" );
    }

    private sealed record ExportDesktop( IPreviewDesktopCapture? Desktop, WorkerNotice? Failure );
}
