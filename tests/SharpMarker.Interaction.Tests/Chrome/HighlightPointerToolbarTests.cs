using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class HighlightPointerToolbarTests
{
    [Fact]
    public void AdvancedToolbarShowsTheThreePointersTogetherAndChecksHighlightWhenActive( )
    {
        var config = new AppConfig { Toolbar = new( ) { Layout = ToolbarLayout.Advanced } };
        var s = Scenario.Start( config, size: new( 1920, 1080 ) );
        var laser = PointerButton( s, "present.toggle-laser-pointer" );
        var spotlight = PointerButton( s, "present.toggle-spotlight" );
        var highlight = PointerButton( s, "present.toggle-highlight-pointer" );
        Assert.Equal( laser.Bounds.Right, spotlight.Bounds.Left );
        Assert.Equal( spotlight.Bounds.Right, highlight.Bounds.Left );
        Assert.False( Assert.IsType<WidgetVisual>( highlight.Payload ).Checked );

        var point = highlight.Bounds.Center;
        s.Press( point.X, point.Y ).Release( );

        var drawn = Assert.IsType<WidgetVisual>( PointerButton( s, "present.toggle-highlight-pointer" ).Payload );
        Assert.True( drawn.Checked );
        Assert.Equal( "tool.highlight-pointer", drawn.IconKey );
    }

    [Fact]
    public void AToolbarWithoutRoomForHighlightCanStillToggleItFromMore( )
    {
        var s = Scenario.Start( size: new( 960, 600 ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:present.toggle-highlight-pointer" );

        var more = Assert.Single( s.App.Build( ), node => node.Key.Owner == "toolbar:overflow" ).Bounds.Center;
        s.Press( more.X, more.Y ).Release( );
        var row = Assert.Single( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Highlight pointer", Checked: false } ).Bounds.Center;
        s.Press( row.X, row.Y ).Release( );

        Assert.Equal( PresentationMode.Highlight, s.App.PresentationMode );
    }

    private static DisplayNode PointerButton( Scenario s, string id ) => Assert.Single( s.App.Build( ), node => node.Key.Owner == "toolbar:" + id );
}
