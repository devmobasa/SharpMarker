using System.Diagnostics;
using FractionalScale;
using global::Wayland;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Rendering;
using Viewporter;

namespace SharpMarker.Platform.Wayland;

/// <summary>One display owner: dispatch protocol input, then worker completions, model ticks and the newest paced frame.</summary>
public sealed partial class WaylandOverlayRuntime : IDisposable, ICaptureOwner, IMonitorSpanOwner
{
#if WAYSCRIBER_DIAGNOSTICS
    private readonly CadenceTrace? _cadence = CadenceTrace.Create( );
#endif

    [Conditional( EnvironmentNames.WAYSCRIBERDIAGNOSTICS )]
    private void TracePhase( string phase, float x = float.NaN, float y = float.NaN )
    {
#if WAYSCRIBER_DIAGNOSTICS
        _cadence?.Record( phase, Toolbar.Surface.Frames.IsAwaitingFrameCallback, Toolbar.Dirty, x, y );
#endif
    }

    /// <summary>The timeout of the last poll, in milliseconds; zero means the loop did not wait.</summary>
    internal int LastPollMilliseconds { get; private set; }

    /// <summary>Whether the opt-in cadence measurement records, so measurement-only feedback is requested.</summary>
    private bool Tracing
    {
        get
        {
#if WAYSCRIBER_DIAGNOSTICS
            return _cadence is not null;
#else
            return false;
#endif
        }
    }

    /// <summary>Whether a frozen background's pixels are still being decoded, so a frame cannot show them yet.</summary>
    private readonly Func<AssetId, bool>? _backgroundPending;

    /// <summary>One step of an acquisition for the capture measurement, on the presentation clock when the compositor names one.</summary>
    [Conditional( EnvironmentNames.WAYSCRIBERDIAGNOSTICS )]
    private void TraceCapture( string phase, OperationId operation, long presented = 0 )
    {
#if WAYSCRIBER_DIAGNOSTICS
        _cadence?.RecordCapture( phase, operation.Value, presented, _connection.PresentationClock );
#endif
    }

    /// <summary>
    /// Painting is wanted and allowed: something changed, the surface can present a frame, and no transparent capture frame is being held.
    /// The owner loop polls without waiting only when this holds, so a held capture frame lets it sleep instead of spinning.
    /// </summary>
    private bool CanPaint => Toolbar.Dirty && Toolbar.Surface.CanPresent && !ExitRequested && !_capture.HoldsFrames && !AwaitingUnconfirmedCapture;

    /// <summary>
    /// Before the overlay first shows a frame that <see cref="BeforeShown"/> may freeze, a capture whose transparent frame went unconfirmed
    /// still owns the suppression until its cancellation, posted to the owner, is handled. Painting waits for that, a turn at most, so a
    /// freeze the next frame starts again is not refused by the capture that is ending.
    /// </summary>
    private bool AwaitingUnconfirmedCapture => _beforeShown is not null && _capture.Unconfirmed;

    private readonly WaylandConnection _connection;

    private readonly WaylandShellProtocol? _protocol;

    private readonly bool _gnome;

    private readonly SeatInput _seat;

    private readonly InteractionController _controller;

    private readonly Action<Effect> _effects;

    private readonly TimeProvider _time;

    private readonly ILogger _logger;

    private readonly WaylandRuntimeOptions _options;

    private readonly Queue<long> _failures = new( );

    /// <summary>The monitors the showing covers, with the host that shows the toolbar; Single mode has only that one.</summary>
    private readonly MonitorSpan _monitors;

    /// <summary>Paints and submits the toolbar's monitor.</summary>
    private readonly HostPresenter _toolbarPresenter;

    /// <summary>Paints and submits every other monitor.</summary>
    private readonly HostPresenter _mirrorPresenter;

    private bool _disposed;

    private bool _activated;

    public OverlayExitReason ExitReason { get; private set; }

    public bool ExitRequested => ExitReason != OverlayExitReason.None;

    public bool Failed => ExitRequested && !IsOrdinaryEnding( ExitReason );

    public bool HasActivated => _activated || !_controller.QuestionChipOnly && Toolbar.Mapped && Toolbar.Surface.AcceptsInput;

