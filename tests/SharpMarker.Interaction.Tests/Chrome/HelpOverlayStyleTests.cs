using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class HelpOverlayStyleTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void OpenHelpReloadsStyleAndKeepsPointerFilteringAndScrollingGeometryTogether( bool quick )
    {
        var config = new AppConfig( );
        var s = Scenario.Start( config ).Command( quick ? "toggle_quick_help" : "toggle_help" );
        var original = s.App.Build( ).Single( node => node.Key.Owner == TestNodeNames.HelpRow && node.Key.Local == 1 );
        s.App.ApplyConfiguration( config with
        {
            Overlay = config.Overlay with { HelpFontSize = 20, HelpLineHeight = 40, HelpPadding = 12, HelpTextColor = "#ffeecc" }
        } );

        var nodes = s.App.Build( );
        var row = nodes.First( node => node.Key.Owner == TestNodeNames.HelpRow && node.Payload is WidgetVisual { Kind: WidgetKind.Command } );
        var panel = nodes.Single( node => node.Key.Owner == "help:panel" );
        Assert.Equal( 40, row.Bounds.Height );
        Assert.Equal( panel.Bounds.Left + 12, row.Bounds.Left );
        Assert.NotEqual( original.Bounds, row.Bounds );
        var visual = Assert.IsType<WidgetVisual>( row.Payload );
        Assert.Equal( new Rgba( 255, 238, 204 ), visual.HelpStyle!.TextColor );
        s.Move( row.Bounds.Center.X, row.Bounds.Center.Y );
        Assert.True( Assert.IsType<WidgetVisual>( s.App.Build( ).Single( node => node.Key == row.Key ).Payload ).Hovered );
        s.Press( row.Bounds.Center.X, row.Bounds.Center.Y ).Release( ).Key( TestKeys.PageDown );
        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        if ( !quick )
        {
            s.Text( "rectangle" );
            Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Rectangle" } );
        }

        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
    }

    [Theory]
    [InlineData( -1000f )]
    [InlineData( float.MaxValue )]
    public void ExtremeFiniteStyleValuesStayInsideSmallOutputs( float value )
    {
        var s = Scenario.Start( new AppConfig
        {
            Overlay = new( ) { HelpFontSize = value, HelpLineHeight = value, HelpPadding = value, HelpBorderWidth = value },
            Toolbar = new( ) { Enabled = false }
        }, size: new( 240, 160 ) ).Command( "toggle_help" );
        var nodes = s.App.Build( );
        Assert.All( nodes.Where( node => node.Key.Owner.StartsWith( TestNodeNames.Help, StringComparison.Ordinal ) ), node =>
        {
            Assert.True( float.IsFinite( node.Bounds.Width ) && float.IsFinite( node.Bounds.Height ) );
            Assert.True( node.Bounds.Width >= 0 && node.Bounds.Height >= 0 );
            Assert.InRange( node.Bounds.Right, 0, 240 );
            Assert.InRange( node.Bounds.Bottom, 0, 160 );
        } );
    }
}
