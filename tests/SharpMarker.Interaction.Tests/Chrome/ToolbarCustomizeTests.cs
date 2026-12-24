using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Customize lists what the toolbar shows, in the toolbar's order, and every change shows on both at once.</summary>
public sealed class ToolbarCustomizeTests
{
    /// <summary>The toolbar has a way into the palette for people who do not know its key, which its tooltip then teaches.</summary>
    [Fact]
    public void TheToolbarOpensThePalette( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var button = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Open command palette…" } );

        var center = button.Bounds.Center;
        s.Move( center.X, center.Y ).Advance( 1_000 );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: { } text } && text.Contains( "Ctrl+K", StringComparison.Ordinal ) );

        s.Press( center.X, center.Y ).Release( );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Fact]
    public void TheListHoldsEveryLayoutsItemsInToolbarOrderUnderGroupHeadings( )
    {
        var s = Customize( );
        var nodes = s.App.Build( );

        Assert.Equal( [
            "tool.select", "tool.pen", "tool.shape-pen", "tool.highlighter", "tool.callout", "tool.stamp", "tool.eraser", "present.toggle-laser-pointer",
            "present.toggle-spotlight", "present.toggle-highlight-pointer", "tool.line", "tool.arrow", "tool.rectangle", "tool.ellipse", "tool.polygon",
            "tool.redaction", "tool.text",
            "tool.sticky-note", "edit.undo", "edit.redo", "share.capture-clipboard-region", "input.open-command-palette",
            "toolbar.cycle-toolbar-display", "app.exit"
        ], Rows( nodes ) );

        Assert.Equal( ["Tools", "History", "Window"], nodes
            .Where( node => node.Key.Owner.StartsWith( "toolbar-popup:group:", StringComparison.Ordinal ) )
            .OrderBy( node => node.Bounds.Top )
            .Select( node => Assert.IsType<WidgetVisual>( node.Payload )
                .Label ) );

        Assert.Equal( "Shapes", Visual( nodes, "show:tool.polygon" )
            .Label );

        Assert.False( Visual( nodes, "earlier:tool.select" )
            .Enabled );

        Assert.False( Visual( nodes, "later:tool.sticky-note" )
            .Enabled );

        Assert.False( Visual( nodes, "restore" )
            .Enabled );
    }

    [Fact]
    public void MovingAnItemLaterMovesItsRowAndItsToolbarButton( )
    {
        var s = Customize( );

        Click( s, "later:tool.pen" );

        var nodes = s.App.Build( );
        Assert.Equal( ["tool.select", "tool.shape-pen", "tool.pen"], Rows( nodes )
            .Take( 3 ) );

        Assert.Equal( ["tool.select", "tool.shape-pen", "tool.pen"], Toolbar( nodes )
            .Take( 3 ) );

        Assert.True( Visual( nodes, "restore" )
            .Enabled );

        Assert.Contains( s.Effects, effect => effect is SaveToolbar );
    }

    [Fact]
    public void HidingUndoTakesItOffTheToolbarAndIntoMore( )
    {
        var s = Customize( );

        Click( s, "cell:edit.undo:Regular" );

        var nodes = s.App.Build( );
        Assert.False( Visual( nodes, "cell:edit.undo:Regular" )
            .Checked );

        Assert.DoesNotContain( "edit.undo", Toolbar( nodes ) );
        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape );

        s.App.OpenToolbarMenu( "overflow", new( 900, 50, 940, 84 ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:edit.undo" );
    }

    [Fact]
    public void RestoreShowsEveryItemInItsBuiltInOrder( )
    {
        var s = Customize( new ToolbarConfig { HiddenItems = ["tool.line"], ItemOrder = ["tool.text", "tool.select"] } );
        Assert.Equal( "tool.text", Rows( s.App.Build( ) )
            .First( ) );

        Click( s, "restore" );

        Assert.Empty( s.App.State.Toolbar.HiddenItems );
        Assert.Empty( s.App.State.Toolbar.ItemOrder );
        Assert.Equal( ["tool.select", "tool.pen"], Toolbar( s.App.Build( ) )
            .Take( 2 ) );
    }

    [Fact]
    public void AChangeFarDownTheListKeepsItsScrollPosition( )
    {
        var s = Customize( size: new( 1280, 420 ) );
        s.Move( 1150, 300 );
        for ( var step = 0; step < 30; step++ )
        {
            s.Scroll( -1 );
        }

        var exit = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:show:app.exit" ).Bounds;

        Click( s, "show:app.exit" );

        Assert.Equal( exit, s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:show:app.exit" )
            .Bounds );
    }

    [Fact]
    public void DraggingARowsHandleMovesItWhereTheLineShows( )
    {
        var s = Customize( );
        var nodes = s.App.Build( );
        var handle = nodes.Single( node => node.Key.Owner == "toolbar-popup:drag:tool.pen" ).Bounds.Center;

        var line = nodes.Single( node => node.Key.Owner == "toolbar-popup:show:tool.line" ).Bounds;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X, line.Center.Y + 4 );

        var drop = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:drop" ).Bounds;

        Assert.Equal( line.Bottom, drop.Center.Y );

        s.Release( );

        // The list includes Advanced controls. The Regular toolbar omits Stamp and Spotlight from this portion of the list.
        var order = Rows( s.App.Build( ) )
            .Where( id => id is not ("tool.stamp" or "present.toggle-spotlight") )
            .ToArray( );

        Assert.Equal( [
            "tool.select", "tool.shape-pen", "tool.highlighter", "tool.callout", "tool.eraser", "present.toggle-laser-pointer",
            "present.toggle-highlight-pointer", "tool.line", "tool.pen", "tool.arrow"
        ], order.Take( 10 ) );

        Assert.Equal( order.Take( 10 ), Toolbar( s.App.Build( ) )
            .Take( 10 ) );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:drop" );
    }

    [Fact]
    public void EscapeDropsTheDraggedRowWhereItWas( )
    {
        var s = Customize( );
        var nodes = s.App.Build( );
        var handle = nodes.Single( node => node.Key.Owner == "toolbar-popup:drag:tool.select" ).Bounds.Center;

        var text = nodes.Single( node => node.Key.Owner == "toolbar-popup:show:tool.text" ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X, text.Y + 4 )
            .Key( TestKeys.Escape )
            .Release( );

        Assert.Equal( "tool.select", Rows( s.App.Build( ) )
            .First( ) );

        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Empty( s.App.State.Toolbar.ItemOrder );
    }

    private static Scenario Customize( ToolbarConfig? toolbar = null, Size2? size = null )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = toolbar ?? new( ) }, size: size ?? new( 1920, 1080 ) );
        s.App.OpenToolbarMenu( "customize", new( 1000, 50, 1040, 84 ) );

        return s;
    }

    private static void Click( Scenario s, string id )
    {
        var center = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:" + id ).Bounds.Center;

        s
            .Press( center.X, center.Y )
            .Release( );
    }

    private static string[] Rows( IEnumerable<DisplayNode> nodes ) =>
    [
        .. nodes
            .Where( node => node.Key.Owner.StartsWith( "toolbar-popup:show:", StringComparison.Ordinal ) )
            .OrderBy( node => node.Bounds.Top )
            .Select( node => node.Key.Owner["toolbar-popup:show:".Length..] )
    ];

    /// <summary>The icon row's buttons after the grip, left to right.</summary>
    private static string[] Toolbar( IEnumerable<DisplayNode> nodes )
    {
        var grip = nodes.Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds;

        return
        [
            .. nodes
                .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) &&
                                node.Bounds.Top == grip.Top &&
                                node.Bounds.Left > grip.Left &&
                                node.Payload is WidgetVisual { Kind: WidgetKind.Toggle or WidgetKind.Button } )
                .OrderBy( node => node.Bounds.Left )
                .Select( node => node.Key.Owner["toolbar:".Length..] )
        ];
    }

    private static WidgetVisual Visual( IEnumerable<DisplayNode> nodes, string id ) =>
        Assert.IsType<WidgetVisual>( nodes.Single( node => node.Key.Owner == "toolbar-popup:" + id )
            .Payload );
}
