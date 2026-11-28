using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A toast stands only while its button still does what its notice says; whatever changes that retires it.</summary>
public sealed partial class NoticeButtonTests
{
    /// <summary>
    /// Restoring the board a toast names some other way retires its Undo, even when no page changes, as for an empty board. Otherwise Undo
    /// would restore the board deleted before it, here Blackboard, under a notice that names Whiteboard. The notice that follows names the
    /// board restored, not the one shown.
    /// </summary>
    [Fact]
    public void RestoringTheDeletedBoardAnotherWayRetiresItsUndoEvenWithoutAPageChange( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.DeleteBoard, BoardId.Blackboard )
            .Command( CommandNames.DeleteBoard, BoardId.Whiteboard );

        var shown = s.Scene.Id;
        Assert.Equal( "Board deleted: Whiteboard", Message( s, "board-deleted" ) );

        s.Command( CommandNames.RestoreDeletedBoard );

        Assert.Equal( shown, s.Scene.Id );
        Assert.NotNull( s.Session.Document.FindBoard( BoardId.Whiteboard ) );
        Assert.Null( s.Session.Document.FindBoard( BoardId.Blackboard ) );
        Assert.Equal( "Restored Whiteboard", s.App.State.Notices.Text );
        Assert.DoesNotContain( "board-deleted", s.Surfaces );
    }

    /// <summary>
    /// A page's toast stands through a change that leaves its page the one Undo restores, such as an unrelated board coming back, and its
    /// Undo then restores that very page.
    /// </summary>
    [Fact]
    public void APagesUndoStandsWhileItsPageIsTheOneUndoRestores( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.DeleteBoard, BoardId.Blackboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene );

        var page = s.Session.Document.Scenes[1].Id;
        s
            .Command( CommandNames.DeleteScene, page )
            .Command( CommandNames.RestoreDeletedBoard );

        Assert.Equal( "Restored Blackboard", s.App.State.Notices.Text );
        Assert.Contains( "page-deleted", s.Surfaces );

        Click( s, "page-deleted:restore_deleted_scene" );

        Assert.Contains( s.Session.Document.Scenes, scene => scene.Id == page );
    }

    /// <summary>The mode's toast goes with its mode, however the mode ends, here by a key that shows the status line.</summary>
    [Fact]
    public void TheModesToastGoesWithItsModeHoweverItEnds( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleFocusMode );

        s.PressDefaultKey( CommandNames.ToggleStatusBar, "F12" );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.DoesNotContain( "chrome-mode", s.Surfaces );
    }
}
