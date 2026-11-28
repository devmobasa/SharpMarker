namespace SharpMarker.Interaction.Tests;

public sealed class PresentationModeTests
{
    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        PresentationMode[] modes = [PresentationMode.None, PresentationMode.Laser, PresentationMode.Spotlight, PresentationMode.Highlight];
        PresentationModeEvent[] events =
        [
            new PresentationModeEvent.Cleared( ),
            new PresentationModeEvent.Toggled( PresentationMode.None ),
            new PresentationModeEvent.Toggled( PresentationMode.Laser ),
            new PresentationModeEvent.Toggled( PresentationMode.Spotlight ),
            new PresentationModeEvent.Toggled( PresentationMode.Highlight )
        ];
        int[][] expected =
        [
            [0, 0, 1, 2, 3],
            [0, 0, 0, 2, 3],
            [0, 0, 1, 0, 3],
            [0, 0, 1, 2, 0]
        ];

        Assert.Equal( modes, Enum.GetValues<PresentationMode>( ) );
        var eventType = typeof( PresentationModeEvent );
        var eventTypes = eventType.Assembly
            .GetTypes( )
            .Where( type => type != eventType && eventType.IsAssignableFrom( type ) )
            .OrderBy( type => type.FullName, StringComparer.Ordinal );

        var coveredTypes = events
            .Select( change => change.GetType( ) )
            .Distinct( )
            .OrderBy( type => type.FullName, StringComparer.Ordinal );

        Assert.Equal( eventTypes, coveredTypes );

        for ( var row = 0; row < modes.Length; row++ )
        {
            for ( var column = 0; column < events.Length; column++ )
            {
                Assert.Equal( modes[expected[row][column]], PresentationModeEvent.After( modes[row], events[column] ) );
            }
        }
    }
}
