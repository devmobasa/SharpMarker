using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services;
using SharpMarker.Services.Capture;
using InteractionTokens = global::SharpMarker.Interaction.Names;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

/// <summary>Starts the overlay’s screenshot delivery through its existing acquisition and worker paths.</summary>
internal sealed partial class ScreenCaptures( OwnerContext context, CaptureCoordinator coordinator, SessionPersistence persistence,
    Func<Func<CancellationToken, Task<CaptureReportDetails>>>? prepareProblemReport = null )
{
    internal void Capture( CaptureScreen request )
    {
        if ( request.ProblemReport )
        {
            ReportProblem( request );

            return;
        }

        var config = context.Host.Config.Capture;
        var name = coordinator.ShownName( );
        if ( config.Format is not (ServicesTokens.TokenNames.Png or ServicesTokens.TokenNames.Jpg or ServicesTokens.TokenNames.Jpeg) )
        {
            context.Completions.Post( new ServiceCompleted( request.Operation, request.Fail( WorkerNoticeId.ScreenshotFormatUnsupported ) ) );

            return;
        }

        context.Logger.LogDebug( "Capture {Operation} requested for {Area}.", request.Operation.Value, request.Area );
        if ( request is { Region: { } region, Frozen: { } frozen } )
        {
            coordinator.CaptureFrozenRegion( request, region, frozen );

            return;
        }

        var overlay = context.Host.Overlay!;
        var geometry = overlay.CaptureGeometry;
        var others = request.Area == InteractionTokens.TokenNames.Monitors ? overlay.OtherMonitorGeometries : overlay.OtherCaptureOutputs;
        var views = overlay.OtherMonitorViews;
        var snapshot = context.Controller.State.Session;
        var annotate = config.IncludeDrawings && AnnotatedDesktopCapture.HasContent( snapshot );

        // A capture that may read other monitors keeps the overlay hidden on all of them until every read is in, then draws on each.
        var acrossMonitors = annotate && IsAcrossMonitors( request, overlay.MonitorCount );
        var owned = annotate ? persistence.RetainSnapshot( snapshot ) : null;
        var viewport = context.Controller.State.Viewport;
        var frozenAsset = coordinator.FrozenAsset;
        var pending = persistence.PendingAssets;
        var antialiasing = context.Controller.Antialiasing;
        var colors = context.Controller.ExportColors;

        // An interactive portal crop has no coordinates for placing drawings. Keep the raw fallback opt-in explicit.
        var deliveryConfig = annotate ? config with { AllowPortalFallback = false } : config;
        var direct = coordinator.DirectCapture( );
        coordinator.BeginAcquisition( request, async stop =>
        {
            IDesktopCapture capture = owned is null
                ? direct
                : new AnnotatedDesktopCapture( direct, snapshot, viewport, geometry, SnapshotAssets.Reader( owned, frozenAsset, pending, stop ), antialiasing,
                    colors, acrossMonitors ? null : coordinator.Acquisition( request.Operation ), views );

            var delivery = new CaptureDeliveryService( context.Logger, context.Host.Clipboard, new CaptureService( direct: capture ),
                exitAfterCapture: context.Launch.ExitAfterCapture, recents: context.Captures, time: context.Time );
            var result = await delivery
                .RunAsync( geometry, request.Area, request.Sink, deliveryConfig, name, stop,
                    annotate && !acrossMonitors ? null : coordinator.Acquisition( request.Operation ), others, drawings: annotate )
                .ConfigureAwait( false );

            context.Logger.LogDebug( "Capture {Operation} completed: {Success}, {Message}.", request.Operation.Value, result.Success,
                result.Feedback.Diagnostic );
            WorkerNotice feedback = result.Feedback;
            if ( !result.Success && annotate )
            {
                feedback = new CaptureNeedsDirectNotice( feedback );
            }

            return result.Success ? new OperationMessage( feedback, result.Exit, result.SavedPath ) : new OperationFailure( feedback );
        }, owned );
    }

    /// <summary>
    /// Across several monitors, a capture of anything but the toolbar's whole monitor, such as a window spanning two monitors or a picture
    /// of all of them, may read the other monitors too.
    /// </summary>
    private static bool IsAcrossMonitors( CaptureScreen request, int monitorCount ) => monitorCount > 1 && request.Area != LocalNames.Full;
}

file static class LocalNames
{
    internal const string Full = "full";
}