    public WaylandOverlayRuntime( InteractionController controller, Action<Effect> effects, Func<AssetId, ReadOnlyMemory<byte>?> assets, TimeProvider time,
        ILogger logger, WaylandRuntimeOptions? options = null, string? outputName = null, string? displayName = null, string? activationToken = null,
        bool outputRequired = false, Func<AssetId, RasterPixels?>? decodedAssets = null, Func<AssetId, bool>? backgroundPending = null,
        Action<AssetId>? pixelsConsumed = null, Action<AssetId>? decodeAgain = null )
    {
        _controller = controller;
        _effects = effects;
        _backgroundPending = backgroundPending;
        _time = time;
        _logger = logger;
        _options = options ?? new( );

        void ReportShapeFailure( ShapeId id, Exception error )
        {
            _logger.LogWarning( error, "Quarantined a shape or preview that could not be painted." );
            _controller.ReportPlatformNotice( PlatformNoticeId.PaintFailed );
        }

        // Decoded pixels are released once a composer takes them, so another monitor's composer that misses them asks for a new decode.
        RasterPixels? MirrorPixels( AssetId asset )
        {
            var pixels = decodedAssets!( asset );
            if ( pixels is null )
            {
                decodeAgain?.Invoke( asset );
            }

            return pixels;
        }

        FrameComposer NewComposer( bool first, RenderBudgets budgets ) => FrameComposer.ForController( controller, assets,
            decodedAssets: first || decodedAssets is null ? decodedAssets : MirrorPixels, backgroundPending: backgroundPending,
            pixelsConsumed: pixelsConsumed, onShapeFailure: ReportShapeFailure, budgets: budgets,
            thumbnailFrame: page => _monitors.ThumbnailFrame( page ),
            onPreviewFailure: ( id, error ) =>
            {
                Perform( _controller.Router.CancelCapture( "Preview could not be painted" ) );
                ReportShapeFailure( id, error );
            } );

        if ( !WaylandConnection.TryCreate( logger, displayName, out var connection, out var error ) )
        {
            throw new InvalidOperationException( error );
        }

        _connection = connection!;
        _capture = new( _connection, time, logger, _options.CaptureBackend, this );
        FrameComposer? composer = null;
        OverlayHost? toolbar = null;
        try
        {
            if ( !_connection.Initialize( _options.Tablet, _options.FingerDrawing ) )
            {
                throw new InvalidOperationException( "The compositor lacks required overlay globals." );
            }

            var outputs = _connection.Outputs.ToArray( );
            var target = outputName is null
                ? outputs.Length == 1 ? outputs[0] : null
                : outputs.FirstOrDefault( output => output.Committed?.Name == outputName );

            if ( outputRequired && outputName is not null && target is null )
            {
                throw new InvalidOperationException( "The active output could not be identified." );
            }

            var environment = WaylandSessionEnvironment.CaptureCurrent( );
            _protocol = WaylandShellProtocolSelector.Select( _connection.Capabilities, environment.ShellPreference );
            RequireLayerShellForQuestionChip( );

            _gnome = environment.IsGnomeDesktop;
            if ( _options.Fractional && _connection is { FractionalScales: null } or { Viewporter: null } )
            {
                _options = _options with { Fractional = false };
                _logger.LogInformation( "Fractional scaling unavailable; using integer buffers." );
            }

            _monitors = new( _connection, controller, _options, _protocol == WaylandShellProtocol.LayerShell, time, logger, this );
            var across = _monitors.Arrange( outputs );
            target = _monitors.ToolbarOutput( across, target );

            // Every monitor's composer gets an equal share of one image budget, so several monitors keep no more decoded images than one.
            var budgets = new RenderBudgets( Images: new RenderBudgets( ).Images / Math.Max( 1, across?.Length ?? 1 ) );
            composer = NewComposer( true, budgets );

            var shell = CreateShell( activationToken );

            toolbar = new( new( _connection, target, shell, logger, time ), composer );
            toolbar.Surface.ConfigurePacing( _options.FrameCallbacks );
            _monitors.Open( toolbar );
            _seat = new( _connection, toolbar.Surface, Dispatch, controller.Router.ResolveKeyOwner, time, logger );
            _seat.DrawingKeyboard.ReclaimAllowed = CanReclaimDrawingKeyboard;
            if ( _options.Fractional )
            {
                toolbar.Fractional = _connection.FractionalScales!.GetFractionalScale( toolbar.Surface.Surface );
                toolbar.Fractional.Events = new FractionalScaleEvents( toolbar, RequestFrame );
                toolbar.ScaleViewport = _connection.Viewporter!.GetViewport( toolbar.Surface.Surface );
            }

            _toolbarPresenter = new ToolbarPresenter( this );
            _mirrorPresenter = new MirrorPresenter( this );
            _monitors.Start( _seat, ( ) => NewComposer( false, budgets ), across );
            RefreshOutputs( );
        }
        catch
        {
            if ( _monitors is not null )
            {
                foreach ( var mirror in _monitors.Mirrors )
                {
                    mirror.Surface.Dispose( );
                    mirror.Composer.Dispose( );
                }
            }

            _seat?.Dispose( );
            toolbar?.Surface.Dispose( );
            _connection.Dispose( );
            composer?.Dispose( );

            throw;
        }
    }

