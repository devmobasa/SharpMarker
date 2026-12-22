using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The long submenus of the canvas menu are cut into groups of a few rows, and Presentation keeps its rare rows one step further in.</summary>
public sealed class MenuGroupTests
{
    private const int LongestGroup = 8;

    [Theory]
    [InlineData( "root" )]
    [InlineData( "tool" )]
    [InlineData( "selection" )]
    [InlineData( "present" )]
    [InlineData( "view" )]
    [InlineData( "record" )]
    [InlineData( "share" )]
    public void NoGroupOfAMenuIsLongerThanEightRows( string pane )
    {
        var groups = Groups( pane );

        Assert.All( groups, group => Assert.InRange( group.Length, 1, LongestGroup ) );
        Assert.Contains( groups, group => group.Length > 1 );
    }

    [Theory]
    [InlineData( "tool", 25 )]
    [InlineData( "selection", 18 )]
    [InlineData( "share", 21 )]
    public void GroupingAMenuKeepsEveryRowOnce( string pane, int count )
    {
        var commands = Commands( pane );

        Assert.Equal( count, commands.Length );
        Assert.Equal( commands.Length, commands.Distinct( ).Count( ) );
    }

    [Fact]
    public void PresentationAndItsTwoSubmenusHoldEveryRowOnce( )
    {
        var commands = Commands( "present" )
            .Concat( Commands( "view" ) )
            .Concat( Commands( "record" ) )
            .ToArray( );

        Assert.Equal( 28, commands.Length );
        Assert.Equal( commands.Length, commands.Distinct( ).Count( ) );
    }

    [Theory]
    [InlineData( "View", "Hide status bar" )]
    [InlineData( "Recording and replay", "Record screen" )]
    public void ASubmenuOfPresentationOpensInItsPlaceAndLeftGoesBack( string caption, string expected )
    {
        var s = Scenario.Start( size: new( 1280, 1000 ) );
        s.Command( CommandNames.OpenSelectionProperties );
        Click( s, "Presentation" );

        Click( s, caption );
        Assert.Contains( Rows( s ), row => row.Label.StartsWith( expected, StringComparison.Ordinal ) );

        s.Key( TestKeys.Left );
        Assert.Equal( caption, Rows( s ).Last( row => row.Focused ).Label );
    }

    private static MenuEntry[][] Groups( string pane )
    {
        var groups = new List<List<MenuEntry>> { new( ) };

        foreach ( var entry in MenuEntries.For( pane, UiText.English.Menus ) )
        {
            if ( entry.Actionable )
            {
                groups[^1].Add( entry );
            }
            else
            {
                groups.Add( [] );
            }
        }

        return [.. groups.Select( group => group.ToArray( ) )];
    }

    private static string[] Commands( string pane ) =>
        [.. MenuEntries.For( pane, UiText.English.Menus ).Select( entry => entry.Command ).OfType<string>( )];

    private static WidgetVisual[] Rows( Scenario s ) =>
        [.. s.App.Build( ).Where( node => node.Key.Owner == TestNodeNames.MenuRow ).Select( node => node.Payload ).OfType<WidgetVisual>( )];

    private static void Click( Scenario s, string label )
    {
        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual visual && visual.Label == label );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );
    }
}
