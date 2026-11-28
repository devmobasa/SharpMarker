using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>What happens to the capture barrier.</summary>
internal enum CaptureStep
{
    /// <summary>An acquisition asks to hide the overlay.</summary>
    Begin,

    /// <summary>The toolbar's monitor committed the transparent frame, with presentation feedback asked for or not.</summary>
    Submitted,

    /// <summary>The transparent frame's callback came.</summary>
    FrameCallback,

    /// <summary>The transparent frame's presentation feedback came: presented or discarded.</summary>
    Feedback,

    /// <summary>The owner loop's turn.</summary>
    Tick,

    /// <summary>The acquisition started on the toolbar's monitor and waits for the other monitors' transparent frames.</summary>
    MonitorsAwaited,

    /// <summary>Every other monitor shows its transparent frame, or shows nothing a capture could see.</summary>
    MonitorsShown,

    /// <summary>Another monitor did not show its transparent frame in time.</summary>
    MonitorsLate,

    /// <summary>The acquisition was canceled.</summary>
    Cancel,

    /// <summary>The acquisition completed; the overlay shows again.</summary>
    Complete,

    /// <summary>The toolbar's monitor committed the frame that shows the overlay again.</summary>
    RestoreCommitted,

    /// <summary>The overlay closes.</summary>
    Abandon
}

/// <summary>A change to the capture barrier, with what its step needs; a value, so the owner loop's tick allocates nothing.</summary>
/// <param name="Operation">The acquisition the step is about, for the steps an acquisition or its frames raise.</param>
/// <param name="Time">The deadline the step sets (begin, frame callback, monitors awaited), or the time of a tick.</param>
/// <param name="Feedback">A transparent commit asked for presentation feedback.</param>
/// <param name="Presented">The feedback that came says the transparent frame was presented.</param>
/// <param name="Barrier">How the toolbar's monitor confirmed its transparent frame, for the monitors' wait.</param>
/// <param name="Start">What starts the acquisition (begin), or what begins it once every monitor shows its transparent frame.</param>
internal readonly record struct CaptureChange( CaptureStep Step, OperationId Operation = default, long Time = 0, bool Feedback = false,
    bool Presented = false, CaptureBarrier Barrier = default, Action<CaptureBarrier>? Start = null );

/// <summary>A phase a change leads to, and whom the move tells how the acquisition starts, or that it was canceled first.</summary>
internal readonly record struct CaptureMove( CapturePhase Next, Action<CaptureBarrier>? Notify = null, CaptureBarrier Barrier = default );

/// <summary>
/// Where the capture barrier stands: hiding the overlay behind a transparent frame, confirming that frame, waiting for the other
/// monitors' transparent frames, acquiring, ended unconfirmed while the acquisition still owns the overlay, or restoring. Only
/// <see cref="After"/> makes a phase, and <see cref="CaptureSuppression"/> holds the one it led to. A change a phase does not take
/// leaves it as it is: a late frame callback or feedback, a cancellation, a completion and the owner loop's tick can each reach any
/// phase through a race, and a throw on the owner thread would hide the overlay.
/// </summary>
internal abstract record CapturePhase
{
    private CapturePhase( )
    {
    }

    /// <summary>The acquisition that holds the overlay hidden, or still owns it after an unconfirmed frame; null while none does.</summary>
    internal virtual OperationId? Owner => null;

    /// <summary>The overlay shows transparent frames.</summary>
    internal virtual bool Suppressed => false;

    /// <summary>The transparent frame is committed; until restore the overlay commits nothing else.</summary>
    internal virtual bool HoldsFrames => false;

    /// <summary>What starts the acquisition once its transparent frame is confirmed; null when the acquisition waits for no frame.</summary>
    internal virtual Action<CaptureBarrier>? WaitingStart => null;

    /// <summary>When the phase stops waiting for what it waits for; null when it waits for no deadline.</summary>
    internal virtual long? NextDeadline => null;

    /// <summary>The phase <paramref name="change"/> leads to, and whom the move tells.</summary>
    internal abstract CaptureMove After( CaptureChange change );

    private CaptureMove Stay => new( this );

    /// <summary>An acquisition begins: the overlay hides behind a transparent frame, which must be confirmed by the change's deadline.</summary>
    private static CaptureMove Hidden( CaptureChange change ) => new( new Hiding( change.Operation, change.Start!, change.Time, false ) );

