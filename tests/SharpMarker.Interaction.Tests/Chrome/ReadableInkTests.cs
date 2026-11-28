using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Ink hard to see on the page's board: the toolbar's colour button shows a warning dot and its tooltip names the board, and the pen's
/// colour picker says so under its preview with Make readable. The live desktop, readable ink, highlighters, haloed ink and colours that
/// are not ink stay quiet.
/// </summary>
public sealed class ReadableInkTests
{
    private const string Yellow = "#FFD60A";

    private const int TooltipDelayMilliseconds = 1500;

    [Fact]
    public void YellowPenOnTheWhiteboardMarksTheColourButtonAndNamesTheBoard( )
    {
        var s = Board( CommandNames.ToggleWhiteboard );
        SetPen( s, Yellow );

        Assert.True( Button( s ).Warning );
        Assert.Equal( "Colour · hard to see on Whiteboard", Tooltip( s ) );
    }

    [Fact]
    public void NavyOnTheBlackboardIsHardToSeeAndRedOnTheWhiteboardIsNot( )
    {
        var black = Board( CommandNames.ToggleBlackboard );
        SetPen( black, "#000080" );
        var white = Board( CommandNames.ToggleWhiteboard );
        SetPen( white, "#FF4040" );

        Assert.True( Button( black ).Warning );
        Assert.False( Button( white ).Warning );
        Assert.Equal( "Colour · choose any colour", Tooltip( white ) );
    }

    [Fact]
    public void TheLiveDesktopHasNoKnownBackgroundAndStaysQuiet( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) );
        SetPen( s, Yellow );

        Assert.False( Button( s ).Warning );
    }

    [Fact]
    public void HighlightersAreMeantToBePale( )
    {
        var s = Board( CommandNames.ToggleWhiteboard ).Command( CommandNames.EnterHighlighterMode );
        SetPen( s, Yellow );

        Assert.False( Button( s ).Warning );
    }

    [Theory]
    [InlineData( StrokeHalo.On )]
    [InlineData( StrokeHalo.Auto )]
    public void TheStrokeHaloKeepsFaintPenInkReadable( StrokeHalo halo )
    {
        var config = new AppConfig { Drawing = new( ) { StrokeHalo = halo } };
        var s = Board( CommandNames.ToggleWhiteboard, config );
        SetPen( s, Yellow );

        Assert.False( Button( s ).Warning );
    }

    [Fact]
    public void ThePickerSaysWhyAndMakeReadableChangesOnlyLightness( )
    {
        var s = OklchPickerTests.Picker( Yellow, Board( CommandNames.ToggleWhiteboard ) );
        var hint = Assert.IsType<WidgetVisual>( Node( s, "picker:warning" ) );
        Assert.Equal( "Hard to see on Whiteboard", hint.Label );
        Assert.True( hint.Warning );
        var before = Oklch.FromRgba( OklchPickerTests.Pen( s ) );

        var fix = s
            .App.Build( )
            .Single( node => node.Key.Owner == "picker:fix" ).Bounds;

        s
            .Press( fix.Center.X, fix.Center.Y )
            .Release( );

        var after = Oklch.FromRgba( OklchPickerTests.Pen( s ) );
        Assert.True( after.Lightness < before.Lightness - 0.1 );
        Assert.InRange( OklchPickerTests.HueDistance( before.Hue, after.Hue ), 0, 3 );
        Assert.False( InkContrast.IsHardToSee( OklchPickerTests.Pen( s ), BoardColors.Whiteboard ) );
        Assert.Null( Node( s, "picker:warning" ) );
        Assert.False( Button( s ).Warning );
    }

    [Fact]
    public void APickerForAPaletteSwatchSaysNothingAboutReadability( )
    {
        var s = Board( CommandNames.ToggleWhiteboard );
        var swatch = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:swatch:0" ).Bounds;

        s
            .Press( swatch.Center.X, swatch.Center.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right )
            .Key( TestKeys.CtrlA )
            .Text( Yellow );

        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Null( Node( s, "picker:warning" ) );
    }

    private static Scenario Board( string command, AppConfig? config = null ) => Scenario
        .Start( config, size: new( 1280, 900 ) )
        .Command( command )
        .Command( CommandNames.EnterPenMode );

    /// <summary>Sets the pen's colour as a user does: the toolbar's colour button, a typed hex, Enter.</summary>
    private static void SetPen( Scenario s, string hex )
    {
        OklchPickerTests.Picker( hex, s );
        s.Key( TestKeys.Enter );
    }

    private static WidgetVisual Button( Scenario s ) => Assert.IsType<WidgetVisual>( Node( s, "toolbar:picker" ) );

    private static object? Node( Scenario s, string owner ) => s
        .App.Build( )
        .SingleOrDefault( node => node.Key.Owner == owner )?.Payload;

    private static string Tooltip( Scenario s )
    {
        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:picker" ).Bounds;

        s
            .Move( 0, 0 )
            .Move( chip.Center.X, chip.Center.Y )
            .Advance( TooltipDelayMilliseconds );

        return Assert.IsType<WidgetVisual>( Node( s, "toolbar:tooltip" ) ).Label;
    }
}
