using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary><c>drawing.textHaloColor</c> picks the view the drawing is shown and exported in, and a reload applies it at once.</summary>
public sealed class TextHaloColorTests
{
    [Fact]
    public void TextHalosContrastWithTheInkUntilTheSettingAsksForTheBackground( )
    {
        var s = Scenario.Start( );

        Assert.Same( InkColors.AsDrawn, s.App.Colors );
        Assert.False( s.App.ExportColors.TextHaloOverBackground );

        s.App.ApplyConfiguration( new AppConfig { Drawing = new( ) { TextHaloColor = TextHaloColor.Background } } );

        Assert.True( s.App.Colors.TextHaloOverBackground );
        Assert.True( s.App.ExportColors.TextHaloOverBackground );
        Assert.Same( s.App.Colors, s.App.Colors );
        Assert.Same( InkColors.AsDrawn.WithTextHalo( TextHaloColor.Background ), s.App.Colors );
    }

    /// <summary>
    /// Exports, copies and captures read what the screen shows under a live page, so their text halos come out as on screen; the screen
    /// itself reads what it paints, and the ink view needs nothing.
    /// </summary>
    [Fact]
    public void ExportsCarryWhatTheScreenShowsUnderALivePage( )
    {
        var s = Scenario.Start( new AppConfig { Drawing = new( ) { TextHaloColor = TextHaloColor.Background } } );

        Assert.Equal( new ScreenDesktop( null, new Rect2( 0, 0, 800, 600 ) ), s.App.ExportColors.Desktop );
        Assert.Null( s.App.Colors.Desktop );
        Assert.Same( InkColors.AsDrawn, Scenario
            .Start( )
            .App.ExportColors );
    }

    /// <summary>On a monitor away from the canvas anchor, the screen under a live page is that monitor's own part of the canvas.</summary>
    [Fact]
    public void ExportsOnAnotherMonitorReadItsOwnDesktopArea( )
    {
        var s = Scenario.Start( new AppConfig { Drawing = new( ) { TextHaloColor = TextHaloColor.Background } } );

        s.App.ResizeViewport( new( 640, 540 ), new Vector2( 1000, 0 ) );

        Assert.Equal( new ScreenDesktop( null, new Rect2( 1000, 0, 1640, 540 ) ), s.App.ExportColors.Desktop );
    }

    /// <summary>Copy as image keeps the board it was copied from for its text halos, while its ink in Normal stays as drawn.</summary>
    [Fact]
    public void ACopyKeepsItsBoardForTextHalosOnly( )
    {
        var board = new Backdrop( new Rgba( 0, 0, 0 ), null );
        var background = InkColors.AsDrawn.WithTextHalo( TextHaloColor.Background );

        Assert.Same( InkColors.AsDrawn, InkColors.AsDrawn.Over( board ) );
        Assert.Equal( board, background
            .Over( board )
            .DrawnOn );

        Assert.Equal( new Rgba( 255, 230, 40 ), background
            .Over( board )
            .Ink( new Rgba( 255, 230, 40 ), Backdrop.Live ) );
    }

    /// <summary>The text halo's colour goes with the colour profile and the halo around ink, which keep their own choices.</summary>
    [Fact]
    public void TheTextHaloColourKeepsTheProfileAndTheHaloAroundInk( )
    {
        var s = Scenario.Start( new AppConfig { Drawing = new( ) { TextHaloColor = TextHaloColor.Background } } );

        s
            .Command( CommandNames.ColorProfilePrint )
            .Command( CommandNames.ToggleStrokeHalo );

        Assert.Equal( (ColorProfile.Print, StrokeHalo.Auto, TextHaloColor.Background), (s.App.Colors.Profile, s.App.Colors.Halo, s.App.Colors.TextHalo) );
    }
}
