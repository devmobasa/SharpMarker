using Microsoft.Extensions.Logging;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Services;
using Wayscriber.Services.Capture;
using InteractionTokens = global::Wayscriber.Interaction.Names;
using ServicesTokens = global::Wayscriber.Services;

namespace Wayscriber.App;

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
            context.Post( new ServiceCompleted( request.Operation, request.Fail( WorkerNoticeId.ScreenshotFormatUnsupported ) ) );

            return;
        }

        context.Logger.LogDebug( "Capture {Operation} requested for {Area}.", request.Operation.Value, request.Area );
        if ( request is { Region: { } region, Frozen: { } frozen } )
        {
            coordinator.CaptureFrozenRegion( request, region, frozen );

            return;
        }

        var overlay = coordinator.Overlay!;
        var geometry = overlay.CaptureGeometry;
        var others = request.Area == InteractionTokens.TokenNames.Monitors ? overlay.OtherMonitorGeometries : overlay.OtherCaptureOutputs;
        var views = overlay.OtherMonitorViews;
        var snapshot = context.Controller.State.Session;
        var annotate = config.IncludeDrawings && AnnotatedDesktopCapture.HasContent( snapshot );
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
            // With drawings, the overlay comes back as soon as every monitor is read, and they are drawn after that.
            var drawings = owned is null
                ? null
                : new AnnotatedDesktopCapture( snapshot, viewport, geometry, SnapshotAssets.Reader( owned, frozenAsset, pending, stop ), antialiasing,
                    colors, coordinator.Acquisition( request.Operation ), views );

            var delivery = new CaptureDeliveryService( context.Logger, context.Host.Clipboard,
                new CaptureService( direct: direct, drawings: drawings, time: context.Time ),
                exitAfterCapture: context.Launch.ExitAfterCapture, recents: context.Captures, time: context.Time );

            var result = await delivery
                .RunAsync( geometry, request.Area, request.Sink, deliveryConfig, name, stop,
                    annotate ? null : coordinator.Acquisition( request.Operation ), others, drawings: annotate )
                .ConfigureAwait( false );

            context.Logger.LogDebug( "Capture {Operation} completed: {Success}, {Message}.", request.Operation.Value, result.Success,
                result.Feedback.Diagnostic );

            return CaptureCompletion.Screenshot( result, annotate, config.AllowPortalFallback );
        }, owned );
    }
}
