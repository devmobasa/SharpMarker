using global::PresentationTime;
using global::Wayland;
using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// The overlay's side of a capture, on the owner thread: the barrier that hides every monitor behind a transparent frame and restores it,
/// the restore's acknowledgement, the transparent commit's presentation feedback, and the direct reads of the desktop, with or without the
/// pointer.
/// </summary>
internal sealed partial class OverlayCapture( WaylandConnection connection, TimeProvider time, ILogger logger, string? captureBackend, ICaptureOwner owner )
{
    /// <summary>How long a restore's acknowledgement waits for its frame to be drawn before it is given anyway.</summary>
    private static readonly TimeSpan RestoreWait = TimeSpan.FromSeconds( 2 );

    private readonly CaptureSuppression _barrier = new( time );

    /// <summary>The restore's acknowledgement, waiting for the toolbar's restoring frame to be drawn, and when it stops waiting.</summary>
    private (Action<bool> Restored, long Deadline)? _restoreWait;

    internal bool Suppressed => _barrier.Suppressed;

    /// <summary>The transparent frame is committed; until restore the toolbar's monitor commits nothing else.</summary>
    internal bool HoldsFrames => _barrier.HoldsFrames;

    /// <summary>The acquisition that holds the overlay hidden, or still owns it after an unconfirmed transparent frame.</summary>
    internal OperationId? Owner => _barrier.Owner;

    /// <summary>The acquisition whose transparent frame the toolbar's monitor commits now, while it waits for that frame.</summary>
    internal OperationId? HidingOperation => _barrier.WaitingOwner;

    /// <summary>A transparent frame went unconfirmed, and the acquisition still owns the overlay until its cancellation is handled.</summary>
    internal bool Unconfirmed => _barrier.Owner is not null && !_barrier.Suppressed;

    /// <summary>The acknowledgement of a restore that waits for the toolbar's restoring frame to be drawn.</summary>
    internal Action<bool>? PendingRestore => _restoreWait?.Restored;

    /// <summary>A commit must ask for a frame callback: a restore's acknowledgement or a read without the pointer waits for its frame.</summary>
    internal bool WaitsForFrame => _restoreWait is not null || _pointerFreeRead is not null;

    internal TimeSpan? NextDelay
    {
        get
        {
            var earliest = _barrier.NextDelay;
            WaylandOverlayRuntime.IncludeDelay( ref earliest, _restoreWait is { } wait ? Until( wait.Deadline ) : null );
            WaylandOverlayRuntime.IncludeDelay( ref earliest, _desktop?.NextDelay );
            WaylandOverlayRuntime.IncludeDelay( ref earliest, _pointerFreeRead is { } read ? Until( read.Deadline ) : null );

            return earliest;
        }
    }

    /// <summary>
    /// Hides every monitor for <paramref name="operation"/>; <paramref name="begin"/> runs once all of them show their transparent frames,
    /// or once the acquisition is canceled first. Returns false while another acquisition owns the overlay.
    /// </summary>
    internal bool Suppress( OperationId operation, Action<CaptureBarrier> begin ) => _barrier.Begin( operation, barrier =>
    {
        owner.TraceCapture( barrier switch
        {
            CaptureBarrier.Presented => LocalNames.BarrierPresented,
            CaptureBarrier.FrameCallback => LocalNames.BarrierCallback,
            _ => LocalNames.BarrierCanceled
        }, operation, 0 );

        AfterToolbarHidden( barrier, begin );
    } );

    internal void Cancel( OperationId operation ) => _barrier.Cancel( operation );

    /// <summary>
    /// The acquisition completed: the overlay restores, and <paramref name="restored"/> is told once its frame is drawn, or at once when this
    /// acquisition no longer owns the overlay. An earlier restore still waiting for its frame is told it restored: its pixels are acquired,
    /// and the frame that restores now restores it too.
    /// </summary>
    internal void Complete( OperationId operation, Action<bool>? restored )
    {
        if ( !_barrier.Complete( operation ) )
        {
            restored?.Invoke( true );

            return;
        }

        // A restore must not wait for the transparent frame's callback: it can still be outstanding when presentation feedback started the
        // acquisition, and a stale callback would hold the restore render behind it.
        owner.Toolbar.Surface.Frames.AbandonHiding( );
        owner.TraceCapture( LocalNames.RestoreRequested, operation, 0 );
        var replaced = _restoreWait;
        _restoreWait = restored is null ? null : (restored, time.GetTimestamp( ) + ( long ) (RestoreWait.TotalSeconds * time.TimestampFrequency));
        replaced?.Restored( false );
        owner.RequestFrame( );
    }

    /// <summary>The toolbar's monitor committed its transparent frame, with presentation feedback requested or not.</summary>
    internal void Submitted( OperationId operation, bool feedback ) => _barrier.Submitted( operation, feedback );

    /// <summary>
    /// The toolbar's monitor commits a frame that shows the overlay: returns the acquisition it restores from, the first time after that
    /// acquisition completed.
    /// </summary>
    internal OperationId? TakeRestore( ) => _barrier.RestoreCommitted( );

    /// <summary>The toolbar's transparent frame was drawn.</summary>
    internal void FrameCallback( OperationId operation ) => _barrier.FrameCallback( operation );

    /// <summary>Another monitor showed its transparent frame; the acquisition begins once every one has.</summary>
    internal void MonitorShown( ) => ReleaseMonitors( );

    /// <summary>The toolbar's restoring frame was drawn: its acknowledgement is given, unless a later restore took its place.</summary>
    internal void AcknowledgeRestore( Action<bool> restored )
    {
        if ( _restoreWait?.Restored != restored )
        {
            return;
        }

        _restoreWait = null;
        restored( false );
    }

