using System.Runtime.ExceptionServices;

namespace SharpMarker.App;

/// <summary>Owner-thread refresh admission and generations; workers read captured values and post their stamped completion.</summary>
internal sealed class ConditionRefresh( Task startup )
{
    private ConditionRefreshStage _stage = ConditionRefreshStage.Idle;

    private long _revision;

    internal Task Work { get; private set; } = startup;

    internal bool Request( Func<long, Task> run )
    {
        if ( _stage == ConditionRefreshStage.Closed )
        {
            return false;
        }

        var revision = Advance( );
        Change( new ConditionRefreshEvent.Requested( new( revision, ( ) => run( revision ) ) ) );

        return true;
    }

    internal bool Complete( long revision )
    {
        var accepted = _stage.Active?.Revision == revision && revision == _revision;
        Change( new ConditionRefreshEvent.Completed( revision ) );

        return accepted;
    }

    internal void Invalidate( )
    {
        Advance( );
        Change( new ConditionRefreshEvent.Invalidated( ) );
    }

    internal void Close( )
    {
        Invalidate( );
        Change( new ConditionRefreshEvent.Closed( ) );
    }

    internal void Join( Task work ) => Work = Task.WhenAll( Work, work );

    private long Advance( ) => ++_revision;

    /// <summary>
    /// Runs a job once the work before it has ended. Work that failed, such as the startup scan, does not stop it; the failure is passed on
    /// after the job, together with the job's own when it fails too, so whoever waits for the work, as shutdown does, sees every one.
    /// </summary>
    private static async Task RunAfterAsync( Task preceding, ConditionRefreshJob active )
    {
        await Task.WhenAny( preceding )
            .ConfigureAwait( false );

        try
        {
            await active.Run( )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( preceding.Exception is { } earlier )
        {
            throw new AggregateException( [.. earlier.InnerExceptions, error] );
        }

        // All of them: work joined from several tasks can hold more than one failure, and awaiting it would pass on only the first.
        if ( preceding.Exception is { } failed )
        {
            ExceptionDispatchInfo.Throw( failed.InnerExceptions.Count == 1 ? failed.InnerExceptions[0] : failed );
        }

        await preceding.ConfigureAwait( false );
    }

    private void Change( ConditionRefreshEvent change )
    {
        var previous = _stage.Active;
        _stage = _stage.After( change );
        if ( _stage.Active is { } active && active != previous )
        {
            var preceding = Work;
            Work = Task.Run( ( ) => RunAfterAsync( preceding, active ) );
        }
    }
}
