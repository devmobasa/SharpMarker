using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// <c>overlay.paletteNoticeMs</c>, after Wayscriber 0.9's <c>command_palette_toast_duration_ms</c>: a command run from the palette is named
/// in the status line for that long. 0, no notice, is the default.
/// </summary>
public sealed class PaletteNoticeTests
{
    [Fact]
    public void ByDefaultThePaletteNamesNothingItRuns( )
    {
        var s = RunHighlighter( new AppConfig( ) );

        Assert.Equal( Tool.Highlighter, s.Session.Tools.CurrentTool );
        Assert.Null( s.App.State.Notices.Text );
    }

    [Fact]
    public void ADurationNamesTheCommandForThatLong( )
    {
        var s = RunHighlighter( Notices( 1500 ) );
        var label = s.App.Commands.Get( CommandNames.EnterHighlighterMode ).Label;

        Assert.Equal( label, s.App.State.Notices.Text );

        s.Advance( 1400 );
        Assert.Equal( label, s.App.State.Notices.Text );

        s.Advance( 200 );
        Assert.Null( s.App.State.Notices.Text );
    }

    [Fact]
    public void ACommandsOwnNoticeTakesThePlaceOfItsName( )
    {
        var s = Scenario
            .Start( Notices( 1500 ) )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Clear drawings" )
            .Key( TestKeys.Enter );

        Assert.Empty( s.Scene.Shapes );
        Assert.NotEqual( s.App.Commands.Get( CommandNames.ClearCanvas )
            .Label, s.App.State.Notices.Text );

        Assert.Equal( "Cleared 1 drawing · Ctrl+Z to undo", ResultButtonTests.Message( s ) );
    }

    [Fact]
    public void ACommandRunByItsKeyIsNotNamed( )
    {
        var s = Scenario
            .Start( Notices( 1500 ) )
            .Command( CommandNames.EnterHighlighterMode );

        Assert.Null( s.App.State.Notices.Text );
    }

    private static Scenario RunHighlighter( AppConfig config ) => Scenario
        .Start( config )
        .Command( CommandNames.OpenCommandPalette )
        .Text( "Highlighter" )
        .Key( TestKeys.Enter );

    private static AppConfig Notices( int milliseconds ) => new( ) { Overlay = new( ) { PaletteNoticeMs = milliseconds } };
}
