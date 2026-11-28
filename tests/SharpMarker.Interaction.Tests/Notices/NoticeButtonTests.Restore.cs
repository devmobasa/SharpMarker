using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The restore notice, as Wayscriber's: after a launch restored a session, drawings that came back on the live desktop, where they now sit
/// over whatever is on screen, are counted in a notice whose Clear clears that page as Clear drawings does, in one undoable step.
/// </summary>
public sealed partial class NoticeButtonTests
{
    [Fact]
    public void DrawingsRestoredOnTheLiveDesktopAreCountedAndClearClearsThemUndoably( )
    {
        var s = Drawn( 7 );

        Assert.True( s.App.AnnounceRestoredDrawings( ) );
        Assert.Equal( "Restored 7 annotations from last session", Message( s, "recoveries" ) );
        Assert.Equal( ["Keep", "Clear", "Later"], Buttons( s, "recoveries" ) );

        Click( s, "recoveries:clear_canvas" );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( "Cleared 7 drawings · Ctrl+Z to undo", ResultButtonTests.Message( s ) );
        Assert.DoesNotContain( "recoveries", s.Surfaces );

        s.Key( TestKeys.CtrlZ );
        Assert.Equal( 7, s.Scene.Shapes.Length );
    }

    [Fact]
    public void OneRestoredDrawingReadsInTheSingular( )
    {
        var s = Drawn( 1 );

        Assert.True( s.App.AnnounceRestoredDrawings( ) );
        Assert.Equal( "Restored 1 annotation from last session", Message( s, "recoveries" ) );
    }

    /// <summary>An empty page has nothing to clear, and a board's own background hides the desktop, so neither is announced.</summary>
    [Fact]
    public void AnEmptyPageAndABoardStayQuiet( )
    {
        var s = Scenario.Start( );

        Assert.False( s.App.AnnounceRestoredDrawings( ) );

        s
            .Key( TestKeys.CtrlW )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );

        Assert.False( s.App.AnnounceRestoredDrawings( ) );
        Assert.DoesNotContain( "restored", s.Surfaces );
    }

    /// <summary>
    /// Clear acts on the page shown, so the notice stays while that page does, as edits on it go on, and closes once another page shows, never
    /// to come back.
    /// </summary>
    [Fact]
    public void TheNoticeStaysWithItsPageAndClosesWhenAnotherShows( )
    {
        var s = Drawn( 2 );
        s.App.AnnounceRestoredDrawings( );

        s
            .Press( 500, 300 )
            .Move( 560, 340 )
            .Release( );

        Assert.Contains( "recoveries", s.Surfaces );

        s
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        Assert.Equal( 3, s.Scene.Shapes.Length );
    }

    [Fact]
    public void TheRestoreNoticeSpeaksChinese( )
    {
        var s = Drawn( 7, UiText.SimplifiedChinese );

        Assert.True( s.App.AnnounceRestoredDrawings( ) );
        Assert.Equal( "已从上次会话恢复 7 条标注", Message( s, "recoveries" ) );
        Assert.Equal( ["保留", "清空", "稍后"], Buttons( s, "recoveries" ) );
    }

    /// <summary>The live desktop's page with <paramref name="strokes"/> strokes on it, as a launch would restore it.</summary>
    private static Scenario Drawn( int strokes, UiText? text = null )
    {
        var s = Scenario.Start( uiText: text );
        for ( var index = 0; index < strokes; index++ )
        {
            s
                .Press( 100 + 60 * index, 250 )
                .Move( 140 + 60 * index, 300 )
                .Release( );
        }

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        Assert.Equal( strokes, s.Scene.Shapes.Length );

        return s;
    }
}
