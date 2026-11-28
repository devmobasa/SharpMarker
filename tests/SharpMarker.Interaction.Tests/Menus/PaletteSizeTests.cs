using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The palette grows and shrinks with its keys or Ctrl and the wheel while it is open, keeps that size, and takes the pointer where it is
/// drawn. It stops at its limits and at the edge of the output, and nothing else on screen changes size.
/// </summary>
public sealed class PaletteSizeTests
{
    private const float DefaultWidth = 560;

    [Fact]
    public void CtrlEqualsGrowsTheOpenPaletteAndKeepsTheSize( )
    {
        var s = Open( );

        s.Key( TestKeys.CtrlEqual );

        Assert.Equal( DefaultWidth * 1.1f, Panel( s ).Width, 2 );
        Assert.Equal( 1.1f, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config.Overlay.PaletteScale );
        Assert.Equal( 1.1f, s.App.State.Config.Overlay.PaletteScale );
        Assert.Equal( "Palette size 110%", s.App.State.Notices.Text );
    }

    [Fact]
    public void TheShiftedPlusGrowsItAndCtrlMinusShrinksIt( )
    {
        var s = Open( );

        s.Send( new KeyEvent( 1, KeyCode.Equal, "", true, false, Modifiers.Ctrl | Modifiers.Shift ) );
        s.Send( new KeyEvent( 2, KeyCode.Equal, "", true, false, Modifiers.Ctrl | Modifiers.Shift ) );
        Assert.Equal( 1.2f, s.App.State.Config.Overlay.PaletteScale );

        s.Key( TestKeys.CtrlMinus );
        Assert.Equal( 1.1f, s.App.State.Config.Overlay.PaletteScale );
    }

    [Fact]
    public void CtrlZeroGoesBackToTheDefaultSize( )
    {
        var s = Open( 2 );

        s.Key( TestKeys.CtrlZero );

        Assert.Equal( 1, s.App.State.Config.Overlay.PaletteScale );
        Assert.Equal( DefaultWidth, Panel( s ).Width, 2 );
    }

    [Fact]
    public void CtrlAndTheWheelSizeItWhileTheWheelAloneScrollsItsRows( )
    {
        var s = Open( );
        var panel = Panel( s );
        var rows = Rows( s );

        s
            .Move( panel.Left + 40, panel.Top + 80 )
            .Scroll( -3 );

        Assert.Equal( 1, s.App.State.Config.Overlay.PaletteScale );
        Assert.NotEqual( rows, Rows( s ) );

        s.Scroll( 2, Modifiers.Ctrl );
        Assert.Equal( 1.2f, s.App.State.Config.Overlay.PaletteScale );
    }

    [Fact]
    public void ResizingKeepsTheQueryAndLeavesThePaletteOpen( )
    {
        var s = Open( );
        s.Text( "undo" );
        var rows = Rows( s );

        s
            .Key( TestKeys.CtrlEqual )
            .Key( TestKeys.CtrlMinus )
            .Key( TestKeys.CtrlZero );

        Assert.Equal( rows, Rows( s ) );
        Assert.Equal( "undo", s.App.Router.TextInput?.Text );
    }

