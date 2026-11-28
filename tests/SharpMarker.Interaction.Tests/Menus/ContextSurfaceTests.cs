using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The menu, Properties, palette, help, scene list, sessions panel and toolbar popups are context surfaces: through the real
/// router at most one of them is open, and a right-click asks for the context of whatever is under the pointer.
/// </summary>
public sealed class ContextSurfaceTests
{
    private static readonly Point2 First = new( 100, 140 );

    // The right edge of the second rectangle, clear of Properties opened at the first one.
    private static readonly Point2 Second = new( 500, 340 );

    private static readonly Point2 Empty = new( 900, 600 );

    [Fact]
    public void RightClicksMoveBetweenObjectAndCanvasContextsWithOneSurfaceOpen( )
    {
        var s = TwoRectangles( );

        RightClick( s, First );
        Assert.Equal( ["properties"], ContextSurfaces( s ) );
        Assert.Equal( [Shape( s, 0 )], s.App.State.Selection );

        RightClick( s, Empty );
        Assert.Equal( ["menu"], ContextSurfaces( s ) );

        // The menu is modal; a right-click on an object dismisses it and asks for that object's context.
        RightClick( s, Second );
        Assert.Equal( ["properties"], ContextSurfaces( s ) );
        Assert.Equal( [Shape( s, 1 )], s.App.State.Selection );
        Assert.Equal( Second, PanelOrigin( s ) );

        RightClick( s, Empty );
        Assert.Equal( ["menu"], ContextSurfaces( s ) );
        RightClick( s, First );
        Assert.Equal( ["properties"], ContextSurfaces( s ) );
        Assert.Equal( First, PanelOrigin( s ) );
        Assert.Empty( s.Effects );
        Assert.Equal( 2, s.Scene.Shapes.Length );
    }

    [Fact]
    public void RightClickingAnotherObjectMovesOpenPropertiesInsteadOfClosingThem( )
    {
        var s = TwoRectangles( );
        RightClick( s, First );
        Assert.Equal( First, PanelOrigin( s ) );

        RightClick( s, Second );
        Assert.Equal( ["properties"], ContextSurfaces( s ) );
        Assert.Equal( [Shape( s, 1 )], s.App.State.Selection );
        Assert.Equal( Second, PanelOrigin( s ) );

        // Right-clicking the same object again (its top edge, outside the panel) keeps Properties open; it never toggles them closed.
        var again = new Point2( 450, 300 );
        RightClick( s, again );
        Assert.Equal( ["properties"], ContextSurfaces( s ) );
        Assert.Equal( again, PanelOrigin( s ) );
    }

    [Fact]
    public void RightClickingAnObjectInsideTheSelectionKeepsTheWholeSelection( )
    {
        var s = TwoRectangles( )
            .Command( CommandNames.SelectAllObjects );

        RightClick( s, Second );
        Assert.Equal( 2, s.App.State.Selection.Length );
        Assert.Equal( Shape( s, 1 ), s.App.State.Primary );
        Assert.Equal( ["properties"], ContextSurfaces( s ) );
    }

    [Fact]
    public void ARightClickOutsideTheOpenPaletteOrHelpAsksForTheContextUnderThePointer( )
    {
        var s = TwoRectangles( )
            .Command( CommandNames.OpenCommandPalette );

        RightClick( s, First );
        Assert.Equal( ["properties"], ContextSurfaces( s ) );

        s.Command( CommandNames.ToggleHelp );
        Assert.Equal( ["help"], ContextSurfaces( s ) );
        RightClick( s, Empty );
        Assert.Equal( ["menu"], ContextSurfaces( s ) );

        // A primary press outside the menu still only dismisses it and swallows the press.
        s
            .Press( Second.X, Second.Y )
            .Release( );

        Assert.Empty( ContextSurfaces( s ) );
        Assert.Equal( [Shape( s, 0 )], s.App.State.Selection );
    }

    [Theory]
    [InlineData( "click-empty" )]
    [InlineData( "marquee" )]
    [InlineData( "delete" )]
    [InlineData( "undo" )]
    [InlineData( "pen" )]
    [InlineData( "new-scene" )]
    public void PropertiesCloseWhenTheSelectionBecomesEmpty( string change )
    {
        var s = TwoRectangles( );
        RightClick( s, First );
        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );

        _ = change switch
        {
            "click-empty" => s
                .Press( Empty.X, Empty.Y )
                .Release( ),
            "marquee" => s
                .Press( Empty.X, Empty.Y )
                .Move( Empty.X + 60, Empty.Y + 40 )
                .Release( ),
            "delete" => s.Command( CommandNames.DeleteSelected ),
            "undo" => s
                .Command( CommandNames.Undo )
                .Command( CommandNames.Undo ),
            "pen" => s.Command( CommandNames.EnterPenMode ),
            _ => s.Command( CommandNames.NewScene )
        };

