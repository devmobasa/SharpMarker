using SharpMarker.Interaction.Operations;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// Direct reads of the desktop, in process, and the eyedropper's read without the pointer. A compositor that draws a software cursor, as
/// Hyprland does on NVIDIA, puts it in its captures however they ask, so the read took the crosshair's centre and every pick came out near
/// black. The pointer hides and one frame commits; the read starts once the compositor has drawn that frame, or at a short deadline, and
/// the pointer comes back when it ends.
/// </summary>
internal sealed partial class OverlayCapture
{
    /// <summary>How long the read waits for the frame without the pointer before it reads anyway.</summary>
    private static readonly TimeSpan PointerHideWait = TimeSpan.FromMilliseconds( 200 );

    private DesktopCapture? _desktop;

    /// <summary>The read waiting for its frame without the pointer.</summary>
    private PointerFreeRead? _pointerFreeRead;

    /// <summary>Whether a read holds the pointer hidden, from the request until the read ends.</summary>
    private bool _pointerHiddenForRead;

    private DesktopCapture Desktop => _desktop ??= new( connection, time, logger, captureBackend );

    /// <summary>The direct capture protocols in the order they are tried; empty when the compositor offers none or the portal is forced.</summary>
    internal IReadOnlyList<string> DesktopCaptureBackends => DesktopCapture.BackendsOf( connection, captureBackend );

    /// <summary>
    /// A capture is tied to the monitor it started on: an acquisition owns the overlay, a direct read of the desktop runs, or the eyedropper's
    /// read waits for its frame without the pointer.
    /// </summary>
    internal bool Busy => _barrier.Owner is not null || _desktop?.Busy == true || _pointerFreeRead is not null;

    /// <summary>Whether a read holds the pointer hidden, from the request until the read ends.</summary>
    internal bool PointerHidden => _pointerHiddenForRead;

    /// <summary>The read waiting for its frame without the pointer has not had that frame committed yet.</summary>
    internal bool AwaitsPointerFreeCommit => _pointerFreeRead is { Committed: false };

    /// <summary>
    /// Captures the toolbar's output, or the output named <paramref name="outputName"/>, in process, as the compositor shows it now, within
    /// <paramref name="budget"/>. <paramref name="done"/> runs on the owner thread once. Returns false, without calling it, while another
    /// capture runs.
    /// </summary>
    internal bool CaptureDesktop( TimeSpan budget, Action<DesktopCaptureResult> done, string? outputName = null )
    {
        if ( OutputToRead( outputName ) is not { } output )
        {
            done( new( null, outputName is null ? WorkerNoticeId.NativeCaptureNoOutput : new NoOutputNamedNotice( outputName ) ) );

            return true;
        }

        var operation = _barrier.Owner;
        if ( operation is { } started )
        {
            owner.TraceCapture( LocalNames.DirectStart, started, 0 );
        }

        Desktop.Trace = owner.Tracing && operation is { } traced ? phase => owner.TraceCapture( phase, traced, 0 ) : null;

        return Desktop.Start( output, budget, result =>
        {
            if ( operation is { } traced )
            {
                owner.TraceCapture( result.Frame is { } frame ? LocalNames.Direct + frame.Backend : LocalNames.DirectFailed, traced, 0 );
            }

            done( result );
        } );
    }

    /// <summary>The toolbar's output, or the output named <paramref name="outputName"/>; null when there is none.</summary>
    private WaylandConnection.OutputHost? OutputToRead( string? outputName ) =>
        outputName is null ? owner.Toolbar.Surface.CaptureHost : connection.Outputs.FirstOrDefault( candidate => candidate.Committed?.Name == outputName );

    /// <summary>
    /// Captures the toolbar's output as <see cref="CaptureDesktop"/> does, after a frame drawn with the pointer hidden. <paramref name="done"/>
    /// runs on the owner thread once. Returns false, without calling it, while another capture runs.
    /// </summary>
    internal bool CaptureDesktopWithoutPointer( TimeSpan budget, Action<DesktopCaptureResult> done )
    {
        if ( _pointerHiddenForRead || _desktop is { Busy: true } )
        {
            return false;
        }

        var deadline = time.GetTimestamp( ) + ( long ) (time.TimestampFrequency * PointerHideWait.TotalSeconds);
        _pointerFreeRead = new( budget, done, deadline );
        _pointerHiddenForRead = true;
        owner.HidePointer( true );
        owner.RequestFrame( );

        return true;
    }

    /// <summary>Ends the running direct capture, or the read still waiting for its frame without the pointer; its callback reports the cancellation.</summary>
    internal void CancelDesktopCapture( )
    {
        if ( !TryCancelPointerFreeRead( WorkerNoticeId.CaptureCanceled ) )
        {
            _desktop?.Cancel( );
        }
    }

    /// <summary>Marks the frame without the pointer as committed; the next frame callback starts the read.</summary>
    internal void CommittedWithoutPointer( )
    {
        if ( _pointerFreeRead is { } read )
        {
            read.Committed = true;
        }
    }

    /// <summary>Starts the waiting read once its frame was drawn.</summary>
    internal void DrawnWithoutPointer( )
    {
        if ( _pointerFreeRead is { Committed: true } )
        {
            StartPointerFreeRead( );
        }
    }

    /// <summary>Ends a read still waiting for its frame, as a cancelled capture ends; false when none waits.</summary>
    internal bool TryCancelPointerFreeRead( WorkerNotice reason )
    {
        if ( _pointerFreeRead is not { } read )
        {
            return false;
        }

        _pointerFreeRead = null;
        EndPointerFreeRead( read, new( null, reason, Ended: true ) );

        return true;
    }

    /// <summary>The direct capture goes with the output it reads, when the toolbar moves to another output or the overlay closes.</summary>
    internal void DisposeDesktop( )
    {
        _desktop?.Dispose( );
        _desktop = null;
    }

    /// <summary>A frame that never comes, such as on an output that is not drawing, does not hold the read up.</summary>
    private void TickPointerFreeRead( )
    {
        if ( _pointerFreeRead is { } read && time.GetTimestamp( ) >= read.Deadline )
        {
            StartPointerFreeRead( );
        }
    }

    private void StartPointerFreeRead( )
    {
        var read = _pointerFreeRead!;
        _pointerFreeRead = null;
        if ( !CaptureDesktop( read.Budget, result => EndPointerFreeRead( read, result ) ) )
        {
            EndPointerFreeRead( read, new( null, WorkerNoticeId.NativeCaptureUnavailable ) );
        }
    }

    /// <summary>Gives the pointer back, unless a capture frame still shows, and reports the read.</summary>
    private void EndPointerFreeRead( PointerFreeRead read, DesktopCaptureResult result )
    {
        _pointerHiddenForRead = false;
        owner.HidePointer( owner.Toolbar.RestoreCaptureFrame );
        read.Done( result );
    }

    private sealed class PointerFreeRead( TimeSpan budget, Action<DesktopCaptureResult> done, long deadline )
    {
        internal TimeSpan Budget { get; } = budget;

        internal Action<DesktopCaptureResult> Done { get; } = done;

        internal long Deadline { get; } = deadline;

        /// <summary>Whether the frame drawn without the pointer is committed, so its callback means the compositor drew it.</summary>
        internal bool Committed { get; set; }
    }
}

file static class LocalNames
{
    internal const string Direct = "direct_";

    internal const string DirectFailed = "direct_failed";

    internal const string DirectStart = "direct_start";
}