    /// <summary>A restore waiting for the toolbar's frame callback is settled as abandoned, since that callback will not come.</summary>
    internal void AbandonRestoreWait( )
    {
        var wait = _restoreWait;
        _restoreWait = null;
        wait?.Restored( true );
    }

    /// <summary>The overlay closes: an acquisition waiting to start is told it was canceled, and the barrier lets go.</summary>
    internal void Abandon( ) => _barrier.Abandon( );

    /// <summary>
    /// Asks for the toolbar's commit's presentation feedback: a transparent commit's gates the acquisition, a restore's only feeds the
    /// capture trace. Returns false when the compositor offers none.
    /// </summary>
    internal bool RequestFeedback( OperationId operation, bool hiding )
    {
        if ( connection.Presentation is not { } presentation )
        {
            return false;
        }

        var host = owner.Toolbar;
        var feedback = presentation.Feedback( host.Surface.Surface );
        feedback.Events = new FeedbackEvents( _barrier, owner, host, feedback, operation, hiding );
        host.Feedbacks.Add( feedback );

        return true;
    }

    /// <summary>
    /// The owner loop's turn: an overdue restore acknowledgement is given, an unconfirmed transparent frame shows the overlay again, the
    /// other monitors are checked again, and the direct reads go on.
    /// </summary>
    internal void Tick( )
    {
        if ( _restoreWait is { } wait && time.GetTimestamp( ) >= wait.Deadline )
        {
            _restoreWait = null;
            owner.Toolbar.Surface.Frames.Abandon( );
            logger.LogWarning( "Screenshot restore frame acknowledgement timed out; acquired pixels will still be delivered." );
            owner.ReportNotice( PlatformNoticeId.CaptureRestoreTimeout );
            wait.Restored( false );
            owner.RequestFrame( );
        }

        if ( _barrier.Tick( ) )
        {
            owner.RequestFrame( );
        }

        ReleaseMonitors( );
        _desktop?.Tick( );
        TickPointerFreeRead( );
    }

    /// <summary>
    /// The toolbar's monitor reached its capture barrier; across several monitors the capture begins once every other monitor has shown its
    /// transparent frame too. A canceled capture is told at once.
    /// </summary>
    private void AfterToolbarHidden( CaptureBarrier barrier, Action<CaptureBarrier> begin )
    {
        if ( barrier == CaptureBarrier.Canceled || owner.OtherMonitors.Count == 0 )
        {
            begin( barrier );

            return;
        }

        _barrier.AwaitMonitors( barrier, begin );
        owner.RequestFrame( );
        ReleaseMonitors( );
    }

    /// <summary>Begins the capture waiting for the other monitors once each shows nothing a capture could see, or cancels it at the deadline.</summary>
    private void ReleaseMonitors( )
    {
        if ( _barrier.MonitorsDeadline is not { } deadline )
        {
            return;
        }

        var hidden = AreOtherMonitorsHidden( );
        if ( !hidden && time.GetTimestamp( ) < deadline )
        {
            return;
        }

        if ( !hidden )
        {
            logger.LogWarning( "Another monitor did not show its transparent capture frame in time; the capture is canceled." );
            owner.RequestFrame( );
            _barrier.MonitorsLate( );

            return;
        }

        _barrier.MonitorsShown( );
    }

    private bool AreOtherMonitorsHidden( )
    {
        var monitors = owner.OtherMonitors;
        for ( var index = 0; index < monitors.Count; index++ )
        {
            if ( !IsHiddenForCapture( monitors[index] ) )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The monitor shows nothing a capture could see: its transparent frame was shown, or it shows no frame at all, as after a dialog unmap,
    /// or its surface was closed.
    /// </summary>
    private static bool IsHiddenForCapture( OverlayHost host ) => host.HiddenForCapture || host.Surface.Closed;

    private TimeSpan Until( long deadline ) => TimeSpan.FromSeconds( Math.Max( 0, deadline - time.GetTimestamp( ) ) / ( double ) time.TimestampFrequency );

    private sealed class FeedbackEvents( CaptureSuppression barrier, ICaptureOwner owner, OverlayHost host, WpPresentationFeedback feedback,
        OperationId operation, bool hiding ) : WpPresentationFeedback.IEvents
    {
        public void OnSyncOutput( WlOutput output )
        {
        }

        public void OnPresented( uint tvSecHi, uint tvSecLo, uint tvNsec, uint refresh, uint seqHi, uint seqLo, WpPresentationFeedback.KindEnum flags )
        {
            var nanoseconds = (( long ) tvSecHi << 32 | tvSecLo) * 1_000_000_000 + tvNsec;
            Finish( hiding ? LocalNames.HiddenPresented : LocalNames.RestorePresented, nanoseconds );
            if ( hiding )
            {
                barrier.Feedback( operation, true );
            }
        }

        public void OnDiscarded( )
        {
            Finish( hiding ? LocalNames.HiddenDiscarded : LocalNames.RestoreDiscarded, 0 );
            if ( hiding )
            {
                barrier.Feedback( operation, false );
            }
        }

        private void Finish( string phase, long presented )
        {
            owner.TraceCapture( phase, operation, presented );
            host.Feedbacks.Remove( feedback );
            feedback.DestroyProxy( );
        }
    }
}

file static class LocalNames
{
    internal const string BarrierCallback = "barrier_callback";

    internal const string BarrierCanceled = "barrier_canceled";

    internal const string BarrierPresented = "barrier_presented";

    internal const string HiddenDiscarded = "hidden_discarded";

    internal const string HiddenPresented = "hidden_presented";

    internal const string RestoreDiscarded = "restore_discarded";

    internal const string RestorePresented = "restore_presented";

    internal const string RestoreRequested = "restore_requested";
}
