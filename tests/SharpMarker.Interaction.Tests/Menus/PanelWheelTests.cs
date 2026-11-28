using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PanelWheelTests
{
    [Theory]
    [InlineData( CommandNames.OpenCommandPalette, TestNodeNames.Palette, TestKeys.Home, -3f )]
    [InlineData( CommandNames.OpenSelectionProperties, TestNodeNames.Menu, TestKeys.Home, -3f )]
    [InlineData( CommandNames.ToggleHelp, TestNodeNames.Help, TestKeys.Home, -3f )]
    [InlineData( CommandNames.ToggleSceneList, TestNodeNames.BoardsCard, TestKeys.End, 3f )]
    [InlineData( CommandNames.OpenSessionPanel, "sessions", TestKeys.ArrowUp, -3f )]
    public void WheelMovesKeyboardFocusIntoTheVisibleRowsWithoutSnappingBack( string command, string owner, string key, float steps )
    {
        var scenario = Scenario.Start( size: new( 400, 400 ) );
        for ( var i = 0; i < 20; i++ )
        {
            scenario.Command( CommandNames.NewScene );
        }

        scenario.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true, Recent: Enumerable
            .Range( 0, 20 )
            .Select( i => new RecentSessionItem( $"Recent {i}", $"token{i}" ) )
            .ToImmutableArray( ) ) );

        scenario
            .Command( command )
            .Key( key );

        scenario.App.SettleVisualTransitions( );
        var initial = Rows( scenario, owner );
        Assert.NotEmpty( initial );
        var point = initial[0].Bounds.Center;
        scenario.Send( new Scrolled( 1, point, ScrollAxis.Vertical, steps, ScrollSource.Wheel, Modifiers.None ) );
        var scrolled = Rows( scenario, owner );
        Assert.NotEqual( initial.Select( node => node.Key ), scrolled.Select( node => node.Key ) );
        Assert.Contains( scrolled, node => node.Payload is WidgetVisual { Focused: true } );
        scenario.Key( TestKeys.Enter );
        Assert.DoesNotContain( scenario.Effects, effect => effect is Exit );
    }

    private static DisplayNode[] Rows( Scenario scenario, string owner ) =>
        scenario
            .App.Build( )
            .Where( node => node.Key.Owner == (owner.Contains( ':', StringComparison.Ordinal ) ? owner : owner + ":row") )
            .ToArray( );
}