    /// <summary>The acquisition completed: the overlay shows again, and the restoring commit is traced for it.</summary>
    private static CaptureMove Restored( OperationId operation ) => new( new Restoring( operation ) );

    /// <summary>The transparent frame was never confirmed: the overlay shows again, and the acquisition, told it was canceled, still owns it.</summary>
    private static CaptureMove Unconfirm( OperationId operation, Action<CaptureBarrier> start ) =>
        new( new Unconfirmed( operation ), start, CaptureBarrier.Canceled );

    /// <summary>The overlay closes: an acquisition waiting to start is told it was canceled.</summary>
    private static CaptureMove Closed( Action<CaptureBarrier>? waiting ) => new( Idle.Now, waiting, CaptureBarrier.Canceled );

    /// <summary>No acquisition holds the overlay.</summary>
    internal sealed record Idle : CapturePhase
    {
        internal static Idle Now { get; } = new( );

        internal override CaptureMove After( CaptureChange change ) => change.Step == CaptureStep.Begin ? Hidden( change ) : Stay;
    }

    /// <summary>The acquisition <paramref name="Operation"/> waits for the toolbar's monitor to commit its transparent frame.</summary>
    internal sealed record Hiding( OperationId Operation, Action<CaptureBarrier> Start, long Deadline, bool Canceled ) : CapturePhase
    {
        internal override OperationId? Owner => Operation;

        internal override bool Suppressed => true;

        internal override Action<CaptureBarrier>? WaitingStart => Start;

        internal override long? NextDeadline => Deadline;

        internal override CaptureMove After( CaptureChange change ) => change.Step switch
        {
            CaptureStep.Submitted when change.Operation == Operation => Committed( change.Feedback ),
            CaptureStep.Tick when change.Time >= Deadline => Unconfirm( Operation, Start ),
            CaptureStep.Cancel when change.Operation == Operation => new( this with { Canceled = true } ),
            CaptureStep.Complete when change.Operation == Operation => Restored( Operation ),
            CaptureStep.Abandon => Closed( Start ),
            _ => Stay
        };

        /// <summary>The transparent frame is committed; with <paramref name="feedback"/> its presentation feedback is due too.</summary>
        private CaptureMove Committed( bool feedback ) => new( new Confirming( Operation, Start, Deadline, Canceled, feedback, false, null ) );
    }

    /// <summary>
    /// The transparent frame is committed and waits to be confirmed: by presented feedback, or by its callback once no feedback is due or the
    /// feedback has waited until <paramref name="FeedbackDeadline"/>. A canceled acquisition is told so instead of starting.
    /// </summary>
    internal sealed record Confirming( OperationId Operation, Action<CaptureBarrier> Start, long Deadline, bool Canceled, bool FeedbackPending,
        bool Framed, long? FeedbackDeadline ) : CapturePhase
    {
        internal override OperationId? Owner => Operation;

        internal override bool Suppressed => true;

        internal override bool HoldsFrames => true;

        internal override Action<CaptureBarrier>? WaitingStart => Start;

        internal override long? NextDeadline => FeedbackDeadline is { } feedback ? Math.Min( feedback, Deadline ) : Deadline;

        internal override CaptureMove After( CaptureChange change ) => change.Step switch
        {
            CaptureStep.Submitted when change.Operation == Operation => new( this with { FeedbackPending = change.Feedback } ),
            CaptureStep.FrameCallback when change.Operation == Operation => AfterFrameCallback( change.Time ),
            CaptureStep.Feedback when change.Operation == Operation && FeedbackPending => AfterFeedback( change.Presented ),
            CaptureStep.Tick when change.Time >= FeedbackDeadline => Started( CaptureBarrier.FrameCallback ),
            CaptureStep.Tick when change.Time >= Deadline => Unconfirm( Operation, Start ),
            CaptureStep.Cancel when change.Operation == Operation => new( this with { Canceled = true } ),
            CaptureStep.Complete when change.Operation == Operation => Restored( Operation ),
            CaptureStep.Abandon => Closed( Start ),
            _ => Stay
        };

        /// <summary>The callback starts the acquisition, unless presentation feedback is still due; that waits until the feedback deadline.</summary>
        private CaptureMove AfterFrameCallback( long feedbackDeadline )
        {
            if ( FeedbackPending )
            {
                return new( this with { Framed = true, FeedbackDeadline = feedbackDeadline } );
            }

            return Started( CaptureBarrier.FrameCallback );
        }

        /// <summary>Presented starts the acquisition; discarded proves nothing, so the frame callback decides, as it does without feedback.</summary>
        private CaptureMove AfterFeedback( bool presented )
        {
            if ( presented )
            {
                return Started( CaptureBarrier.Presented );
            }

            if ( Framed )
            {
                return Started( CaptureBarrier.FrameCallback );
            }

            return new( this with { FeedbackPending = false } );
        }

        private CaptureMove Started( CaptureBarrier barrier ) => new( new Acquiring( Operation ), Start, Canceled ? CaptureBarrier.Canceled : barrier );
    }

