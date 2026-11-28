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

    private void Change( ConditionRefreshEvent change )
    {
        var previous = _stage.Active;
        _stage = _stage.After( change );
        if ( _stage.Active is { } active && active != previous )
        {
            var preceding = Work;
            Work = Task.Run( async ( ) =>
            {
                await preceding.ConfigureAwait( false );
                await active.Run( )
                    .ConfigureAwait( false );
            } );
        }
    }
}
