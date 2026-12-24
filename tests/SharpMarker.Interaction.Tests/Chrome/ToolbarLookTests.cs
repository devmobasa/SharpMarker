using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

/// <summary>How the toolbar and its menus present their controls.</summary>
public sealed class ToolbarLookTests
{
    [Theory]
    [InlineData( CommandNames.EnterRectangleMode, "toolbar:fill" )]
    [InlineData( CommandNames.EnterArrowMode, "toolbar:arrow-numbered" )]
    [InlineData( CommandNames.EnterTextMode, "toolbar:sticky-note" )]
    public void OnOffStyleOptionsAreCheckboxesAndChoicesStaySegments( string command, string owner )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( command );

        var nodes = s.App.Build( );

        Assert.Equal( WidgetLook.Check, Visual( nodes, owner )
            .Look );

        if ( command == CommandNames.EnterArrowMode )
        {
            Assert.Equal( WidgetLook.Segment, Visual( nodes, "toolbar:arrow-heads-end" )
                .Look );
        }
    }

    /// <summary>Of these options exactly one holds, so they look unlike the checkboxes beside them, of which any number can be on.</summary>
    [Theory]
    [InlineData( "chrome-toolbar", 6, "Layout Display" )]
    [InlineData( "chrome-zoom", 8, "Position" )]
    [InlineData( "chrome-timer", 11, "Position" )]
    [InlineData( "chrome-badge", 4, "" )]
    [InlineData( "chrome-hud", 6, "" )]
    [InlineData( "status-bar", 4, "Position" )]
    public void ChoicesOfOneHaveRoundMarksUnderAHeading( string pane, int choices, string headings )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );

        s.App.OpenToolbarMenu( pane, new( 100, 50, 150, 84 ) );

        var nodes = s.App.Build( );
        var shown = nodes
            .Where( node => node.Payload is WidgetVisual { Kind: WidgetKind.SectionHeader } )
            .Select( node => (( WidgetVisual ) node.Payload).Label );

        Assert.Equal( headings, string.Join( ' ', shown ) );
        Assert.Equal( choices, nodes.Count( node => node.Payload is WidgetVisual { Look: WidgetLook.Radio } ) );
    }

    [Fact]
    public void ACheckboxTicksWhenItsOptionIsOn( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterRectangleMode );

        var fill = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:fill" ).Bounds.Center;

        s
            .Press( fill.X, fill.Y )
            .Release( );

        Assert.True( Visual( s.App.Build( ), "toolbar:fill" )
            .Checked );

        Assert.NotNull( s.Session.Tools.StyleFor( Tool.Rectangle )
            .Fill );
    }

    [Fact]
    public void TheStickyNoteCheckboxTurnsNoteModeOnAndOffAndKeepsTheTextTool( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterTextMode );

        foreach ( var armed in new[] { true, false, true } )
        {
            var box = s
                .App.Build( )
                .Single( node => node.Key.Owner == "toolbar:sticky-note" ).Bounds.Center;

            s
                .Press( box.X, box.Y )
                .Release( );

            Assert.Equal( armed, s.App.State.StickyNoteArmed );
            Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
            Assert.Equal( armed, Visual( s.App.Build( ), "toolbar:sticky-note" )
                .Checked );
        }
    }

    [Fact]
    public void SettingsAndSessionOptionsAreCheckboxesWithPlainLabels( )
    {
        var s = Scenario.Start( );
        s.App.OpenToolbarMenu( TokenNames.Settings, new( 100, 50, 150, 84 ) );

        Assert.Equal( WidgetLook.Check, Visual( s.App.Build( ), "toolbar-popup:pin" )
            .Look );

        Assert.Equal( WidgetLook.Check, Visual( s.App.Build( ), "toolbar-popup:present.toggle-input-hud" ).Look );
        ToolbarGridSupport.FocusByTab( s, "setting:icons:Simple" );

        Assert.Equal( WidgetLook.Check, Visual( s.App.Build( ), "toolbar-popup:setting:icons:Simple" )
            .Look );

        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape );

        s.App.OpenToolbarMenu( "session", new( 100, 50, 150, 84 ) );
        var nodes = s.App.Build( );

        Assert.Equal( "Save session", Visual( nodes, "toolbar-popup:save" )
            .Label );

        Assert.Equal( WidgetLook.Check, Visual( nodes, "toolbar-popup:save" )
            .Look );

        Assert.Equal( "Restore session at start", Visual( nodes, "toolbar-popup:restore" )
            .Label );
    }

    [Fact]
    public void QuickColorsAreSquareChipsThatNameTheirColor( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode );

        var node = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:swatch:1" );

        var visual = Assert.IsType<WidgetVisual>( node.Payload );

        Assert.Equal( WidgetLook.Chip, visual.Look );
        Assert.Equal( 30, node.Bounds.Width );
        s
            .Move( node.Bounds.Center.X, node.Bounds.Center.Y )
            .Advance( 300 );

        Assert.Contains( s.App.Build( ),
            node => node.Key.Owner == "toolbar:tooltip" &&
                    node.Payload is WidgetVisual { Label: var label } &&
                    label == "Green (G) · right-click to change" );
    }

    [Fact]
    public void RightClickingASwatchRecolorsItAndDoneSavesThePalette( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode );

        var chosen = s.App.State.StyleLibrary.ChosenPalette;
        var stroke = s.Session.Tools.StyleFor( Tool.Pen ).Stroke;

        var swatch = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:swatch:2" ).Bounds.Center;

        s
            .Press( swatch.X, swatch.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        s.Text( "#123456" );
        Assert.Equal( Hex( "#123456" ), s
            .App.State.StyleLibrary.Palettes[chosen]
            .Colors[2] );

        s.Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        var saved = Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
        Assert.Equal( Hex( "#123456" ), saved
            .Palettes[chosen]
            .Colors[2] );

        Assert.Equal( stroke, s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );

        Assert.Equal( Hex( "#123456" ), Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "toolbar:swatch:2" )
                .Payload )
            .Color );
    }

    [Fact]
    public void EscapeInTheSwatchPickerPutsTheOldColorBack( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode );

        var chosen = s.App.State.StyleLibrary.ChosenPalette;
        var before = s.App.State.StyleLibrary.Palettes;
        var swatch = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:swatch:0" ).Bounds.Center;

        s
            .Press( swatch.X, swatch.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right )
            .Text( "#abcdef" )
            .Key( TestKeys.Escape );

        Assert.Equal( before[chosen].Colors, s.App.State.StyleLibrary.Palettes[chosen].Colors );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveStyleLibrary );
    }

    /// <summary>A click on Done keeps the colour as Enter does; closing the picker under the pointer no longer reverts it.</summary>
    [Fact]
    public void ClickingDoneInTheSwatchPickerKeepsTheNewColor( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode );

        var chosen = s.App.State.StyleLibrary.ChosenPalette;
        var swatch = Center( s, "toolbar:swatch:0" );
        s
            .Press( swatch.X, swatch.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right )
            .Text( "#123456" );

        var done = Center( s, "picker:done" );
        s
            .Press( done.X, done.Y )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Equal( Hex( "#123456" ), s
            .App.State.StyleLibrary.Palettes[chosen]
            .Colors[0] );
    }

    private static Point2 Center( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner ).Bounds.Center;

    [Fact]
    public void APopupRowShowsNoTooltipThatRepeatsItsLabel( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s.App.OpenToolbarMenu( "customize", new( 900, 50, 940, 84 ) );
        var back = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:back" ).Bounds.Center;

        s
            .Move( back.X, back.Y )
            .Advance( 300 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:tooltip" );
    }

    [Fact]
    public void APopupHintAppearsBesideItsRow( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterRectangleMode );

        s.App.OpenToolbarMenu( "style", new( 900, 50, 940, 84 ) );
        var nodes = s.App.Build( );
        var fill = nodes.Single( node => node.Key.Owner == "toolbar-popup:fill" ).Bounds;

        var panel = nodes.Single( node => node.Key.Owner == "toolbar-popup:panel" ).Bounds;

        s
            .Move( fill.Center.X, fill.Center.Y )
            .Advance( 300 );

        var tooltip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:tooltip" );

        Assert.Equal( "Fill the shape with its colour", Assert.IsType<WidgetVisual>( tooltip.Payload )
            .Label );

        Assert.Equal( fill.Top, tooltip.Bounds.Top );
        Assert.True( tooltip.Bounds.Left >= panel.Right );
    }

    [Fact]
    public void ShortcutKeysAreOffByDefault( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var pen = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarPen );

        Assert.Null( Assert.IsType<WidgetVisual>( pen.Payload )
            .Shortcut );

        Assert.Equal( 36, pen.Bounds.Width );
    }

    [Fact]
    public void ShortcutKeysShowEachButtonsShortestKey( )
    {
        var s = Scenario.Start( new SharpMarker.Config.AppConfig { Toolbar = new( ) { ShortcutHints = true } }, size: new( 1920, 1080 ) );
        var nodes = s.App.Build( );

        Assert.Equal( "F", Visual( nodes, TestNodeNames.ToolbarPen )
            .Shortcut );

        Assert.Equal( "D", Visual( nodes, "toolbar:tool.eraser" )
            .Shortcut );

        Assert.Equal( "Ctrl+Y", Visual( nodes, "toolbar:edit.redo" )
            .Shortcut );

        Assert.Equal( "Ctrl+Q", Visual( nodes, "toolbar:app.exit" )
            .Shortcut );

        Assert.Null( Visual( nodes, "toolbar:style.choose-style-preset" )
            .Shortcut );

        Assert.Null( Visual( nodes, "toolbar:tool.line" )
            .Shortcut );

        Assert.Equal( 40, nodes.Single( node => node.Key.Owner == TestNodeNames.ToolbarPen )
            .Bounds.Width );
    }

    [Fact]
    public void TheSettingsMenuTurnsShortcutKeysOnAndSavesIt( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s.App.OpenToolbarMenu( TokenNames.Settings, new( 900, 50, 940, 84 ) );
        var layout = s.App.State.Toolbar.Layout;
        var keys = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:setting:keys:" + layout );

        Assert.Equal( "Shortcuts", Assert.IsType<WidgetVisual>( s.App.Build( ).Single( node => node.Key.Owner == "toolbar-popup:setting-label:keys" ).Payload )
            .Label );

        s
            .Press( keys.Bounds.Center.X, keys.Bounds.Center.Y )
            .Release( );

        Assert.True( s.App.State.Toolbar.ValueIn( layout, ToolbarLayoutSetting.ShortcutHints ) );
        Assert.Contains( s.Effects, effect => effect is SaveToolbar save && save.Config.ValueIn( layout, ToolbarLayoutSetting.ShortcutHints ) );
        Assert.Equal( "F", Visual( s.App.Build( ), TestNodeNames.ToolbarPen )
            .Shortcut );
    }

    [Theory]
    [InlineData( 640, 4, false )]
    [InlineData( 550, 0, false )]
    [InlineData( 460, 0, true )]
    public void ANarrowStyleRowDropsQuickColorsBeforeMovingControlsIntoMoreStyles( float width, int swatches, bool more )
    {
        var s = Scenario
            .Start( size: new( width, 600 ) )
            .Command( CommandNames.EnterPenMode );

        var nodes = s.App.Build( );

        Assert.Equal( swatches, nodes.Count( node => node.Key.Owner.StartsWith( "toolbar:swatch:", StringComparison.Ordinal ) ) );
        Assert.Equal( more, nodes.Any( node => node.Key.Owner == "toolbar:style-more" ) );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar:width" );
    }

    [Fact]
    public void TheTrackAndTheValueChipHaveWayscribersTooltipsUnderThem( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode );

        var width = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:width" ).Bounds;

        var track = Slider.CompactTrack( width );
        var chip = Slider.CompactEntry( width );

        s
            .Move( track.Center.X, track.Center.Y )
            .Advance( 300 );

        var tooltip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:tooltip" );

        Assert.Equal( "Thickness of the next stroke you draw.", Assert.IsType<WidgetVisual>( tooltip.Payload )
            .Label );

        Assert.True( tooltip.Bounds.Top > width.Bottom && tooltip.Bounds.Left == width.Left );

        s.Move( chip.Center.X, chip.Center.Y );
        tooltip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:tooltip" );

        Assert.Equal( "Thickness: click to type, scroll to adjust", Assert.IsType<WidgetVisual>( tooltip.Payload )
            .Label );

        Assert.Equal( chip.Left, tooltip.Bounds.Left );
    }

    [Fact]
    public void TheStyleStripHasEvenEdgesAndRoomForTheSelectedChipsRing( )
    {
        var nodes = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode )
            .App.Build( );

        var panel = nodes.Single( node => node.Key.Owner == "toolbar:style:panel" ).Bounds;

        var picker = nodes.Single( node => node.Key.Owner == "toolbar:picker" ).Bounds;

        var swatches = nodes
            .Where( node => node.Key.Owner.StartsWith( "toolbar:swatch:", StringComparison.Ordinal ) )
            .Select( node => node.Bounds )
            .ToArray( );

        var feel = nodes.Single( node => node.Key.Owner == "toolbar:pen-feel" ).Bounds;

        // The colour button paints a 28 px square and a chip a 22 px one, each centred in its cell; the chip's selection ring
        // reaches 2.5 px beyond it with a 2 px stroke, so it needs a 29 px cell. The Pen feel chip, inset 4 px in its cell as a
        // value chip is, ends the strip.
        var left = picker.Center.X - 14 - panel.Left;
        var right = panel.Right - (feel.Right - 4);
        Assert.Equal( left, right, 0.5f );
        Assert.True( left >= 8, $"The strip's edges keep at least 8 px, not {left}" );
        Assert.All( swatches, swatch => Assert.True( swatch.Width >= 29, $"A {swatch.Width} px cell clips the selection ring" ) );
    }

    private static Rgba Hex( string text ) => Rgba.TryParseHex( text, out var color ) ? color : throw new ArgumentException( text );

    private static WidgetVisual Visual( IEnumerable<DisplayNode> nodes, string owner ) =>
        Assert.IsType<WidgetVisual>( nodes.Single( node => node.Key.Owner == owner )
            .Payload );
}
