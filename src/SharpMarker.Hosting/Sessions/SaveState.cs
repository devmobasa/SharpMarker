using SharpMarker.Interaction.Operations;

namespace SharpMarker.Hosting;

/// <summary>
/// A save that failed at <paramref name="At"/>, and the notice it gave; the same failure again gives no new notice.
/// <paramref name="Count"/> is how many failed in a row since the wait between retries last started over, and
/// <paramref name="WaitsForChange"/> says that a retry is of no use until the drawing or the settings change.
/// </summary>
internal sealed record SaveFailure( long At, WorkerNotice Notice, int Count = 1, bool WaitsForChange = false )
{
    /// <summary>The failure after a change that may cure it, when it waited for one.</summary>
    internal SaveFailure Changed( ) => WaitsForChange ? this with { WaitsForChange = false } : this;

    /// <summary>The failure with the wait between retries started over.</summary>
    internal SaveFailure Restarted( ) => this with { Count = 0, WaitsForChange = false };
}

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

    /// <summary>
    /// The failure that <paramref name="completed"/> reports. <paramref name="changed"/> when the drawing or the settings changed after that
    /// save took them, so the change it would wait for is already there.
    /// </summary>
    private SaveFailure Failed( SaveEvent.Completed completed, WorkerNotice notice, bool changed )
    {
        if ( completed.NeedsChange )
        {
            return new( completed.At, notice, WaitsForChange: !changed );
        }

        return new( completed.At, notice, (Failure?.Count ?? 0) + 1 );
    }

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
            SaveEvent.Edited edited => new Dirty( edited.At, edited.At, Failure?.Changed( ) ),
            SaveEvent.Started { Forced: true } started => new InFlight( started.At, LastEditAt, null, false, Failure, started.Work )
            {
                Completion = started.Report
            },
            SaveEvent.Completed { Failure: { } notice } completed => this with { Failure = Failed( completed, notice, changed: false ) },
            SaveEvent.Completed => this,
            SaveEvent.RetryRestarted => this with { Failure = Failure?.Restarted( ) },
            SaveEvent.Adopted => new Clean( LastEditAt, null ),
            _ => Refuse( change )
        };
    }

    /// <summary>The edits made since <paramref name="FirstUnsavedAt"/> are not saved, and no save runs.</summary>
    internal sealed record Dirty( long FirstUnsavedAt, long LastEditAt, SaveFailure? Failure ) : SaveState( LastEditAt, Failure )
    {
        internal override SaveState After( SaveEvent change ) => change switch
        {
            SaveEvent.Edited edited => this with { LastEditAt = edited.At, Failure = Failure?.Changed( ) },
            SaveEvent.Started started => new InFlight( FirstUnsavedAt, LastEditAt, null, false, Failure, started.Work ) { Completion = started.Report },
            SaveEvent.Completed { Failure: { } notice } completed => this with { Failure = Failed( completed, notice, changed: false ) },
            SaveEvent.Completed => this,
            SaveEvent.RetryRestarted => this with { Failure = Failure?.Restarted( ) },
            SaveEvent.Adopted => new Clean( LastEditAt, null ),
            _ => Refuse( change )
        };
    }

    /// <summary>
    /// A save runs. <paramref name="FirstUnsavedAt"/> began the unsaved period it saves, which goes on if it fails.
    /// <paramref name="FirstEditSinceStart"/> is the first edit it does not carry, where the next period starts if it succeeds.
    /// <paramref name="ExplicitQueued"/> is an explicit save asked for meanwhile, which runs once it ends.
    /// </summary>
    internal sealed record InFlight( long FirstUnsavedAt, long LastEditAt, long? FirstEditSinceStart, bool ExplicitQueued, SaveFailure? Failure, Task Work )
        : SaveState( LastEditAt, Failure )
    {
        internal TaskCompletionSource<WorkerNotice?>? Completion { get; init; }

        internal TaskCompletionSource<WorkerNotice?>? QueuedCompletion { get; init; }

        /// <summary>The settings or the images changed since the save started, so it does not carry that change.</summary>
        internal bool RetryRestarted { get; init; }

        internal override SaveState After( SaveEvent change ) => change switch
        {
            SaveEvent.Edited edited => this with { LastEditAt = edited.At, FirstEditSinceStart = FirstEditSinceStart ?? edited.At },
            SaveEvent.ExplicitRequested requested => this with { ExplicitQueued = true, QueuedCompletion = QueuedCompletion ?? requested.Report },
            SaveEvent.Completed { Failure: { } notice } completed => new Dirty( FirstUnsavedAt, LastEditAt,
                Failed( completed, notice, FirstEditSinceStart is not null || RetryRestarted ) ),
            SaveEvent.Completed { Covered: true } => new Clean( LastEditAt, null ),
            SaveEvent.Completed completed => new Dirty( FirstEditSinceStart ?? completed.At, LastEditAt, null ),
            SaveEvent.RetryRestarted => this with { Failure = Failure?.Restarted( ), RetryRestarted = true },
            _ => Refuse( change )
        };
    }
}

/// <summary>What happens to the session's save lifecycle.</summary>
internal abstract record SaveEvent
{
    /// <summary>The session changed at <paramref name="At"/>.</summary>
    internal sealed record Edited( long At ) : SaveEvent;

    /// <summary>
    /// A save started at <paramref name="At"/> on <paramref name="Work"/>; <paramref name="Forced"/> when it was asked for with every edit saved.
    /// </summary>
    internal sealed record Started( long At, bool Forced, Task Work, TaskCompletionSource<WorkerNotice?>? Report = null ) : SaveEvent;

    /// <summary>An explicit save was asked for while one ran.</summary>
    internal sealed record ExplicitRequested( TaskCompletionSource<WorkerNotice?>? Report = null ) : SaveEvent;

    /// <summary>
    /// The save ended at <paramref name="At"/>. <paramref name="Covered"/> when it carried every edit made so far; <paramref name="Failure"/>
    /// the notice of a failed one, and <paramref name="NeedsChange"/> when the same drawing and settings would fail again whenever they are tried.
    /// </summary>
    internal sealed record Completed( long At, bool Covered, WorkerNotice? Failure, bool NeedsChange = false ) : SaveEvent;

    /// <summary>An explicit save, new settings or an installed image: the wait between retries starts over.</summary>
    internal sealed record RetryRestarted : SaveEvent;

    /// <summary>A session file's switch adopted another session.</summary>
    internal sealed record Adopted : SaveEvent;
}