    /// <summary>A pending question shows only its chip, which must not take focus, and only layer-shell can promise that.</summary>
    private void RequireLayerShellForQuestionChip( )
    {
        if ( _controller.QuestionChipOnly && _protocol != WaylandShellProtocol.LayerShell )
        {
            throw new InvalidOperationException( "A pending question requires layer-shell to show without taking focus." );
        }
    }

    private void Dispatch( InputEvent input )
    {
        _seat?.DrawingKeyboard.OnInput( input );
#if WAYSCRIBER_DIAGNOSTICS
        var point = input is PointerMoved moved ? moved.Position : default;
        TracePhase( "input_start", input is PointerMoved ? point.X : float.NaN, input is PointerMoved ? point.Y : float.NaN );
#endif
        var outcome = _controller.Handle( input );
        Perform( outcome );
        SynchronizeText( );
        if ( outcome.RequestsFrame && input is not Tick || input is FocusChanged )
        {
            RequestFrame( );
        }

        TracePhase( LocalNames.InputEnd );
    }

    private sealed class TransportFailure( string message ) : IOException( message );

    private Action? _beforeShown;

    /// <summary>The overlay has committed a frame that shows it, not only transparent capture frames.</summary>
    private bool _seen;

    /// <summary>Owner-thread receipt of a submitted drawing frame, with painting time and the output's refresh rate.</summary>
    public Action<double, double>? FrameDrawn { get; set; }

    private void LogFrame( double elapsed, FrameResult result )
    {
#if WAYSCRIBER_DIAGNOSTICS
        if ( _cadence is not null )
        {
            return;
        }

#endif
        if ( !_logger.IsEnabled( LogLevel.Debug ) )
        {
            return;
        }

        var stamp = _time
            .GetUtcNow( )
            .ToString( LocalNames.HHMmSsFfffff, System.Globalization.CultureInfo.InvariantCulture );

        var documentPixels = result.DocumentRegions.Sum( box => ( double ) box.Width * box.Height );
        var exposurePixels = result.ExposureRegions.Sum( box => ( double ) box.Width * box.Height );
        var cost = elapsed.ToString( LocalNames.F4, System.Globalization.CultureInfo.InvariantCulture );
#if WAYSCRIBER_DIAGNOSTICS
        if ( result.ViewDiagnostics is { } view )
        {
            static string Metric( FormattableString value ) => FormattableString.Invariant( value );

            _logger.LogDebug( "{ViewMetrics}",
                Metric( $"[view-frame {stamp}] path={view.Path} ratio={view.Ratio:F6} damage_count={view.DamageCount} " ) +
                Metric( $"damage_area={view.DamageArea:F0} target_area={view.TargetArea:F0} clamped={view.Clamped} " ) +
                Metric( $"bands={view.Bands} format={view.PixelFormat} build_ms={view.BuildMs:F4} chrome_damage_ms={view.ChromeDamageMs:F4} " ) +
                Metric( $"document_composite_ms={view.DocumentCompositeMs:F4} chrome_paint_ms={view.ChromePaintMs:F4} total_ms={elapsed:F4} " ) +
                Metric( $"sharp_paint_ms={view.SharpPaintMs:F4} backdrop_ms={view.BackdropMs:F4} adaptive={view.AdaptiveSharp} " ) +
                Metric( $"sharp_estimate_ms={view.SharpEstimateMs:F4} backdrop_estimate_ms={view.BackdropEstimateMs:F4} " ) +
                Metric( $"transform_estimate_ms={view.TransformEstimateMs:F4} frozen={view.Frozen} transient={_controller.IsViewGestureActive}" ) );
        }

#endif
        _logger.LogDebug( "{FrameMetrics}",
            $"[baseline {stamp}] render_ms={cost} " +
            $"document_repaints={(result.DocumentRepainted ? 1 : 0)} exposure_refreshes={(result.ExposureRegions.IsEmpty ? 0 : 1)} " +
            $"adaptive_sharp={(result.AdaptiveSharp ? 1 : 0)} cached_view_resamples={(result.CachedViewResampled ? 1 : 0)} " +
            $"document_pixels={documentPixels:F0} exposure_pixels={exposurePixels:F0} " +
            $"transient={(_controller.IsViewGestureActive ? 1 : 0)} gen0={GC.CollectionCount( 0 )} gen2={GC.CollectionCount( 2 )}" );
    }

