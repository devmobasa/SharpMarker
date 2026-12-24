using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The canvas menu's submenus open beside it instead of in its place: on the right when they fit, else on the left, level with the row
/// that opened them, and over most of the menu with a Back row only when neither side has room. A pointer that rests on a pane row for
/// 200 ms opens its submenu, and a move toward the open submenu across other rows keeps it. Right, Enter and Space open a submenu and
/// move into it; Left and Escape close it.
/// </summary>
public sealed class MenuCascadeTests
{
    private static readonly Size2 Wide = new( 1920, 1080 );

    [Fact]
    public void ASubmenuOpensOnTheRightLevelWithItsRow( )
    {
        // Leave room below for the Tool catalogue, including the style cycles; this case isolates row alignment.
        var s = Menu( Wide, new( 300, 90 ) );
        var menu = Panel( s );
        Click( s, "Tool" );

        var sub = Submenu( s );
        Assert.Equal( menu, Panel( s ) );
        Assert.Equal( menu.Right + 4, sub.Left );
        Assert.Equal( RowBounds( s, "Tool" )
            .Top, sub.Top + 8 );

        Assert.Equal( RowBounds( s, "Tool" )
            .Top, RowBounds( s, s.App.Commands.Get( CommandNames.EnterSelectMode )
                .Label )
            .Top );

        Assert.Contains( Rows( s ), row => row.Label == "Undo" );
    }

    [Fact]
    public void NearTheRightEdgeItOpensOnTheLeft( )
    {
        // Leave room below for the expanded Share catalogue; this case isolates placement to the left.
        var s = Menu( new( 1920, 1200 ), new( 1800, 30 ) );
        Click( s, "Share" );

        Assert.Equal( Panel( s )
                          .Left -
                      4, Submenu( s )
            .Right );

        Assert.Equal( RowBounds( s, "Share" )
                .Top, Submenu( s )
                          .Top +
                      8 );
    }

    /// <summary>
    /// With room on neither side it keeps to the right edge, covering the menu's summaries before its labels; covering most of the menu,
    /// it starts with Back.
    /// </summary>
    [Fact]
    public void WithoutRoomItCoversTheMenuFromTheRightAndOnlyThenStartsWithBack( )
    {
        var partly = Menu( new( 960, 720 ), new( 300, 140 ) );
        Click( partly, "Tool" );
        var sub = Submenu( partly );
        Assert.True( sub.Left >
                     Panel( partly )
                         .Left +
                     200 &&
                     sub.Left <
                     Panel( partly )
                         .Right &&
                     sub.Right <= 960 );

        Assert.DoesNotContain( Rows( partly ), row => row.Look == WidgetLook.Back );

        var narrow = Menu( new( 400, 600 ), new( 20, 60 ) );
        Click( narrow, "Tool" );
        Assert.Contains( Rows( narrow ), row => row is { Look: WidgetLook.Back, Label: "Back" } );
        Assert.Equal( "Pen tool", Rows( narrow )
            .Single( row => row.Focused )
            .Label );

        Click( narrow, "Back" );
        Assert.Null( narrow
            .App.Build( )
            .SingleOrDefault( node => node.Key.Owner == "menu:submenu" ) );

        Assert.Contains( TestSurfaceNames.Menu, narrow.Surfaces );
        Assert.DoesNotContain( narrow.App.Build( ), node => node.Key.Owner == "menu:submenu-footer" );
    }

    /// <summary>A submenu covering the menu covers its footer too, so it says itself why the row under the pointer is unavailable.</summary>
    [Fact]
    public void ACoveringSubmenuHasAFooterOfItsOwn( )
    {
        var s = Menu( new( 400, 600 ), new( 20, 60 ) );
        Click( s, "Pages" );
        Assert.False( s.App.Availability( CommandNames.RestoreDeletedScene )
            .Available );

        Hover( s, s.App.Commands.Get( CommandNames.RestoreDeletedScene )
            .Label );

        var footer = s
            .App.Build( )
            .Single( node => node.Key.Owner == "menu:submenu-footer" );

        Assert.Equal( s.App.Availability( CommandNames.RestoreDeletedScene )
            .Text, Assert.IsType<WidgetVisual>( footer.Payload )
            .Label );

        Assert.Equal( Submenu( s )
            .Bottom, footer.Bounds.Bottom );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key is { Owner: TestNodeNames.MenuRow, Local: >= 1000 } && node.Bounds.Bottom > footer.Bounds.Top );

