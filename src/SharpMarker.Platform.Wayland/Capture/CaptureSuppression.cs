using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>How an acquisition learned that its transparent frame is off the screen, or that it was canceled first.</summary>
public enum CaptureBarrier
{
    /// <summary>Presentation feedback reported the transparent commit as presented: what is read now is the desktop alone.</summary>
    Presented,

    /// <summary>
    /// Only the frame callback arrived: no presentation feedback, feedback discarded, or none within <see cref="CaptureSuppression.FeedbackWait"/>.
    /// A frame callback is a drawing hint, not proof of presentation, so the acquisition keeps its own settle.
    /// </summary>
    FrameCallback,

    /// <summary>The acquisition was canceled, or its transparent frame was never confirmed, before it could start.</summary>
    Canceled
}

/// <summary>
/// Hides the overlay for one acquisition at a time. The owner commits a transparent frame, asks for its presentation feedback when the
/// compositor offers it, and the acquisition starts once that frame is presented, or after its frame callback when presentation cannot be
/// confirmed; across several monitors it then waits for the other monitors' transparent frames. Until restored, the overlay commits
/// nothing more: the transparent frame stays and changes wait for the restore. Only the owner restores pixels; cancellation waits for the
/// worker acknowledgment. The barrier is one <see cref="CapturePhase"/>, and <see cref="Move"/> is its only writer.
/// </summary>
internal sealed class CaptureSuppression( TimeProvider time )
{
    /// <summary>How long presentation feedback may trail the frame callback before the acquisition starts without it.</summary>
    internal static readonly TimeSpan FeedbackWait = TimeSpan.FromMilliseconds( 100 );

    /// <summary>How long the transparent frame may take to be confirmed at all before the acquisition is canceled.</summary>
    internal static readonly TimeSpan ConfirmationWait = TimeSpan.FromSeconds( 1.5 );

    /// <summary>How long a capture waits for the other monitors' transparent frames before it is canceled.</summary>
    internal static readonly TimeSpan MonitorsWait = TimeSpan.FromMilliseconds( 500 );

    private CapturePhase _phase = CapturePhase.Idle.Now;

    internal bool Suppressed => _phase.Suppressed;

    /// <summary>The transparent frame is committed; until restore the overlay commits nothing else.</summary>
    internal bool HoldsFrames => _phase.HoldsFrames;

    internal bool WaitingForFrame => _phase.WaitingStart is not null;

    internal OperationId? WaitingOwner => WaitingForFrame ? _phase.Owner : null;

    /// <summary>The acquisition that holds the overlay hidden, if any.</summary>
    internal OperationId? Owner => _phase.Owner;

    /// <summary>When the wait for the other monitors' transparent frames ends; null while none is awaited.</summary>
    internal long? MonitorsDeadline => _phase is CapturePhase.AwaitingMonitors awaiting ? awaiting.Deadline : null;

    internal TimeSpan? NextDelay => _phase.NextDeadline is { } due ? Until( due ) : null;

    internal bool Begin( OperationId operation, Action<CaptureBarrier> start ) =>
        Move( new( CaptureStep.Begin, operation, DeadlineIn( ConfirmationWait ), Start: start ) );

    /// <summary>The transparent frame was committed, with presentation feedback requested or not.</summary>
    internal void Submitted( OperationId operation, bool feedback ) => Move( new( CaptureStep.Submitted, operation, Feedback: feedback ) );

    /// <summary>The transparent frame's callback: the start, unless presentation feedback is still due.</summary>
    internal void FrameCallback( OperationId operation ) => Move( new( CaptureStep.FrameCallback, operation, DeadlineIn( FeedbackWait ) ) );

    /// <summary>
    /// The transparent commit's presentation feedback. Presented starts the acquisition; discarded proves nothing, so the frame callback
    /// decides, as it does without feedback.
    /// </summary>
    internal void Feedback( OperationId operation, bool presented ) => Move( new( CaptureStep.Feedback, operation, Presented: presented ) );

    /// <summary>
    /// The acquisition started on the toolbar's monitor with <paramref name="barrier"/>; it begins through <paramref name="begin"/> once
    /// every other monitor shows its transparent frame, and is canceled after <see cref="MonitorsWait"/> without them.
    /// </summary>
    internal void AwaitMonitors( CaptureBarrier barrier, Action<CaptureBarrier> begin ) =>
        Move( new( CaptureStep.MonitorsAwaited, Time: DeadlineIn( MonitorsWait ), Barrier: barrier, Start: begin ) );

    internal void MonitorsShown( ) => Move( new( CaptureStep.MonitorsShown ) );

    /// <summary>
    /// Another monitor never showed its transparent frame, so the acquisition is canceled: the overlay shows again, and the owner keeps the
    /// suppression until the cancellation reaches it, as when this surface's own frame goes unconfirmed.
    /// </summary>
    internal void MonitorsLate( ) => Move( new( CaptureStep.MonitorsLate ) );

    /// <summary>A canceled acquisition still waiting to start is told so when it would start; one waiting for the other monitors at once.</summary>
    internal void Cancel( OperationId operation ) => Move( new( CaptureStep.Cancel, operation ) );

    internal bool Complete( OperationId operation ) => Move( new( CaptureStep.Complete, operation ) );

    /// <summary>The frame that shows the overlay again was committed; returns the acquisition it restores from, if it is the first since.</summary>
    internal OperationId? RestoreCommitted( )
    {
        var restoring = _phase is CapturePhase.Restoring restored ? restored.Operation : ( OperationId? ) null;
        Move( new( CaptureStep.RestoreCommitted ) );

        return restoring;
    }

    internal void Abandon( ) => Move( new( CaptureStep.Abandon ) );

    /// <summary>Starts without feedback that is overdue; returns whether an unconfirmed transparent frame ended the suppression.</summary>
    internal bool Tick( )
    {
        if ( !WaitingForFrame )
        {
            return false;
        }

        Move( new( CaptureStep.Tick, Time: time.GetTimestamp( ) ) );

        return _phase is CapturePhase.Unconfirmed;
    }

    /// <summary>
    /// The barrier's one writer: takes the phase <paramref name="change"/> leads to, then tells whomever the move tells, so a callback that
    /// raises another change finds the phase already taken. Returns whether the phase changed.
    /// </summary>
    private bool Move( CaptureChange change )
    {
        var move = _phase.After( change );
        var moved = !ReferenceEquals( move.Next, _phase );
        _phase = move.Next;
        move.Notify?.Invoke( move.Barrier );

        return moved;
    }

    private long DeadlineIn( TimeSpan wait ) => time.GetTimestamp( ) + ( long ) (time.TimestampFrequency * wait.TotalSeconds);

    private TimeSpan Until( long due ) => TimeSpan.FromSeconds( Math.Max( 0, due - time.GetTimestamp( ) ) / ( double ) time.TimestampFrequency );
}