    /// <summary>
    /// Closes the overlay. Several steps call back into the application, so each runs on its own: one that throws is logged, and the rest
    /// still run, ending with the protocol release, the disconnection and the unmapping that keep the surface from staying on screen.
    /// </summary>
    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        Contain( _capture.Abandon );
        Contain( Toolbar.Surface.Frames.Abandon );
        Contain( _capture.AbandonRestoreWait );
#if WAYSCRIBER_DIAGNOSTICS
        Contain( ( ) => _cadence?.Dispose( ) );
#endif
        Contain( ( ) => _toolbarPresenter.Closed( Toolbar ) );
        Contain( ( ) => _capture.TryCancelPointerFreeRead( WorkerNoticeId.NativeCaptureOverlayClosed ) );
        Contain( _capture.DisposeDesktop );
        Contain( Toolbar.DestroyScaleObjects );
        foreach ( var mirror in _monitors.Mirrors )
        {
            Contain( mirror.Surface.Frames.Abandon );
            Contain( mirror.DestroyFeedbacks );
            Contain( mirror.DestroyScaleObjects );
            Contain( mirror.Surface.Dispose );
        }

        Contain( _seat.Dispose );
        Contain( Toolbar.Surface.Dispose );
        Disconnect( );
    }

    /// <summary>Revokes compositor access before unmapping shared bytes, even on a broken connection, then frees each host's composer.</summary>
    private void Disconnect( )
    {
        var hosts = _monitors.HostsWithChains.ToArray( );

        foreach ( var chain in hosts.SelectMany( host => host.Chains( ) ) )
        {
            Contain( chain.ReleaseProtocol );
        }

        Contain( _connection.Dispose );
        foreach ( var chain in hosts.SelectMany( host => host.Chains( ) ) )
        {
            Contain( chain.DisposeAfterDisconnect );
        }

        foreach ( var host in hosts )
        {
            Contain( host.Composer.Dispose );
        }
    }

    /// <summary>Runs one step of closing; a failure is logged, as the steps after it must still run.</summary>
    private void Contain( Action step )
    {
        try
        {
            step( );
        }
        catch ( Exception error ) when ( !ContainsOutOfMemory( error ) )
        {
            _logger.LogError( error, "A step of closing the overlay failed; the remaining steps still run." );
        }
    }

    private sealed class FrameEvents( WaylandOverlayRuntime owner, HostPresenter presenter, OverlayHost host, WlCallback callback, long token,
        OperationId? captureOperation, Action<bool>? restored, Action? shown, long commit ) : WlCallback.IEvents
    {
        public void OnDone( uint callbackData )
        {
            owner.TracePhase( "callback" );
            host.Surface.Frames.Release( callback );

            if ( captureOperation is { } operation )
            {
                owner.TraceCapture( LocalNames.HiddenCallback, operation );
                owner._capture.FrameCallback( operation );
            }

            owner._capture.DrawnWithoutPointer( commit );
            presenter.Complete( host, token );
            if ( restored is not null )
            {
                owner._capture.AcknowledgeRestore( restored );
            }

            if ( !owner._disposed && !owner.ExitRequested )
            {
                shown?.Invoke( );
            }
        }
    }
}

file static class LocalNames
{
    internal const string F4 = "F4";

    internal const string HHMmSsFfffff = "HH:mm:ss.ffffff";

    internal const string HiddenCallback = "hidden_callback";

    internal const string InputEnd = "input_end";
}