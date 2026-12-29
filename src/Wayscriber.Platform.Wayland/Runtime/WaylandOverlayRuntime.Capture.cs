using System.Collections.Immutable;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Rendering;

namespace Wayscriber.Platform.Wayland;

public sealed partial class WaylandOverlayRuntime
{
    private readonly OverlayCapture _capture;

    /// <summary>An external application may outlive its launcher. Give it the keyboard until the next overlay press or showing.</summary>
    public void YieldKeyboardForWindow( ) => _monitors.YieldKeyboardForWindow( );

    public CaptureGeometry CaptureGeometry => OutputGeometry.Capture( Toolbar.Surface.CaptureOutput );

    public float RasterScale => (_options.Fractional ? Toolbar.FractionalUnits : checked(( uint ) Toolbar.Surface.Scale * 120)) / 120f;

    public ImmutableArray<CaptureGeometry> OtherCaptureOutputs =>
    [
        .. _connection
            .Outputs.Where( host => !ReferenceEquals( host.Committed, Toolbar.Surface.CaptureOutput ) )
            .Select( host => OutputGeometry.Capture( host.Committed ) )
    ];

    /// <summary>The last frame committed is clear everywhere, as a capture frame must be; true before any commit.</summary>
    internal bool CommittedClear( )
    {
        if ( Toolbar.Committed is not { } bitmap )
        {
            return true;
        }

        // Both 32-bit layouts the chain uses keep alpha in the fourth byte.
        var pixels = bitmap.GetPixelSpan( );
        for ( var offset = 3; offset < pixels.Length; offset += 4 )
        {
            if ( pixels[offset] != 0 )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// What the overlay shows at a point given in surface coordinates, with its alpha: drawings, a board or a frozen desktop, and the
    /// chrome above them. Null while a capture frame shows or before a frame of the current size is shown.
    /// </summary>
    public Rgba? ShownPixel( Point2 point )
    {
        if ( Toolbar.Shown is not { } shown || !ReferenceEquals( shown.Chain, Toolbar.Buffers ) )
        {
            return null;
        }

        var x = ( int ) MathF.Floor( point.X * shown.Scale );
        var y = ( int ) MathF.Floor( point.Y * shown.Scale );
        if ( x < 0 || y < 0 || x >= shown.Bitmap.Width || y >= shown.Bitmap.Height )
        {
            return null;
        }

        var color = shown.Bitmap.GetPixel( x, y );

        return new( color.Red, color.Green, color.Blue, color.Alpha );
    }

    /// <summary>
    /// Hides every monitor behind a transparent frame for <paramref name="operation"/>; <paramref name="begin"/> runs once every monitor
    /// shows it, or once the acquisition is canceled first. Returns false while another acquisition owns the overlay.
    /// </summary>
    public bool SuppressForCapture( OperationId operation, Action<CaptureBarrier> begin )
    {
        if ( !_capture.Suppress( operation, begin ) )
        {
            return false;
        }

        RequestFrame( );

        return true;
    }

    public void CancelCapture( OperationId operation ) => _capture.Cancel( operation );

    /// <summary>Forces direct capture for tests and owner checks: <c>ext</c>, <c>wlr</c>, or <c>portal</c> for none.</summary>
    public const string CaptureBackendVariable = DesktopCapture.ForceVariable;

    /// <summary>The direct capture protocols in the order they are tried; empty when the compositor offers none or the portal is forced.</summary>
    public IReadOnlyList<string> DesktopCaptureBackends => _capture.DesktopCaptureBackends;

    /// <summary>Whether passthrough can work: a layer surface stays mapped without the keyboard; a toplevel would close.</summary>
    public bool SupportsPassthrough => Toolbar.Surface.SupportsPassthrough;

    /// <summary>
    /// Captures the overlay's output, or the output named <paramref name="outputName"/>, in process, as the compositor shows it now, within
    /// <paramref name="budget"/>. <paramref name="done"/> runs on the owner thread once. Returns false, without calling it, while another
    /// capture runs.
    /// </summary>
    public bool CaptureDesktop( TimeSpan budget, Action<DesktopCaptureResult> done, string? outputName = null ) =>
        _capture.CaptureDesktop( budget, done, outputName );

    /// <summary>
    /// Captures the overlay's output as <see cref="CaptureDesktop"/> does, after a frame drawn with the pointer hidden. <paramref name="done"/>
    /// runs on the owner thread once. Returns false, without calling it, while another capture runs.
    /// </summary>
    public bool CaptureDesktopWithoutPointer( TimeSpan budget, Action<DesktopCaptureResult> done ) => _capture.CaptureDesktopWithoutPointer( budget, done );

    /// <summary>A step of an acquisition the application takes on the owner thread, for the diagnostics capture trace.</summary>
    public void TraceAcquisition( string phase, OperationId operation ) => TraceCapture( phase, operation );

    /// <summary>A step a worker takes for the acquisition that holds the overlay hidden; diagnostics builds record it from any thread.</summary>
    public void TraceWorker( string phase ) => TraceCapture( phase, _capture.Owner ?? new( 0 ) );

    /// <summary>Ends the running direct capture, or the read still waiting for its frame without the pointer; its callback reports the cancellation.</summary>
    public void CancelDesktopCapture( ) => _capture.CancelDesktopCapture( );

    /// <summary>A blocking roundtrip, for tests that need the compositor to send what it has queued.</summary>
    internal void Roundtrip( ) => _connection.Display.Roundtrip( );

    public void CompleteCapture( OperationId operation, Action<bool>? restored = null ) => _capture.Complete( operation, restored );

    private FrameResult RenderFrame( SKBitmap bitmap, uint units, bool captureFrame )
    {
        _renderedTransition = false;
        if ( captureFrame )
        {
            return HostPresenter.TransparentFrame( bitmap );
        }

#if WAYSCRIBER_DIAGNOSTICS
        var started = System.Diagnostics.Stopwatch.GetTimestamp( );
#endif
        var transitioning = _controller.IsTransitioning;
        var nodes = PassNodes( );
        _renderedTransition = transitioning || _controller.IsTransitioning;
#if WAYSCRIBER_DIAGNOSTICS
        var buildMs = System.Diagnostics.Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
#endif
        var view = _controller.State.Viewport;
        if ( _controller.QuestionChipOnly )
        {
            view = view with { Frozen = null };
        }

        var result = Toolbar.Composer.Render( bitmap, nodes, view, units / 120f, forceFullTarget: MustCommitWholeFrame,
            transientView: _controller.IsViewGestureActive, refreshHz: Toolbar.Surface.RefreshHz );
#if WAYSCRIBER_DIAGNOSTICS
        return result.ViewDiagnostics is { } metrics ? result with { ViewDiagnostics = metrics with { BuildMs = buildMs } } : result;
#else
        return result;
#endif
    }

    /// <summary>
    /// A whole frame on a new attachment, after a capture frame, or for a read waiting on a frame without the pointer or on a clean frame
    /// after motion, unchanged or not.
    /// </summary>
    private bool MustCommitWholeFrame => Toolbar.Surface.NeedsAttachment || Toolbar.RestoreCaptureFrame || AwaitsShownFrame || _capture.AwaitsPointerFreeCommit;

    /// <summary>Whether a commit asks the compositor to say when it was drawn: for a capture, a restore, a pick, effects or tests.</summary>
    private bool NeedsFrameCallback( bool captureFrame, Action? shown ) =>
        _options.FrameCallbacks || _sharpEffects.Count > 0 || captureFrame || _capture.WaitsForFrame || shown is not null;

    private bool CanReclaimDrawingKeyboard( ) => !_capture.Suppressed && !ExitRequested && KeyboardMode( ) != OverlayKeyboard.None;

    /// <summary>How the showing host asks for the keyboard: normally, or in passthrough only while its drawing owns input.</summary>
    private OverlayKeyboard KeyboardMode( )
    {
        if ( _controller.QuestionChipOnly || _options.HoldDrawingKeyboardUnderPointer && (_capture.Suppressed || ExitRequested) )
        {
            return OverlayKeyboard.None;
        }

        return _seat.Keyboard.Drawing.Mode( _controller.Passthrough, _controller.DrawingKeyboard,
            _options.HoldDrawingKeyboardUnderPointer, _seat.IsPointingAtOverlay( ) );
    }

}