    /// <summary>
    /// The toolbar's monitor confirmed its transparent frame with <paramref name="Barrier"/>; the acquisition begins through
    /// <paramref name="Begin"/> once every other monitor shows its own, and is canceled at <paramref name="Deadline"/> without them.
    /// </summary>
    internal sealed record AwaitingMonitors( OperationId Operation, CaptureBarrier Barrier, Action<CaptureBarrier> Begin, long Deadline ) : CapturePhase
    {
        internal override OperationId? Owner => Operation;

        internal override bool Suppressed => true;

        internal override bool HoldsFrames => true;

        internal override long? NextDeadline => Deadline;

        // The other monitors confirmed with frame callbacks only, which say a frame will be drawn, not that it was shown, so the acquisition
        // settles as it does after a callback.
        internal override CaptureMove After( CaptureChange change ) => change.Step switch
        {
            CaptureStep.MonitorsShown => new( new Acquiring( Operation ), Begin, Barrier == CaptureBarrier.Presented ? CaptureBarrier.FrameCallback : Barrier ),
            CaptureStep.MonitorsLate => new( new Unconfirmed( Operation ), Begin, CaptureBarrier.Canceled ),
            CaptureStep.Cancel when change.Operation == Operation => new( new Acquiring( Operation ), Begin, CaptureBarrier.Canceled ),
            CaptureStep.Complete when change.Operation == Operation => Restored( Operation ),
            CaptureStep.Abandon => Closed( Begin ),
            _ => Stay
        };
    }

    /// <summary>The acquisition <paramref name="Operation"/> runs, or was told it was canceled, while the overlay holds its transparent frame.</summary>
    internal sealed record Acquiring( OperationId Operation ) : CapturePhase
    {
        internal override OperationId? Owner => Operation;

        internal override bool Suppressed => true;

        internal override bool HoldsFrames => true;

        internal override CaptureMove After( CaptureChange change ) => change.Step switch
        {
            CaptureStep.MonitorsAwaited => new( new AwaitingMonitors( Operation, change.Barrier, change.Start!, change.Time ) ),
            CaptureStep.Complete when change.Operation == Operation => Restored( Operation ),
            CaptureStep.Abandon => Closed( null ),
            _ => Stay
        };
    }

    /// <summary>
    /// A transparent frame was never confirmed, here or on another monitor: the overlay shows again, and the acquisition, told it was
    /// canceled, owns the overlay until its cancellation reaches the owner.
    /// </summary>
    internal sealed record Unconfirmed( OperationId Operation ) : CapturePhase
    {
        internal override OperationId? Owner => Operation;

        internal override CaptureMove After( CaptureChange change ) => change.Step switch
        {
            CaptureStep.Complete when change.Operation == Operation => Restored( Operation ),
            CaptureStep.Abandon => Closed( null ),
            _ => Stay
        };
    }

    /// <summary>
    /// The acquisition <paramref name="Operation"/> completed and the overlay shows again; its restoring commit is still to come. Another
    /// acquisition may begin meanwhile, and its transparent frame then takes the place of that commit.
    /// </summary>
    internal sealed record Restoring( OperationId Operation ) : CapturePhase
    {
        internal override CaptureMove After( CaptureChange change ) => change.Step switch
        {
            CaptureStep.Begin => Hidden( change ),
            CaptureStep.RestoreCommitted or CaptureStep.Abandon => new( Idle.Now ),
            _ => Stay
        };
    }
}
