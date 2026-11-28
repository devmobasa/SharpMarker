using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Notices that offer buttons, as Wayscriber's toasts with actions do: Undo after deleting a page or a board, Restore and Exit in Focus and
/// Presenter mode, the live desktop for Copy text from screen on a board, and Clear on the notice of the drawings a launch restored. Each shows
/// as the toast at the right end of the status band, and each button runs a command the overlay already has, on a press and a release on
/// that same button.
/// </summary>
public sealed partial class NoticeButtonTests
{
    /// <summary>Deleting the shown page names it in a toast whose Undo restores it, drawings and all, as Restore deleted page does.</summary>
    [Fact]
    public void UndoOnTheDeletedPageNoticeBringsThePageBack( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );

        var page = s.Scene.Id;
        s.Command( CommandNames.DeleteScene );

        Assert.NotEqual( page, s.Scene.Id );
        Assert.Null( s.App.State.Notices.Text );
        Assert.Equal( "Page deleted: Page 2", Message( s, "page-deleted" ) );
        Assert.Equal( ["Undo"], Buttons( s, "page-deleted" ) );

        Click( s, "page-deleted:restore_deleted_scene" );

        Assert.Equal( page, s.Scene.Id );
        Assert.Single( s.Scene.Shapes );
        Assert.DoesNotContain( "page-deleted", s.Surfaces );
        Assert.False( s.App.Availability( CommandNames.RestoreDeletedScene )
            .Available );
    }

    /// <summary>A page deleted from the boards panel, not the one shown, offers Undo too, and the page shown stays.</summary>
    [Fact]
    public void APageDeletedByItsIdOffersUndoAndTheShownPageStays( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene );

        var shown = s.Scene.Id;
        var other = s.Session.Document.Scenes[1].Id;
        s.Command( CommandNames.DeleteScene, other );

        Assert.Equal( shown, s.Scene.Id );
        Assert.Equal( "Page deleted: Page 2", Message( s, "page-deleted" ) );

        Click( s, "page-deleted:restore_deleted_scene" );

        Assert.Contains( s.Session.Document.Scenes, page => page.Id == other );
    }

    /// <summary>Deleting a board names it in a toast whose Undo brings it back with its pages, as Restore deleted board does.</summary>
    [Fact]
    public void UndoOnTheDeletedBoardNoticeBringsTheBoardBack( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlW )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );

        var page = s.Scene;
        s.Command( CommandNames.DeleteBoard );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        Assert.Equal( "Board deleted: Whiteboard", Message( s, "board-deleted" ) );
        Assert.Equal( ["Undo"], Buttons( s, "board-deleted" ) );

        Click( s, "board-deleted:restore_deleted_board" );

        Assert.Same( page, s.Scene );
        Assert.Equal( "Restored Whiteboard", s.App.State.Notices.Text );
        Assert.DoesNotContain( "board-deleted", s.Surfaces );
    }

    /// <summary>
    /// A button runs only on a press and a release on it: a press dragged off it, or one begun elsewhere on the toast, does nothing. The toast
    /// takes only its own area, so a stroke beside it draws.
    /// </summary>
    [Fact]
    public void AButtonRunsOnlyOnAPressAndAReleaseOnItAndTheCanvasStaysInteractive( )
    {
        var s = Deleted( );
        var undo = Node( s, "page-deleted:restore_deleted_scene" ).Center;
        var message = Node( s, "page-deleted:label" ).Center;

        s
            .Press( undo.X, undo.Y )
            .Move( message.X, message.Y )
            .Release( );

        s
            .Press( message.X, message.Y )
            .Move( undo.X, undo.Y )
            .Release( );

        Assert.Single( s.Session.Document.Scenes );
        Assert.Contains( "page-deleted", s.Surfaces );

        s
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Contains( "page-deleted", s.Surfaces );
    }

    /// <summary>The toast closes itself after eight seconds; one notice's toast takes the place of another's, so one shows at a time.</summary>
    [Fact]
    public void TheToastClosesAfterEightSecondsAndOneTakesAnothersPlace( )
    {
        var s = Deleted( );

        s.Advance( 7900 );
        Assert.Contains( "page-deleted", s.Surfaces );
        s.Advance( 200 );
        Assert.DoesNotContain( "page-deleted", s.Surfaces );

        s
            .Command( CommandNames.NewScene )
            .Command( CommandNames.DeleteScene )
            .Command( CommandNames.DeleteBoard, BoardId.Whiteboard );

        Assert.Contains( "board-deleted", s.Surfaces );
        Assert.DoesNotContain( "page-deleted", s.Surfaces );
    }

    /// <summary>Like the rest of the chrome, the toast slides aside from a stroke drawn near it, and comes home once the stroke is done.</summary>
    [Fact]
    public void TheToastSlidesAsideFromAStrokeNearIt( )
    {
        var s = Deleted( );
        var toast = Node( s, "page-deleted" );

        s
            .Press( toast.Center.X, toast.Top - 20 )
            .Move( toast.Center.X + 10, toast.Top - 16 )
            .Advance( 200 );

        Assert.NotEqual( default, Offset( s, "page-deleted" ) );

        s
            .Release( )
            .Advance( 700 )
            .Advance( 300 );

        Assert.Equal( default, Offset( s, "page-deleted" ) );
    }

    /// <summary>A second page, deleted, with the toast that offers it back.</summary>
    private static Scenario Deleted( ) => Scenario
        .Start( )
        .Command( CommandNames.NewScene )
        .Command( CommandNames.DeleteScene );

    private static string? Message( Scenario s, string toast ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == toast + ":label" )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .SingleOrDefault( )?.Label;

    private static string[] Buttons( Scenario s, string toast ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( toast + ":", StringComparison.Ordinal ) )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Where( widget => widget.Kind == WidgetKinds.ActionButton )
            .Select( widget => widget.Label )
    ];

    private static Rect2 Node( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner ).Bounds;

    private static Vector2 Offset( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner ).Offset;

    private static void Click( Scenario s, string owner )
    {
        var button = Node( s, owner ).Center;

        s
            .Press( button.X, button.Y )
            .Release( );
    }
}
