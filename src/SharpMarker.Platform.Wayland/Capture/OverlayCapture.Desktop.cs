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

    /// <summary>How many toolbar frames have been committed: each frame callback knows its commit's number.</summary>
    private long _commits;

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

    /// <summary>The number the toolbar commit being made will have, which its frame callback carries.</summary>
    internal long NextCommit => _commits + 1;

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

    /// <summary>Counts a toolbar commit, and marks the first after a read's request as its frame without the pointer.</summary>
    internal void ToolbarCommitted( )
    {
        _commits++;
        if ( _pointerFreeRead is { Committed: false } read )
        {
            read.Commit = _commits;
        }
    }

    /// <summary>
    /// Starts the waiting read once the toolbar frame of commit <paramref name="commit"/> was drawn, when that is its frame without the
    /// pointer or a later one. An older frame's callback can come after that commit, as commits not paced by frame callbacks allow, and the
    /// compositor may not have drawn the frame without the pointer by then. A later frame also shows no pointer, so its callback will do,
    /// as when the frame without the pointer was abandoned before it was drawn or its surface was replaced.
    /// </summary>
    internal void DrawnWithoutPointer( long commit )
    {
        if ( IsDrawnWithoutPointer( commit ) )
        {
            StartPointerFreeRead( );
        }
    }

    private bool IsDrawnWithoutPointer( long commit ) => _pointerFreeRead is { Committed: true } read && commit >= read.Commit;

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

        /// <summary>The number of the commit of the frame without the pointer; 0 until it is committed.</summary>
        internal long Commit { get; set; }

        /// <summary>Whether the frame without the pointer is committed, so its callback, or a later frame's, means the compositor drew it.</summary>
        internal bool Committed => Commit != 0;
    }
}

file static class LocalNames
{
    internal const string Direct = "direct_";

    internal const string DirectFailed = "direct_failed";

    internal const string DirectStart = "direct_start";
}
