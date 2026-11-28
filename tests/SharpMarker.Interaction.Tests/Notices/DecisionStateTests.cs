using SharpMarker.Config;
using SharpMarker.Interaction.Notices;

namespace SharpMarker.Interaction.Tests;

public sealed class DecisionStateTests
{
    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        DecisionState[] states =
        [
            new DecisionShowing( ), new DecisionConfirming( 1 ), new DecisionDeferred( DecisionLater.UntilNextOpening ), new DecisionGone( ),
            new DecisionDeferred( DecisionLater.UntilRestart ), new DecisionDeferred( DecisionLater.UntilChanged )
        ];
        DecisionEvent[] events =
        [
            new DecisionEvent.ConfirmedRequested( 1 ), new DecisionEvent.Kept( ), new DecisionEvent.Deferred( DecisionLater.UntilNextOpening ),
            new DecisionEvent.Reopened( ), new DecisionEvent.Opened( ), new DecisionEvent.Changed( ), new DecisionEvent.Answered( ),
            new DecisionEvent.Removed( ), new DecisionEvent.Found( )
        ];
        int[][] expected =
        [
            [1, 0, 2, 0, 0, 0, 3, 3, 0],
            [1, 0, 2, 1, 1, 0, 3, 3, 1],
            [2, 2, 2, 0, 0, 2, 3, 3, 2],
            [3, 3, 3, 3, 3, 3, 3, 3, 0],
            [4, 4, 4, 0, 4, 4, 3, 3, 4],
            [5, 5, 5, 0, 5, 0, 3, 3, 5]
        ];

        Assert.Equal( 4, typeof( DecisionState ).Assembly.GetTypes( ).Count( type => type.BaseType == typeof( DecisionState ) ) );
        Assert.Equal( events.Length, typeof( DecisionEvent ).GetNestedTypes( System.Reflection.BindingFlags.NonPublic ).Length );

        for ( var state = 0; state < states.Length; state++ )
        {
            for ( var change = 0; change < events.Length; change++ )
            {
                Assert.Equal( states[expected[state][change]], DecisionState.After( states[state], events[change] ) );
            }
        }
    }
}