        Assert.Empty( s.App.State.Selection );
        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "properties:", StringComparison.Ordinal ) );
    }

    [Fact]
    public void PropertiesStayForTheEraserSettingsWithoutASelectionAndCloseWhenTheToolHasNone( )
    {
        var s = TwoRectangles( );
        RightClick( s, First );
        s.Command( CommandNames.EraserModePixel );
        Assert.Empty( s.App.State.Selection );
        Assert.Equal( ["properties"], ContextSurfaces( s ) );

        s.Command( CommandNames.EnterPenMode );
        Assert.Empty( ContextSurfaces( s ) );
    }

    [Theory]
    [InlineData( TestSurfaceNames.Properties, TestKeys.Menu, "properties", false )]
    [InlineData( TestSurfaceNames.Properties, TestKeys.CtrlK, "palette", false )]
    [InlineData( TestSurfaceNames.Properties, TestKeys.F1, "help", false )]
    [InlineData( TestSurfaceNames.Properties, TestSurfaceNames.ToolbarPopup, "toolbar-popup", false )]
    [InlineData( TestSurfaceNames.Boards, "open_session_panel", "sessions", false )]
    [InlineData( TestSurfaceNames.Help, TestKeys.CtrlK, "palette", false )]
    [InlineData( TestSurfaceNames.Menu, "open_command_palette", "palette", false )]
    [InlineData( TestSurfaceNames.Palette, "toggle_scene_list", "boards", false )]
    [InlineData( TestSurfaceNames.Palette, TestKeys.Menu, "properties", true )]
    [InlineData( TestSurfaceNames.ToolbarPopup, "open_selection_properties", "properties", false )]
    [InlineData( TestSurfaceNames.ToolbarPopup, TestKeys.F1, "help", true )]
    [InlineData( TestSurfaceNames.Sessions, "Shift+F10", "properties", true )]
    public void KeyboardAndCommandOpenPathsLeaveExactlyOneContextSurface( string before, string open, string expected, bool escapeFirst )
    {
        var s = TwoRectangles( )
            .Command( CommandNames.SelectAllObjects );

        Open( s, before );
        Assert.Equal( [before], ContextSurfaces( s ) );
        if ( escapeFirst )
        {
            // A modal context surface owns the keyboard, so its Escape closes it before a key opens another one.
            s.Key( TestKeys.Escape );
            Assert.Empty( ContextSurfaces( s ) );
        }

        Open( s, open );
        Assert.Equal( [expected], ContextSurfaces( s ) );
    }

    [Fact]
    public void TheContextKeyWithoutASelectionOpensOnlyTheMenuAndEscapeClosesIt( )
    {
        var s = TwoRectangles( )
            .Command( CommandNames.ToggleSceneList );

        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Menu );

        Assert.Equal( ["menu"], ContextSurfaces( s ) );
        s.Key( TestKeys.Escape );
        Assert.Empty( ContextSurfaces( s ) );
    }

    internal static Scenario TwoRectangles( )
    {
        // Tall enough that Properties open exactly at the pointer instead of being clamped into the free area.
        var s = Scenario
            .Start( size: new( 1000, 1100 ) )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 100 )
            .Move( 200, 180 )
            .Release( )
            .Press( 400, 300 )
            .Move( 500, 380 )
            .Release( )
            .Command( CommandNames.EnterSelectMode );

        s.Effects.Clear( );

        return s;
    }

    internal static void RightClick( Scenario s, Point2 point ) =>
        s
            .Press( point.X, point.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

    internal static string[] ContextSurfaces( Scenario s ) =>
    [
        .. s
            .App.State.Surfaces.Items.Where( surface => surface.Traits.HasFlag( SurfaceTraits.Context ) )
            .Select( surface => surface.Id.Value )
    ];

    private static ShapeId Shape( Scenario s, int index ) => s.Scene.Shapes[index].Id;

    private static Point2 PanelOrigin( Scenario s )
    {
        var panel = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:panel" ).Bounds;

        return new( panel.Left, panel.Top );
    }

    private static void Open( Scenario s, string path )
    {
        switch ( path )
        {
            case TestSurfaceNames.Properties:
                s.Command( CommandNames.OpenSelectionProperties );

                break;
            case TestSurfaceNames.Palette:
                s.Command( CommandNames.OpenCommandPalette );

                break;
            case TestSurfaceNames.ToolbarPopup:
                s.App.OpenToolbarMenu( "overflow", new( 300, 100, 330, 120 ) );

                break;
            case TestSurfaceNames.Menu:
                RightClick( s, Empty );

                break;
            case TestSurfaceNames.Help:
                s.Command( CommandNames.ToggleHelp );

                break;
            case TestSurfaceNames.Boards:
                s.Command( CommandNames.ToggleSceneList );

                break;
            case TestSurfaceNames.Sessions:
                s.Command( CommandNames.OpenSessionPanel );

                break;
            case TestKeys.Menu or "Shift+F10" or TestKeys.CtrlK or TestKeys.F1:
                s.Key( path );

                break;
            default:
                s.Command( path );

                break;
        }
    }
}
