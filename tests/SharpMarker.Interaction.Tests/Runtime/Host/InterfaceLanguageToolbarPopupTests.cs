using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SharpMarker.Interaction.Names;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

public sealed class InterfaceLanguageToolbarPopupTests
{
    [Theory]
    [InlineData( StatusBarItem.ActiveOutput, "Active output" )]
    [InlineData( StatusBarItem.SelectionInfo, "Selection info" )]
    [InlineData( StatusBarItem.Board, "Board" )]
    [InlineData( StatusBarItem.Page, "Page" )]
    [InlineData( StatusBarItem.Color, "Colour" )]
    [InlineData( StatusBarItem.Tool, "Tool" )]
    [InlineData( StatusBarItem.Size, "Size" )]
    [InlineData( StatusBarItem.ContextIndicators, "Context indicators" )]
    [InlineData( StatusBarItem.ToolbarHint, "Toolbar hint" )]
    [InlineData( StatusBarItem.Help, "Help" )]
    [InlineData( StatusBarItem.About, "About" )]
    public void StatusBarPopupUsesSelectedCaptionsForEveryItem( StatusBarItem id, string caption )
    {
        var s = Scenario.Start( uiText: PseudoLocale.Text );
        s.App.Widgets.OpenToolbarMenu( StatusBarNames.Pane, new( 300, 100, 350, 130 ) );
        var nodes = s.App.Build( );
        var item = StatusBarNames.Items.Single( option => option.Item == id );
        var node = Assert.Single( nodes, node => node.Key.Owner == "toolbar-popup:" + item.Key );
        var visual = Assert.IsType<WidgetVisual>( node.Payload );
        Assert.Equal( PseudoLocale.Expand( caption ), visual.Label );
    }

    [Theory]
    [InlineData( TokenNames.Layout )]
    [InlineData( TokenNames.Customize )]
    [InlineData( TokenNames.Settings )]
    public void OtherToolbarPanesDoNotReadCanonicalLayoutOrGroupCaptionsDirectly( string pane )
    {
        var s = Scenario.Start( uiText: PseudoLocale.Text );
        s.App.Widgets.OpenToolbarMenu( pane, new( 300, 100, 350, 130 ) );
        var labels = s.App.Build( ).Select( node => node.Payload ).OfType<WidgetVisual>( ).Select( visual => visual.Label ).ToArray( );
        Assert.NotEmpty( labels );
        Assert.DoesNotContain( labels, label => label is "Simple" or "Regular" or "Advanced" or "Tools" or "History" or "Window" );
    }
}
