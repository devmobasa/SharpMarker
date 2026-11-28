using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.Services.Capture;
using InteractionTokens = global::SharpMarker.Interaction.Names;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

internal sealed partial class CaptureCoordinator
{
    private void Capture( CaptureScreen request )
    {
        var config = _host.Config.Capture;
        var name = ShownName( );
        if ( config.Format is not (ServicesTokens.TokenNames.Png or ServicesTokens.TokenNames.Jpg or ServicesTokens.TokenNames.Jpeg) )
        {
            _completions.Post( new ServiceCompleted( request.Operation, request.Fail( WorkerNoticeId.ScreenshotFormatUnsupported ) ) );

            return;
        }

        _logger.LogDebug( "Capture {Operation} requested for {Area}.", request.Operation.Value, request.Area );
        if ( request is { Region: { } region, Frozen: { } frozen } )
        {
            CaptureFrozenRegion( request, region, frozen );

            return;
        }

        var geometry = Overlay!.CaptureGeometry;
        var others = request.Area == InteractionTokens.TokenNames.Monitors ? Overlay.OtherMonitorGeometries : Overlay.OtherCaptureOutputs;
        var views = Overlay.OtherMonitorViews;
        var snapshot = _controller.State.Session;
        var annotate = config.IncludeDrawings && AnnotatedDesktopCapture.HasContent( snapshot );

        // A capture that may read other monitors keeps the overlay hidden on all of them until every read is in, then draws on each.
        var acrossMonitors = annotate && IsAcrossMonitors( request );
        var owned = annotate ? _persistence.RetainSnapshot( snapshot ) : null;
        var viewport = _controller.State.Viewport;
        var frozenAsset = _frozenAsset;
        var pending = _persistence.PendingAssets;
        var antialiasing = _controller.Antialiasing;
        var colors = _controller.ExportColors;

        // An interactive portal crop has no coordinates for placing drawings. Keep the raw fallback opt-in explicit.
        var deliveryConfig = annotate ? config with { AllowPortalFallback = false } : config;
        var direct = DirectCapture( );
        BeginAcquisition( request, async stop =>
        {
            IDesktopCapture capture = owned is null
                ? direct
                : new AnnotatedDesktopCapture( direct, snapshot, viewport, geometry, SnapshotAssets.Reader( owned, frozenAsset, pending, stop ), antialiasing,
                    colors, acrossMonitors ? null : Acquisition( request.Operation ), views );

            var delivery = new CaptureDeliveryService( _logger, Clipboard, new CaptureService( direct: capture ), exitAfterCapture: _launch.ExitAfterCapture );
            var result = await delivery
                .RunAsync( geometry, request.Area, request.Sink, deliveryConfig, name, stop,
                    annotate && !acrossMonitors ? null : Acquisition( request.Operation ), others )
                .ConfigureAwait( false );

            _logger.LogDebug( "Capture {Operation} completed: {Success}, {Message}.", request.Operation.Value, result.Success, result.Feedback.Diagnostic );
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
    private bool IsAcrossMonitors( CaptureScreen request ) => Overlay!.MonitorCount > 1 && request.Area != LocalNames.Full;

    /// <summary>How long the eyedropper's direct read may take before the fallback picks.</summary>
    private static readonly TimeSpan SampleBudget = TimeSpan.FromSeconds( 1 );

    /// <summary>The pick whose direct read is running, so cancelling it ends the read rather than leaving it to fall back later.</summary>
    private OperationId? _sampling;

    /// <summary>
    /// Picks the colour shown at the click, in the next frame. A direct capture reads the screen as composed, the overlay included, so
    /// nothing of the overlay hides or blinks; only the pointer hides for the read, because a software cursor would be read in its place.
    /// Without direct capture, the fallback below picks.
    /// </summary>
    private void Sample( SampleScreen request )
    {
        var overlay = Overlay!;
        if ( overlay.ShowsVisualTransition )
        {
            _controller.SettleVisualTransitions( );
            overlay.AfterNextShownFrame( ( ) => SampleAfterCleanFrame( request, overlay ) );

            return;
        }

        var geometry = overlay.CaptureGeometry;
        _sampling = request.Operation;
        var started = overlay.CaptureDesktopWithoutPointer( SampleBudget, captured =>
        {
            if ( _sampling == request.Operation )
            {
                _sampling = null;
            }

            if ( captured.Frame is not { } frame )
            {
                // A cancelled pick or a closing overlay ends its capture, and a pick retired meanwhile or an overlay replaced has nobody to
                // pick for: each completes as a cancelled worker does. Only a live pick on the same overlay falls back.
                if ( !captured.Ended && ReferenceEquals( Overlay, overlay ) && _controller.State.Operations.TrySlot( request.Operation, out _ ) )
                {
                    SampleWithoutDirectCapture( request );
                }
                else
                {
                    _completions.Post( new ServiceCompleted( request.Operation, OperationCompletion<Rgba>.Failed( WorkerNoticeId.OperationCanceled ) ) );
                }

                return;
            }

            using ( frame )
            {
                var x = Math.Clamp( ( int ) Math.Floor( request.Point.X * frame.Width / Math.Max( 1, geometry.LogicalWidth ) ), 0, frame.Width - 1 );
                var y = Math.Clamp( ( int ) Math.Floor( request.Point.Y * frame.Height / Math.Max( 1, geometry.LogicalHeight ) ), 0, frame.Height - 1 );
                _completions.Post( new ServiceCompleted( request.Operation, OperationCompletion.Of( frame.Sample( x, y ) ) ) );
            }
        } );

        if ( started )
        {
            _desktopCaptures++;

            return;
        }

        _sampling = null;
        SampleWithoutDirectCapture( request );
    }

    private void SampleAfterCleanFrame( SampleScreen request, WaylandOverlayRuntime overlay )
    {
        if ( ReferenceEquals( Overlay, overlay ) && _controller.State.Operations.TrySlot( request.Operation, out _ ) )
        {
            Sample( request );
        }
    }

    /// <summary>Ends the direct read of a pick that was cancelled, such as by Escape, so it neither falls back nor holds up the next capture.</summary>
    private void CancelSample( OperationId operation )
    {
        if ( _sampling == operation )
        {
            _sampling = null;
            Overlay?.CancelDesktopCapture( );
        }
    }

    /// <summary>
    /// The pick without direct capture. What the overlay draws at the click answers alone when it hides the desktop: a drawing, a board or a
    /// frozen desktop. Otherwise the portal's own picker chooses, where it is allowed.
    /// </summary>
    private void SampleWithoutDirectCapture( SampleScreen request )
    {
        var config = _host.Config.Capture;
        var shown = Overlay!.ShownPixel( request.Point );
        if ( shown is { A: 255 } opaque )
        {
            _completions.Post( new ServiceCompleted( request.Operation, OperationCompletion.Of( opaque ) ) );

            return;
        }

        BeginAcquisition( request, async stop =>
        {
            var color = await new ScreenColorService( _logger )
                .PickAsync( config.AllowPortalFallback, stop, Acquisition( request.Operation ) )
                .ConfigureAwait( false );

            return color is { } picked ? picked : new OperationFailure( WorkerNoticeId.ScreenColorUnavailable );
        } );
    }

    private OperationId? _acquisitionDialog;

    /// <summary>Acquires after the overlay's transparent frame; the operation table decides whether the request unmaps the overlay.</summary>
    internal void BeginAcquisition<T>( OperationRequest<T> request, Func<CancellationToken, Task<OperationCompletion<T>>> work, IDisposable? owned = null )
        where T : notnull => BeginAcquisition( request.Operation, work, owned, _controller.State.Operations.Unmaps( request.Operation, request.Choosing ) );

    internal void BeginAcquisition<T>( OperationId operation, Func<CancellationToken, Task<OperationCompletion<T>>> work, IDisposable? owned, bool interactive )
        where T : notnull
    {
        if ( Overlay is null )
        {
            _workers.Start( operation, work, owned );

            return;
        }

        if ( !Overlay!.SuppressForCapture( operation, barrier =>
            {
                if ( barrier == CaptureBarrier.Canceled )
                {
                    owned?.Dispose( );
                    _completions.Post( new ServiceCompleted( operation,
                        OperationCompletion<T>.Failed( WorkerNoticeId.AcquisitionCanceled ) ) );

                    return;
                }

                if ( interactive )
                {
                    _acquisitionDialog = operation;
                    Overlay.UnmapForDialog( );
                }

                // Presentation feedback shows the transparent frame on screen; a frame callback alone does not, so a read waits the settle first.
                _workers.Start( operation, barrier == CaptureBarrier.Presented || interactive ? work : Settled( work ), owned );
            } ) )
        {
            owned?.Dispose( );
            _completions.Post( new ServiceCompleted( operation, OperationCompletion<T>.Failed( WorkerNoticeId.AcquisitionStopping ) ) );
        }
    }

    /// <summary>
    /// How long an acquisition waits before reading when only a frame callback, not presentation feedback, confirmed the transparent frame:
    /// the compositor may not show it yet.
    /// </summary>
    internal static readonly TimeSpan FallbackSettle = TimeSpan.FromMilliseconds( 60 );

    private Func<CancellationToken, Task<OperationCompletion<T>>> Settled<T>( Func<CancellationToken, Task<OperationCompletion<T>>> work )
        where T : notnull => async stop =>
    {
        await Task
            .Delay( FallbackSettle, _time, stop )
            .ConfigureAwait( false );

        return await work( stop )
            .ConfigureAwait( false );
    };

    /// <summary>The boundaries an acquisition's worker reports to the owner: when it has the pixels, and when its dialog took over.</summary>
    internal AcquisitionLifecycle Acquisition( OperationId operation ) => new(
        stop => AcquisitionBoundary( operation, false, stop ), stop => AcquisitionBoundary( operation, true, stop ) );

    private async Task AcquisitionBoundary( OperationId operation, bool interactive, CancellationToken stop )
    {
        var boundary = new AcquisitionBoundary( operation, interactive );
        _completions.Post( boundary );
        await boundary
            .Acknowledged.Task.WaitAsync( stop )
            .ConfigureAwait( false );
    }

    private void HandleAcquisitionBoundary( AcquisitionBoundary boundary )
    {
        Overlay?.TraceAcquisition( LocalNames.PixelsAcquired, boundary.Operation );
        if ( !_controller.State.Operations.TrySlot( boundary.Operation, out var slot ) )
        {
            boundary.Acknowledged.TrySetCanceled( );

            return;
        }

        if ( boundary.Interactive )
        {
            _controller.State.Operations.WaitForChoice( boundary.Operation );
            _acquisitionDialog = boundary.Operation;
            Overlay?.UnmapForDialog( );
        }
        else
        {
            foreach ( var effect in _controller.Handle( new AcquisitionFinished( _time.GetTimestamp( ), boundary.Operation ) )
                         .Effects )
            {
                _host.Effects( effect );
            }

            if ( slot is OperationSlot.ZoomFreeze or OperationSlot.RedactionFreeze )
            {
                // ServiceCompleted installs the frozen pixels and restores the overlay in one owner turn.
                boundary.Acknowledged.TrySetResult( );

                return;
            }

            var acknowledged = boundary.TransferAcknowledgement( );
            CompleteAcquisition( boundary.Operation, canceled =>
            {
                if ( canceled )
                {
                    acknowledged.TrySetCanceled( );
                }
                else
                {
                    acknowledged.TrySetResult( );
                }
            } );

            return;
        }

        boundary.Acknowledged.TrySetResult( );
    }

    /// <summary>An acquisition's worker completed: its dialog gives the overlay back, which restores; with none showing, its worker goes on.</summary>
    internal void CompleteAcquisition( OperationId operation, Action<bool>? restored = null )
    {
        if ( _acquisitionDialog == operation )
        {
            _acquisitionDialog = null;
            Overlay?.RemapAfterDialog( );
        }

        if ( Overlay is { } overlay )
        {
            overlay.TraceAcquisition( LocalNames.ServiceCompleted, operation );
            overlay.CompleteCapture( operation, restored );
        }
        else
        {
            restored?.Invoke( false );
        }
    }
}

file static class LocalNames
{
    internal const string Full = "full";

    internal const string PixelsAcquired = "pixels_acquired";

    internal const string ServiceCompleted = "service_completed";
}
