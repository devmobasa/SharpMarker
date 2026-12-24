using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class HelpPresentationTests
{

    [Fact]
    public void HelpFooterTouchesTheLastVisibleRowOnANarrowViewport( )
    {
        var scenario = Scenario
            .Start( size: new( 400, 600 ) )
            .Command( CommandNames.ToggleHelp );

        var nodes = scenario.App.Build( );
        var rows = nodes
            .Where( node => node.Key.Owner == TestNodeNames.HelpRow )
            .ToArray( );

        Assert.NotEmpty( rows );
        Assert.Equal( rows.Max( node => node.Bounds.Bottom ), nodes.Single( node => node.Key.Owner == "help:footer" )
            .Bounds.Top );
    }

    [Fact]
    public void HelpGroupsShortcutsUnderCategoryHeadingsAndFiltersAsItIsTyped( )
    {
        var s = Scenario
            .Start( size: new( 1280, 1600 ) )
            .Command( CommandNames.ToggleHelp );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Keyboard help", Detail: "Type to filter" } );
        var rows = HelpRows( s );
        Assert.Equal( "Tools", rows[0].Label );
        Assert.Equal( WidgetKind.SectionHeader, rows[0].Kind );
        Assert.DoesNotContain( rows, row => row.Label.Contains( " · ", StringComparison.Ordinal ) );

        s.Text( "toolbar" );

        rows = HelpRows( s );
        Assert.Equal( "Toolbar", rows[0].Label );
        Assert.Contains( rows, row => row is { Label: "Toggle toolbar", Shortcut: "F9 / Shift+F9" } );
        Assert.All( rows.Skip( 1 ), row => Assert.Equal( WidgetKind.Command, row.Kind ) );

        s.Key( TestKeys.F1 );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );

        static WidgetVisual[] HelpRows( Scenario s ) =>
        [
            .. s
                .App.Build( )
                .Where( node => node.Key.Owner == TestNodeNames.HelpRow )
                .Select( node => Assert.IsType<WidgetVisual>( node.Payload ) )
        ];
    }
}
