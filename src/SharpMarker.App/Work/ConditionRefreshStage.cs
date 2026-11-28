namespace SharpMarker.App;

internal sealed record ConditionRefreshJob( long Revision, Func<Task> Run );

/// <summary>One worker and, at most, the latest observation that must run after it. Only the owner advances this stage.</summary>
internal abstract record ConditionRefreshStage
{
    internal static readonly ConditionRefreshStage Idle = new Ready( );

    internal static readonly ConditionRefreshStage Closed = new Ended( );

    internal ConditionRefreshJob? Active => this switch
    {
        Running running => running.Job,
        Queued queued => queued.Job,
        _ => null
    };

    internal ConditionRefreshStage After( ConditionRefreshEvent change ) => (this, change) switch
    {
        (Ended, _ ) => this,
        (_, ConditionRefreshEvent.Closed ) => Closed,
        (Ready, ConditionRefreshEvent.Requested requested ) => new Running( requested.Job ),
        (Running running, ConditionRefreshEvent.Requested requested ) => new Queued( running.Job, requested.Job ),
        (Queued queued, ConditionRefreshEvent.Requested requested ) => queued with { Next = requested.Job },
        (Queued queued, ConditionRefreshEvent.Completed completed ) when queued.Job.Revision == completed.Revision => new Running( queued.Next ),
        (Running running, ConditionRefreshEvent.Completed completed ) when running.Job.Revision == completed.Revision => Idle,
        (Queued queued, ConditionRefreshEvent.Invalidated ) => new Running( queued.Job ),
        _ => this
    };

    private sealed record Ready : ConditionRefreshStage;

    private sealed record Ended : ConditionRefreshStage;

    internal sealed record Running( ConditionRefreshJob Job ) : ConditionRefreshStage;

    internal sealed record Queued( ConditionRefreshJob Job, ConditionRefreshJob Next ) : ConditionRefreshStage;
}

internal abstract record ConditionRefreshEvent
{
    internal sealed record Requested( ConditionRefreshJob Job ) : ConditionRefreshEvent;

    internal sealed record Completed( long Revision ) : ConditionRefreshEvent;

    internal sealed record Invalidated : ConditionRefreshEvent;

    internal sealed record Closed : ConditionRefreshEvent;
}
