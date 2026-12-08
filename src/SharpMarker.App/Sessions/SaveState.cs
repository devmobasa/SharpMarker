using SharpMarker.Interaction.Operations;

namespace SharpMarker.App;

/// <summary>A save that failed at <paramref name="At"/>, and the notice it gave; the same failure again gives no new notice.</summary>
internal sealed record SaveFailure( long At, WorkerNotice Notice );

/// <summary>
/// Where the session's save lifecycle stands, beside the version counters that say which edits are saved. <see cref="LastEditAt"/> is
/// when the session was last edited, which an idle autosave waits from, and <see cref="Failure"/> the last completion's failure, which an
/// autosave retry waits out. Only <see cref="After"/> makes a state, so it is the one writer of these times. A completion is a worker's
/// arrival, taken in every state; one that comes when no save runs changes nothing but a failure it notes. Any other change a state does
/// not list throws: its sender checked the state just before.
/// </summary>
internal abstract record SaveState( long LastEditAt, SaveFailure? Failure )
{
    /// <summary>The state <paramref name="change"/> leads to.</summary>
    internal abstract SaveState After( SaveEvent change );

    private SaveState Refuse( SaveEvent change )
    {
        throw new InvalidOperationException( $"A session save cannot take {change.GetType( ).Name} while {GetType( ).Name}." );
    }

    /// <summary>
    /// Every edit is saved. A failure here was handed in outside a save; it still holds back the next autosave, as any failure does.
    /// </summary>
    internal sealed record Clean( long LastEditAt, SaveFailure? Failure ) : SaveState( LastEditAt, Failure )
    {
        internal override SaveState After( SaveEvent change ) => change switch
        {
            SaveEvent.Edited edited => new Dirty( edited.At, edited.At, Failure ),
            SaveEvent.Started { Forced: true } started => new InFlight( started.At, LastEditAt, null, false, Failure ) { Completion = started.Report },
            SaveEvent.Completed { Failure: { } notice } completed => this with { Failure = new( completed.At, notice ) },
            SaveEvent.Completed => this,
            SaveEvent.Adopted => new Clean( LastEditAt, null ),
            _ => Refuse( change )
        };
    }

    /// <summary>The edits made since <paramref name="FirstUnsavedAt"/> are not saved, and no save runs.</summary>
    internal sealed record Dirty( long FirstUnsavedAt, long LastEditAt, SaveFailure? Failure ) : SaveState( LastEditAt, Failure )
    {
        internal override SaveState After( SaveEvent change ) => change switch
        {
            SaveEvent.Edited edited => this with { LastEditAt = edited.At },
            SaveEvent.Started started => new InFlight( FirstUnsavedAt, LastEditAt, null, false, Failure ) { Completion = started.Report },
            SaveEvent.Completed { Failure: { } notice } completed => this with { Failure = new( completed.At, notice ) },
            SaveEvent.Completed => this,
            SaveEvent.Adopted => new Clean( LastEditAt, null ),
            _ => Refuse( change )
        };
    }

    /// <summary>
    /// A save runs. <paramref name="FirstUnsavedAt"/> began the unsaved period it saves, which goes on if it fails.
    /// <paramref name="FirstEditSinceStart"/> is the first edit it does not carry, where the next period starts if it succeeds.
    /// <paramref name="ExplicitQueued"/> is an explicit save asked for meanwhile, which runs once it ends.
    /// </summary>
    internal sealed record InFlight( long FirstUnsavedAt, long LastEditAt, long? FirstEditSinceStart, bool ExplicitQueued, SaveFailure? Failure )
        : SaveState( LastEditAt, Failure )
    {
        internal TaskCompletionSource<WorkerNotice?>? Completion { get; init; }

        internal TaskCompletionSource<WorkerNotice?>? QueuedCompletion { get; init; }

        internal override SaveState After( SaveEvent change ) => change switch
        {
            SaveEvent.Edited edited => this with { LastEditAt = edited.At, FirstEditSinceStart = FirstEditSinceStart ?? edited.At },
            SaveEvent.ExplicitRequested requested => this with { ExplicitQueued = true, QueuedCompletion = QueuedCompletion ?? requested.Report },
            SaveEvent.Completed { Failure: { } notice } completed => new Dirty( FirstUnsavedAt, LastEditAt, new( completed.At, notice ) ),
            SaveEvent.Completed { Covered: true } => new Clean( LastEditAt, null ),
            SaveEvent.Completed completed => new Dirty( FirstEditSinceStart ?? completed.At, LastEditAt, null ),
            _ => Refuse( change )
        };
    }
}

/// <summary>What happens to the session's save lifecycle.</summary>
internal abstract record SaveEvent
{
    /// <summary>The session changed at <paramref name="At"/>.</summary>
    internal sealed record Edited( long At ) : SaveEvent;

    /// <summary>A save started at <paramref name="At"/>; <paramref name="Forced"/> when it was asked for with every edit saved.</summary>
    internal sealed record Started( long At, bool Forced, TaskCompletionSource<WorkerNotice?>? Report = null ) : SaveEvent;

    /// <summary>An explicit save was asked for while one ran.</summary>
    internal sealed record ExplicitRequested( TaskCompletionSource<WorkerNotice?>? Report = null ) : SaveEvent;

    /// <summary>
    /// The save ended at <paramref name="At"/>. <paramref name="Covered"/> when it carried every edit made so far; <paramref name="Failure"/>
    /// the notice of a failed one.
    /// </summary>
    internal sealed record Completed( long At, bool Covered, WorkerNotice? Failure ) : SaveEvent;

    /// <summary>A session file's switch adopted another session.</summary>
    internal sealed record Adopted : SaveEvent;
}
