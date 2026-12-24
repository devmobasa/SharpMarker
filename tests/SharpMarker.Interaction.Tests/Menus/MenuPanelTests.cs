using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The canvas menu in the panel language, opened by a real right-click: header, icon column, summaries, badges and submenus.</summary>
public sealed class MenuPanelTests
{
    [Fact]
    public void TheRootHeaderNamesTheSceneAndRowsSeparateTheirSummaryFromTheLabel( )
    {
        var s = Menu( )
            .Command( CommandNames.ZoomIn );

        var nodes = s.App.Build( );
        Assert.Contains( nodes,
            node => node.Key.Owner == "menu:summary" && node.Payload is WidgetVisual { Kind: WidgetKind.PanelHeader, Label: "Page 1", Detail: "Pen" } );

        var tool = Row( s, "Tool" );
        Assert.Equal( "Pen", tool.Detail );
        Assert.True( tool.Opens );
        Assert.Equal( "tool.pen", tool.IconKey );
        Assert.Null( tool.Shortcut );

        // Selection has its own dashed-frame icon even while the Select tool shows the plain arrow.
        var select = Scenario
            .Start( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Equal( "tool.select", Row( select, "Tool" )
            .IconKey );

        Assert.Equal( "menu.selection", Row( select, "Selection" )
            .IconKey );
    }

    [Fact]
    public void TheToolSummaryAgreesWithTheHeaderForThePixelEraser( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EraserModePixel )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Equal( "Pixel eraser", Row( s, "Tool" )
            .Detail );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "menu:summary" && node.Payload is WidgetVisual { Detail: "Pixel eraser" } );
    }

    [Fact]
    public void BadgesShowOneChordAndCommandRowsHaveNoSummary( )
    {
        var s = Menu( );
        var redo = Row( s, "Redo" );
        Assert.Equal( "Ctrl+Shift+Z", redo.Shortcut );
        Assert.False( redo.Opens );
        Assert.Null( redo.Detail );
        Assert.Equal( "history.redo", redo.IconKey );
    }

    [Fact]
    public void ClearDrawingsStaysDestructiveAndEveryRootRowSharesTheIconColumn( )
    {
        var s = Menu( size: new( 800, 900 ) );
        Assert.True( Row( s, "Clear drawings" )
            .Destructive );

        var rows = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow )
            .Select( node => ( WidgetVisual ) node.Payload )
            .ToArray( );

        Assert.All( rows.Where( row => row.Kind == WidgetKind.Command ), row =>
        {
            Assert.Equal( WidgetLook.Action, row.Look );
            Assert.NotNull( row.IconKey );
        } );

        Assert.All( rows.Where( row => row.Kind == WidgetKind.Separator ), row => Assert.Equal( WidgetLook.Action, row.Look ) );
    }

    [Fact]
    public void ASubmenuOpensBesideTheMenuWhichKeepsItsHeaderAndItsRowLit( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var background = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Opens: true, Label: "Board" } ).Bounds.Center;

        s
            .Press( background.X, background.Y )
            .Release( );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "menu:summary" && node.Payload is WidgetVisual { Label: "Page 1" } );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "menu:submenu" );
        Assert.Equal( "Whiteboard", Row( s, "Board" )
            .Detail );

        Assert.True( Row( s, "Board" )
            .Hovered );

        var chosen = Row( s, s.App.Commands.Get( CommandNames.ToggleWhiteboard )
            .Label );

        Assert.True( chosen.Checked );
        Assert.Null( chosen.IconKey );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Look: WidgetLook.Back } );

        s.Key( TestKeys.Left );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "menu:submenu" );
        Assert.True( Row( s, "Board" )
            .Focused );
    }

    private static Scenario Menu( Size2? size = null ) =>
        Scenario
            .Start( size: size )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

    private static WidgetVisual Row( Scenario s, string label ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.MenuRow )
        .Select( node => ( WidgetVisual ) node.Payload )
        .Single( row => row.Label == label );
}
