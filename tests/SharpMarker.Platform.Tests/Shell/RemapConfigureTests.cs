using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

public sealed class RemapConfigureTests
{
    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        RemapConfigure[] states = [new RemapConfigure.Idle( ), new RemapConfigure.Waiting( 10 )];
        RemapConfigureEvent[] changes = [new RemapConfigureEvent.Remapped( 20 ), new RemapConfigureEvent.Ended( )];
        RemapConfigure[][] expected =
        [
            [new RemapConfigure.Waiting( 20 ), new RemapConfigure.Idle( )],
            [new RemapConfigure.Waiting( 20 ), new RemapConfigure.Idle( )]
        ];

        var cases = typeof( RemapConfigure ).GetNestedTypes( System.Reflection.BindingFlags.NonPublic );
        Assert.Equal( cases.OrderBy( type => type.Name ), states.Select( state => state.GetType( ) ).OrderBy( type => type.Name ) );
        var events = typeof( RemapConfigureEvent ).GetNestedTypes( System.Reflection.BindingFlags.NonPublic );
        Assert.Equal( events.OrderBy( type => type.Name ), changes.Select( change => change.GetType( ) ).OrderBy( type => type.Name ) );
        for ( var row = 0; row < states.Length; row++ )
        {
            Assert.Equal( expected[row], changes.Select( change => RemapConfigure.After( states[row], change ) ) );
        }
    }
}
