namespace SharpMarker.App.Tests;

public sealed class ConditionRefreshStageTests
{
    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        var first = new ConditionRefreshJob( 1, ( ) => Task.CompletedTask );
        var next = first with { Revision = 2 };
        var latest = first with { Revision = 3 };
        var idle = ConditionRefreshStage.Idle;
        var closed = ConditionRefreshStage.Closed;
        var running = new ConditionRefreshStage.Running( first );
        var queued = new ConditionRefreshStage.Queued( first, next );
        ConditionRefreshStage[] states = [idle, running, queued, closed];
        ConditionRefreshEvent[] events =
        [
            new ConditionRefreshEvent.Requested( latest ),
            new ConditionRefreshEvent.Completed( 1 ),
            new ConditionRefreshEvent.Completed( 9 ),
            new ConditionRefreshEvent.Invalidated( ),
            new ConditionRefreshEvent.Closed( )
        ];
        ConditionRefreshStage[][] expected =
        [
            [new ConditionRefreshStage.Running( latest ), idle, idle, idle, closed],
            [new ConditionRefreshStage.Queued( first, latest ), idle, running, running, closed],
            [new ConditionRefreshStage.Queued( first, latest ), new ConditionRefreshStage.Running( next ), queued, running, closed],
            [closed, closed, closed, closed, closed]
        ];

        for ( var state = 0; state < states.Length; state++ )
        {
            for ( var change = 0; change < events.Length; change++ )
            {
                Assert.Equal( expected[state][change], states[state].After( events[change] ) );
            }
        }

        Assert.Equal( 4, typeof( ConditionRefreshStage ).GetNestedTypes( System.Reflection.BindingFlags.NonPublic )
            .Count( type => type.IsAssignableTo( typeof( ConditionRefreshStage ) ) ) );
        Assert.Equal( 4, typeof( ConditionRefreshEvent ).GetNestedTypes( System.Reflection.BindingFlags.NonPublic ).Length );
    }
}
