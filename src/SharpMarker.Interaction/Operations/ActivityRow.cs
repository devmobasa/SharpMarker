namespace SharpMarker.Interaction.Operations;

/// <summary>What happens to an activity row.</summary>
internal enum ActivityChange
{
    /// <summary>Its operation ended, done.</summary>
    Done,

    /// <summary>Its operation ended, failed or timed out.</summary>
    Failed,

    /// <summary>Its operation ended, cancelled, replaced or dropped by a hide.</summary>
    Cancelled,

    /// <summary>While its completion was dispatched, a publication it asked for was refused.</summary>
    PublicationRefused,

    /// <summary>Its completion's document waits for publication, as a redaction paste waits for a freeze.</summary>
    AwaitingPublication
}

/// <summary>
/// The one transition of an activity row's <see cref="ActivityState"/>. A running row ends, and a cancelled one stays as the user left
/// it, however its worker's stop ends. A done row its completion's dispatch refuses fails, and the latest refusal says why; a done row
/// whose document waits for publication runs again until it is published or rejected. Any other pair is ignored rather than thrown,
/// since a late or repeated change reaches rows on the owner thread.
/// </summary>
internal static class ActivityRow
{
    /// <summary>The state a change moves a row to, or null when the row does not take it.</summary>
    internal static ActivityState? After( this ActivityState state, ActivityChange change ) => (state, change) switch
    {
        (ActivityState.Running, ActivityChange.Done ) => ActivityState.Done,
        (ActivityState.Running, ActivityChange.Failed ) => ActivityState.Failed,
        (ActivityState.Running, ActivityChange.Cancelled ) => ActivityState.Cancelled,
        (ActivityState.Done or ActivityState.Failed, ActivityChange.PublicationRefused ) => ActivityState.Failed,
        (ActivityState.Done, ActivityChange.AwaitingPublication ) => ActivityState.Running,
        _ => null
    };
}