    [Fact]
    public void AtItsLimitsAKeyChangesNothingAndSavesNothing( )
    {
        var s = Open( PaletteScaleLimits.Maximum );
        s.Key( TestKeys.CtrlEqual );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Null( s.App.State.Notices.Text );

        var small = Open( PaletteScaleLimits.Minimum );
        small.Key( TestKeys.CtrlMinus );

        Assert.Empty( small.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void ItNeverGrowsPastTheOutputAndOneKeyBringsItBackFromThere( )
    {
        var size = new Size2( 800, 500 );
        var s = Open( PaletteScaleLimits.Maximum, size );

        var panel = Panel( s );
        Assert.True( panel.Right <= size.Width && panel.Bottom <= size.Height, $"{panel} leaves {size}" );
        Assert.True( panel.Width < DefaultWidth * PaletteScaleLimits.Maximum );

        s.Key( TestKeys.CtrlMinus );

        Assert.True( Panel( s ).Width < panel.Width, "The key must not wait out the sizes that do not fit" );
    }

    [Fact]
    public void CtrlZeroResetsASavedSizeTheOutputWasTooSmallToShow( )
    {
        var s = Open( PaletteScaleLimits.Maximum, new( 800, 400 ) );

        s.Key( TestKeys.CtrlZero );

        Assert.Equal( 1, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config.Overlay.PaletteScale );
    }

    [Fact]
    public void AWheelTurnThatMakesNoWholeNotchLeavesAFittedSizeAlone( )
    {
        var s = Open( PaletteScaleLimits.Maximum, new( 1920, 580 ) );
        var panel = Panel( s );
        var middle = new Point2( (panel.Left + panel.Right) / 2, (panel.Top + panel.Bottom) / 2 );

        s.Send( new Scrolled( 1, middle, ScrollAxis.Vertical, 0.1f, ScrollSource.Continuous, Modifiers.Ctrl ) );
        s.Send( new Scrolled( 2, middle, ScrollAxis.Horizontal, 1, ScrollSource.Continuous, Modifiers.Ctrl ) );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( panel, Panel( s ) );
    }

    [Theory]
    [InlineData( -0.75f, 1, 1.1f )]
    [InlineData( 0.75f, 0.25f, 1 )]
    public void ScrollingLeavesNothingBehindForTheNextResize( float scrolled, float resized, float size )
    {
        var s = Open( );
        var panel = Panel( s );
        var middle = new Point2( (panel.Left + panel.Right) / 2, (panel.Top + panel.Bottom) / 2 );

        s.Send( new Scrolled( 1, middle, ScrollAxis.Vertical, scrolled, ScrollSource.Continuous, Modifiers.None ) );
        s.Send( new Scrolled( 2, middle, ScrollAxis.Vertical, resized, ScrollSource.Continuous, Modifiers.Ctrl ) );

        Assert.Equal( size, s.App.State.Config.Overlay.PaletteScale );
    }

    [Fact]
    public void AClickCountsWhereTheLargerPaletteIsDrawn( )
    {
        var s = Open( 2 );
        var panel = Panel( s );

        // Below the bottom of the default size's panel, so that a click measured at the default size would fall outside and close it.
        s
            .Press( panel.Left + 20, panel.Bottom - 8 )
            .Release( );

        Assert.True( IsOpen( s ) );

        s
            .Press( panel.Left - 20, panel.Top )
            .Release( );

        Assert.False( IsOpen( s ) );
    }

    [Fact]
    public void TheRowClickedIsTheOneDrawnUnderThePointer( )
    {
        var s = Open( 2 );
        var row = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } )
            .ElementAt( 3 );

        s.Move( row.Bounds.Left + 40, (row.Bounds.Top + row.Bounds.Bottom) / 2 );

        var hovered = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command, Hovered: true } )
            .Key;

        Assert.Equal( row.Key, hovered );
    }

    [Fact]
    public void ThePalettesOwnKeyStillClosesItWhateverThatKeyIs( )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { AnimatePalette = false },
            Keybindings = new AppConfig( ).Keybindings.SetItem( new( "input.open-command-palette" ), ["Ctrl+="] )
        };

        var s = Scenario
            .Start( config, size: new( 1920, 1080 ) )
            .Command( CommandNames.OpenCommandPalette );

        s.Key( TestKeys.CtrlEqual );

        Assert.False( IsOpen( s ) );
        Assert.Equal( 1, s.App.State.Config.Overlay.PaletteScale );
    }

    [Fact]
    public void OnlyThePaletteChangesSize( )
    {
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { PaletteScale = 2 } }, size: new( 1920, 1080 ) )
            .Command( CommandNames.ToggleHelp );

        var help = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "help:", StringComparison.Ordinal ) );

        Assert.All( help, node => Assert.Equal( 1, node.CoordinateScale ) );
    }

    private static Scenario Open( float scale = PaletteScaleLimits.Default, Size2? size = null ) => Scenario
        .Start( new AppConfig { Overlay = new( ) { AnimatePalette = false, PaletteScale = scale } }, size: size ?? new( 1920, 1080 ) )
        .Command( CommandNames.OpenCommandPalette );

    private static Rect2 Panel( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.PalettePanel )
        .Bounds;

    private static bool IsOpen( Scenario s ) => s
        .App.Build( )
        .Any( node => node.Key.Owner == TestNodeNames.PalettePanel );

    private static string[] Rows( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Select( visual => visual.Label )
    ];
}
