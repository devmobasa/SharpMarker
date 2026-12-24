using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ContextMenuInteractionTests
{

    [Theory]
    [InlineData( CommandNames.ToggleLaserPointer, "present" )]
    [InlineData( "toggle_highlight_pointer", "present" )]
    [InlineData( CommandNames.ToggleSpotlight, "present" )]
    [InlineData( CommandNames.ToggleNumberedArrows, "tool" )]
    public void MenuTogglesThatAreOnCanBeTurnedOff( string command, string pane )
    {
        // Tall enough for the whole Tool menu.
        var s = Scenario
            .Start( size: new( 1280, 1000 ) )
            .Command( command );

        s.Command( CommandNames.OpenSelectionProperties );
        var title = pane == "tool" ? "Tool" : "Presentation";
        var submenu = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Opens: true } visual && visual.Label == title );

        s
            .Press( submenu.Bounds.Center.X, submenu.Bounds.Center.Y )
            .Release( );

        // The row says what it does next instead of carrying a check.
        var labels = s.App.Commands.Get( command ).Toggle!;

        var row = Assert.Single( s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Checked: null } visual
                && visual.Label == labels.WhileOn ) );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        s.Command( CommandNames.OpenSelectionProperties );
        submenu = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Opens: true } visual && visual.Label == title );

        s
            .Press( submenu.Bounds.Center.X, submenu.Bounds.Center.Y )
            .Release( );

        Assert.Contains( s.App.Build( ),
            node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Checked: null } visual && visual.Label == labels.WhileOff );
    }

    [Fact]
    public void MenuActivatesOnlyOnReleaseOverThePressedVisibleRow( )
    {
        var s = Scenario
            .Start( )
            .Press( 250, 250 )
            .Move( 300, 260 )
            .Release( )
            .Command( CommandNames.OpenSelectionProperties );

        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.MenuRow );

        var before = s.Session;
        s.Press( row.Bounds.Center.X, row.Bounds.Center.Y );
        Assert.Same( before, s.Session );
        s
            .Move( 799, 599 )
            .Release( );

        Assert.Same( before, s.Session );
        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
    }

    [Fact]
    public void MenuChromeAndSeparatorsCannotRunCommandsAndCheckedRadioIsStable( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenSelectionProperties );

        foreach ( var owner in new[] { "menu:summary", "menu:footer" } )
        {
            var center = s
                .App.Build( )
                .Single( node => node.Key.Owner == owner ).Bounds.Center;

            s
                .Press( center.X, center.Y )
                .Release( );

            Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        }

        var separator = s
            .App.Build( )
            .First( node => node.Payload is WidgetVisual { Kind: WidgetKind.Separator } ).Bounds.Center;

        s
            .Press( separator.X, separator.Y )
            .Release( );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        var tool = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Opens: true, Label: "Tool" } ).Bounds.Center;

        s
            .Press( tool.X, tool.Y )
            .Release( )
            .Key( TestKeys.Home )
            .Key( TestKeys.Enter );

        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
    }

    [Fact]
    public void MenuShiftTabSkipsSeparatorsInTheBackwardDirection( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 260, 250 )
            .Release( )
            .Command( CommandNames.OpenSelectionProperties )
            .Key( TestKeys.Home )
            .Key( TestKeys.Down )
            .Key( TestKeys.ShiftTab );

        var focused = Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Focused: true } )
            .Payload );

        Assert.Equal( "Undo", focused.Label );
    }

    private static WidgetVisual FocusedMenu( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.MenuRow )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Single( item => item.Focused );

    [Fact]
    public void SubmenuEntersOnCheckedToolAndReturnsToItsOrigin( )
    {
        var s = Scenario
            .Start( )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        ClickLabel( s, "Tool" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "menu:submenu" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "menu:summary" && node.Payload is WidgetVisual { Label: "Page 1", Detail: "Pen" } );
        Assert.Equal( "Pen tool", FocusedMenu( s )
            .Label );

        s.Key( TestKeys.Escape );
        Assert.Equal( "Tool", FocusedMenu( s )
            .Label );

        s.Key( TestKeys.Enter );
        Assert.Equal( "Pen tool", FocusedMenu( s )
            .Label );

        s.Key( TestKeys.Left );
        Assert.Equal( "Tool", FocusedMenu( s )
            .Label );
    }

    private static void ClickLabel( Scenario s, string label )
    {
        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual visual && visual.Label == label );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );
    }

    [Fact]
    public void MenuSummariesDescribeCurrentStateInsteadOfInternalNames( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterObjectEraserMode )
            .Command( CommandNames.ToggleBlackboard )
            .Command( CommandNames.ToggleSpotlight )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ZoomIn );

        s
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var rows = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow )
            .Select( node => ( WidgetVisual ) node.Payload )
            .Where( row => row.Opens )
            .Select( row => (row.Label, row.Detail) )
            .ToArray( );

        Assert.Contains( ("Tool", "Object eraser"), rows );
        Assert.Contains( ("Board", "Blackboard"), rows );
        Assert.Contains( ("Presentation", "Spotlight"), rows );
        Assert.Contains( ("Zoom", "120%"), rows );
        Assert.Contains( ("Pages", "1 of 2"), rows );
        Assert.Contains( ("Share", "PNG"), rows );
    }

    [Fact]
    public void PageDownStopsAtLastEnabledSubmenuRow( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleBlackboard )
            .Command( CommandNames.ZoomIn )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        ClickLabel( s, "Zoom" );
        s.Key( TestKeys.PageDown );
        Assert.Equal( "Lock zoom", FocusedMenu( s )
            .Label );
    }

    [Fact]
    public void MenuResizeIsAppliedBeforePaintingOrHitTesting( )
    {
        var s = Scenario
            .Start( size: new( 1280, 720 ) )
            .Press( 1000, 500, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var menu = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.Menu );
        s.App.ResizeViewport( new( 400, 300 ) );
        Assert.True( menu.Contains( new( 100, 150 ) ) );
        var version = menu.KeyboardFocusVersion;
        s.App.Build( );
        Assert.Equal( version, menu.KeyboardFocusVersion );
    }

    [Fact]
    public void MenuStartsOnAnAvailableItemAndSeparatorsAreThin( )
    {
        var s = Scenario
            .Start( )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var rows = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow )
            .ToArray( );

        Assert.DoesNotContain( rows, node => node.Payload is WidgetVisual { Focused: true, Enabled: false } );
        Assert.All( rows.Where( node => node.Payload is WidgetVisual { Kind: WidgetKind.Separator } ), node => Assert.InRange( node.Bounds.Height, 1, 8 ) );
        Assert.Contains( rows, node => node.Payload is WidgetVisual { Opens: true, Detail.Length: > 0 } );
        foreach ( var key in new[] { TestKeys.Home, TestKeys.End, TestKeys.Home, TestKeys.Up, TestKeys.ShiftTab } )
        {
            s
                .Key( key )
                .Key( key, pressed: false );

            Assert.DoesNotContain( s.App.Build( ),
                node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Focused: true, Enabled: false } );
        }
    }

    [Fact]
    public void MenuUsesSeparatorHeightAndShowsItsLastRowsWhenTheFreeAreaFits( )
    {
        // A 40 px header, 19 rows of 32 px, 6 separators of 8 px and a 32 px footer need 728 px; full-height separators would need 872 px.
        // The output leaves exactly that much below the toolbar, which floats 8 px from the top.
        var app = Scenario
            .Start( size: new( 800, 894 ) )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var menu = app
            .App.Build( )
            .Single( node => node.Key.Owner == "menu:panel" );

        Assert.Equal( 728, menu.Bounds.Height );

        var rows = app
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow )
            .ToArray( );

        foreach ( var label in new[] { "Open settings…", "About Wayscriber…", "Clear drawings", "Exit overlay" } )
        {
            Assert.Contains( rows, row => row.Payload is WidgetVisual widget && widget.Label == label );
        }
    }

    [Fact]
    public void RootMenuKeepsTheReferenceGroupsAndPlacesEachAdditionBesideItsClosestRow( )
    {
        // Reference (row 100): Undo, Redo / Tool, Background, Presentation, Zoom / Scenes, Paste PNG as scene,
        // Import PNG as scene, Screenshot region to clipboard / Share / Command palette, Help, Configurator /
        // Clear drawings / Exit overlay. Selection, Insert (holding the two scene-image rows), Sessions, Replay the tour and About are additions.
        string[] expected =
        [
            "Undo",
            "Redo",
            "---",
            "Tool · Pen ›",
            "Selection · 0 selected ›",
            "Board · Transparent ›",
            "Presentation · Off ›",
            "Zoom · Off ›",
            "---",
            "Pages · 1 of 1 ›",
            "Insert ›",
            "Screenshot: selection to clipboard",
            "---",
            "Share · PNG ›",
            "Sessions ›",
            "---",
            "Help",
            "Replay the tour",
            "Open settings…",
            "About Wayscriber…",
            "Open command palette…",
            "---",
            "Clear drawings",
            "---",
            "Exit overlay",
        ];

        var app = Scenario
            .Start( size: new( 800, 1000 ) )
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.Menu, app.Surfaces );

        var rows = app
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow )
            .OrderBy( node => node.Key.Local )
            .Select( node => Assert.IsType<WidgetVisual>( node.Payload ) )
            .ToArray( );

        // A submenu row keeps its name as the label; its live summary is separate muted text before the chevron.
        var labels = rows
            .Select( row => row.Kind == WidgetKind.Separator ? "---" :
                row.Opens ? row.Label + (string.IsNullOrEmpty( row.Detail ) ? "" : " · " + row.Detail) + " ›" : row.Label )
            .ToArray( );

        Assert.Equal( expected, labels );
        Assert.Equal( 19, labels.Count( label => label != "---" ) );
        Assert.Equal( 6, labels.Count( label => label == "---" ) );
        Assert.Empty( app
            .App.Build( )
            .Where( node => node.Key.Owner == "menu:scroll" ) );
    }

    [Fact]
    public void MenuArrowNavigationWrapsPastDisabledRowsAndSeparators( )
    {
        var s = Scenario
            .Start( )
            .Press( 500, 250, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        s
            .Key( TestKeys.Home )
            .Key( TestKeys.Up );

        var focused = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Single( item => item is { Kind: WidgetKind.Command, Focused: true } );

        Assert.Equal( "Exit overlay", focused.Label );
    }

    [Fact]
    public void MenuZoomUsesItsOpeningPointAfterPointerNavigation( )
    {
        var s = Scenario
            .Start( )
            .Press( 400, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var zoom = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Opens: true, Label: "Zoom" } ).Bounds.Center;

        s
            .Press( zoom.X, zoom.Y )
            .Release( );

        var row = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Zoom in" } ).Bounds.Center;

        s
            .Press( row.X, row.Y )
            .Release( );

        Assert.Equal( -80, s.App.State.Viewport.Pan.X, 3 );
        Assert.Equal( -60, s.App.State.Viewport.Pan.Y, 3 );
    }

    [Fact]
    public void InsertMenuOffersImageInsertionAndRegionObjects( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenSelectionProperties );

        var insert = Assert.Single( s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow &&
                            node.Payload is WidgetVisual visual &&
                            visual.Label.StartsWith( "Insert", StringComparison.Ordinal ) ) );

        s
            .Press( insert.Bounds.Center.X, insert.Bounds.Center.Y )
            .Release( );

        var labels = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Select( visual => visual.Label )
            .ToArray( );

        Assert.Contains( "Insert image…", labels );
        Assert.Contains( "Capture region as image object", labels );
    }
}