        // Its height makes room for the footer as well as its rows: a short submenu shows them all, here Back, the three boards, a separator
        // and seven board commands.
        var background = Menu( new( 400, 600 ), new( 20, 60 ) );
        Click( background, "Board" );
        Assert.Equal( 12, background
            .App.Build( )
            .Count( node => node.Key is { Owner: TestNodeNames.MenuRow, Local: >= 1000 } ) );
    }

    [Fact]
    public void RestingOnAPaneRowOpensItsSubmenuAndOnAnotherRowSwitchesOrClosesIt( )
    {
        var s = Menu( Wide, new( 300, 200 ) );
        Hover( s, "Zoom" );
        Assert.Equal( TimeSpan.FromMilliseconds( 200 ), s.App.NextDelay( ) );
        s.Advance( 199 );
        Assert.Null( SubmenuOrNull( s ) );
        s.Advance( 1 );
        Assert.Contains( Rows( s ), row => row.Label ==
                                           s.App.Commands.Get( CommandNames.ZoomIn )
                                               .Label );

        Assert.True( Row( s, "Zoom" )
            .Hovered );

        Hover( s, "Share" )
            .Advance( 200 );

        Assert.Contains( Rows( s ), row => row.Label ==
                                           s.App.Commands.Get( CommandNames.SaveCanvasPng )
                                               .Label );

        Assert.DoesNotContain( Rows( s ), row => row.Label ==
                                                 s.App.Commands.Get( CommandNames.ZoomIn )
                                                     .Label );

        Hover( s, "Open command palette…" )
            .Advance( 200 );

        Assert.Null( SubmenuOrNull( s ) );
        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
    }

    /// <summary>A move from Tool toward its submenu across the Selection row keeps Tool's submenu, however long the way takes.</summary>
    [Fact]
    public void AMoveTowardTheOpenSubmenuAcrossOtherRowsKeepsIt( )
    {
        var s = Menu( Wide, new( 300, 200 ) );
        Click( s, "Tool" );
        var tool = RowBounds( s, "Tool" ).Center;

        var edge = Submenu( s ).Left;

        s
            .Move( edge - 40, tool.Y + 20 )
            .Advance( 150 );

        Assert.True( Row( s, "Selection" )
            .Hovered );

        s
            .Move( edge - 12, tool.Y + 24 )
            .Advance( 150 );

        s
            .Move( edge + 20, tool.Y + 24 )
            .Advance( 400 );

        Assert.Contains( Rows( s ), row => row.Label == "Pen tool" );
        Assert.True( Row( s, "Tool" )
            .Hovered );

        // Resting on another row still switches it.
        Hover( s, "Selection" )
            .Advance( 200 );

        Assert.DoesNotContain( Rows( s ), row => row.Label == "Pen tool" );
        Assert.Contains( Rows( s ), row => row.Label ==
                                           s.App.Commands.Get( CommandNames.CopyShapes )
                                               .Label );
    }

    [Fact]
    public void RightOpensASubmenuOnItsChosenRowLeftReturnsAndEnterRuns( )
    {
        var s = Menu( Wide, new( 300, 200 ) );
        Assert.Equal( "Tool", Focused( s ) );

        s.Key( TestKeys.Right );
        Assert.Equal( "Pen tool", Focused( s ) );
        s.Key( TestKeys.Down );
        Assert.Equal( s.App.Commands.Get( CommandNames.ToggleShapePen )
            .Label, Focused( s ) );

        s.Key( TestKeys.Left );
        Assert.Equal( "Tool", Focused( s ) );
        Assert.Null( SubmenuOrNull( s ) );

        s
            .Key( TestKeys.Space )
            .Key( TestKeys.Home )
            .Key( TestKeys.Enter );

        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );

        var escape = Menu( Wide, new( 300, 200 ) )
            .Key( TestKeys.Enter )
            .Key( TestKeys.Escape );

        Assert.Contains( TestSurfaceNames.Menu, escape.Surfaces );
        escape.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Menu, escape.Surfaces );
    }

    [Fact]
    public void AClickInTheSubmenuRunsItsCommandAndAPressOutsideBothClosesThem( )
    {
        var s = Menu( Wide, new( 300, 200 ) );
        Click( s, "Tool" );
        var gap = Submenu( s );
        s
            .Press( gap.Center.X, gap.Bottom - 4 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        Click( s, s.App.Commands.Get( CommandNames.EnterLineMode )
            .Label );

        Assert.Equal( Tool.Line, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );

        var outside = Menu( Wide, new( 300, 200 ) );
        Click( outside, "Tool" );
        outside
            .Press( 1500, 900 )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Menu, outside.Surfaces );
        Assert.Empty( outside.Scene.Shapes );
    }

    [Fact]
    public void TheWheelScrollsThePanelUnderThePointer( )
    {
        var s = Menu( new( 800, 600 ), new( 40, 160 ) );
        Click( s, "Tool" );
        var sub = Submenu( s );
        var menuFirst = FirstRow( s, menu: true );
        var subFirst = FirstRow( s, menu: false );

        s
            .Move( sub.Center.X, sub.Center.Y )
            .Scroll( -3 );

        Assert.Equal( menuFirst, FirstRow( s, menu: true ) );
        var scrolled = FirstRow( s, menu: false );
        Assert.NotEqual( subFirst, scrolled );

        // Half a step over each panel scrolls neither: each keeps its own fraction of a step.
        var menu = Panel( s );
        s
            .Move( menu.Left + 40, menu.Center.Y )
            .Scroll( -0.5f )
            .Move( sub.Center.X, sub.Center.Y )
            .Scroll( -0.5f );

        Assert.Equal( menuFirst, FirstRow( s, menu: true ) );
        Assert.Equal( scrolled, FirstRow( s, menu: false ) );

        s
            .Move( menu.Left + 40, menu.Center.Y )
            .Scroll( -3 );

        Assert.NotEqual( menuFirst, FirstRow( s, menu: true ) );
        Assert.Equal( scrolled, FirstRow( s, menu: false ) );
    }

    /// <summary>A row pressed in one submenu runs nothing when the button comes up over the row in its place in another.</summary>
    [Fact]
    public void APressInASubmenuThatIsReplacedRunsNothing( )
    {
        var s = Scenario
            .Start( size: Wide )
            .Command( CommandNames.NewScene )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Click( s, "Tool" );
        var highlighter = RowBounds( s, s.App.Commands.Get( CommandNames.EnterHighlighterMode )
                .Label ).Center;

        var scenes = RowBounds( s, "Pages" ).Center;

        s
            .Press( highlighter.X, highlighter.Y )
            .Move( scenes.X, scenes.Y )
            .Advance( 200 );

        var delete = RowBounds( s, s.App.Commands.Get( CommandNames.DeleteScene )
                .Label ).Center;

        s
            .Move( delete.X, delete.Y )
            .Release( );

        Assert.Equal( 2, s.Session.Document.Scenes.Length );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
    }

    /// <summary>A rest that has not come yet is forgotten when the pointer leaves the menu, a key is pressed or the wheel turns.</summary>
    [Fact]
    public void LeavingTheMenuAKeyOrTheWheelForgetsARestToCome( )
    {
        var left = Menu( Wide, new( 300, 200 ) );
        Hover( left, "Zoom" )
            .Move( 1500, 900 )
            .Advance( 300 );

        Assert.Null( SubmenuOrNull( left ) );

        var key = Menu( Wide, new( 300, 200 ) );
        Hover( key, "Zoom" )
            .Key( TestKeys.Down )
            .Advance( 300 );

        Assert.Null( SubmenuOrNull( key ) );

        var wheel = Menu( Wide, new( 300, 200 ) );
        Hover( wheel, "Zoom" )
            .Scroll( -1 )
            .Advance( 300 );

        Assert.Null( SubmenuOrNull( wheel ) );
    }

    /// <summary>As the keyboard scrolls the menu, an open submenu follows the row that opened it.</summary>
    [Fact]
    public void ASubmenuFollowsItsRowAsTheKeyboardScrollsTheMenu( )
    {
        var s = Menu( new( 800, 640 ), new( 40, 160 ) );
        Hover( s, "Board" )
            .Advance( 200 );

        var before = Submenu( s ).Top;

        // The taller Board submenu may clamp above its row to stay on this short output.
        Assert.InRange( before + 8, 0, RowBounds( s, "Board" )
            .Top );

        s.Key( TestKeys.End );

        Assert.True( Submenu( s )
                         .Top <
                     before );

        Assert.Contains( Rows( s ), row => row.Label ==
                                           s.App.Commands.Get( CommandNames.Exit )
                                               .Label &&
                                           row.Focused );
    }

    /// <summary>The footer says why the row under the pointer is unavailable, in the submenu as in the menu.</summary>
    [Fact]
    public void TheFooterExplainsAnUnavailableSubmenuRowUnderThePointer( )
    {
        var s = Menu( Wide, new( 300, 200 ) );
        Hover( s, "Zoom" )
            .Advance( 200 );

        Assert.False( s.App.Availability( CommandNames.ResetZoom )
            .Available );

        Hover( s, s.App.Commands.Get( CommandNames.ResetZoom )
            .Label );

        var footer = s
            .App.Build( )
            .Single( node => node.Key.Owner == "menu:footer" ).Payload;

        Assert.Equal( s.App.Availability( CommandNames.ResetZoom )
            .Text, Assert.IsType<WidgetVisual>( footer )
            .Label );
    }

    [Fact]
    public void AToolbarMenuRowOpensTheMenuWithThatSubmenuFocused( )
    {
        var s = Scenario
            .Start( size: Wide )
            .Move( 600, 400 );

        s.App.Widgets.OpenCanvasMenuPane( "share" );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        Assert.True( Row( s, "Share" )
            .Hovered );

        Assert.Equal( s.App.Commands.Get( CommandNames.SaveCanvasPng )
            .Label, Focused( s ) );
    }

    private static Scenario Menu( Size2 size, Point2 at ) =>
        Scenario
            .Start( new( ) { Toolbar = new( ) { Enabled = false, Visible = false } }, size: size )
            .Press( at.X, at.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

    private static WidgetVisual[] Rows( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow )
            .Select( node => ( WidgetVisual ) node.Payload )
    ];

    private static WidgetVisual Row( Scenario s, string label ) => Rows( s )
        .Single( row => row.Label == label );

    private static Rect2 RowBounds( Scenario s, string label ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual visual && visual.Label == label ).Bounds;

    private static string Focused( Scenario s ) => Rows( s )
        .Single( row => row.Focused ).Label;

    private static Rect2 Panel( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == "menu:panel" ).Bounds;

    private static Rect2 Submenu( Scenario s ) => SubmenuOrNull( s ) ?? throw new InvalidOperationException( "No submenu is open." );

    private static Rect2? SubmenuOrNull( Scenario s ) => s
        .App.Build( )
        .SingleOrDefault( node => node.Key.Owner == "menu:submenu" )?.Bounds;

    private static string FirstRow( Scenario s, bool menu ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.MenuRow && node.Key.Local < 1000 == menu && node.Payload is WidgetVisual { Kind: WidgetKind.Command } )
        .OrderBy( node => node.Bounds.Top )
        .Select( node => (( WidgetVisual ) node.Payload).Label )
        .First( );

    private static Scenario Hover( Scenario s, string label )
    {
        var row = RowBounds( s, label ).Center;

        return s.Move( row.X, row.Y );
    }

    private static void Click( Scenario s, string label )
    {
        var row = RowBounds( s, label ).Center;

        s
            .Press( row.X, row.Y )
            .Release( );
    }
}
