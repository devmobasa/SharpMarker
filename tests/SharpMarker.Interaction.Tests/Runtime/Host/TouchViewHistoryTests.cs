using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchViewHistoryTests
{
    private static readonly BoardBackground Colour = new( new( 30, 60, 90 ) );

    [Theory]
    [InlineData( CommandNames.Undo, CommandNames.Redo, false )]
    [InlineData( CommandNames.Redo, CommandNames.Undo, true )]
    [InlineData( CommandNames.UndoAll, CommandNames.RedoAll, false )]
    [InlineData( CommandNames.RedoAll, CommandNames.UndoAll, true )]
    [InlineData( CommandNames.UndoAllDelayed, CommandNames.RedoAllDelayed, false )]
    [InlineData( CommandNames.RedoAllDelayed, CommandNames.UndoAllDelayed, true )]
    [InlineData( CommandNames.CustomUndo, CommandNames.CustomRedo, false )]
    [InlineData( CommandNames.CustomRedo, CommandNames.CustomUndo, true )]
    public void BackdropHistorySavesTheBoardMoveBeforePublishingAndRestoresItsPosition( string first, string restore, bool redoFirst )
    {
        var touch = new TouchViewDriver( false, session: BackdropHistory( redoFirst ) );
        var page = touch.Scenario.Scene.Id;
        Assert.Equal( BoardId.Overlay, touch.Scenario.Scene.Board );
        Assert.Equal( Colour, touch.Scenario.Scene.Background );
        touch.Join( );
        touch.Move( 320, 520 );
        var moved = touch.App.State.Viewport.Offset;
        Assert.Equal( new Vector2( -20, 0 ), moved );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.True( touch.App.IsViewGestureActive );
        Assert.False( touch.App.State.Session.PageOffsets.ContainsKey( page ) );

        touch.Scenario.Command( first );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.Equal( moved, touch.App.State.Session.PageOffsets[page] );
        touch.Scenario.Advance( touch.App.State.Config.Drawing.ReplayStepMs );
        Assert.IsType<InheritBackground>( touch.Scenario.Scene.Background );
        Assert.True( touch.App.State.Backdrop.IsLive );
        Assert.Equal( moved, touch.App.State.Session.PageOffsets[page] );
        Assert.Equal( default, touch.App.State.Viewport.Offset );
        var live = touch.App.State.Viewport;
        touch.Move( 280, 560 );
        touch.Down( 3, 600 );
        touch.MoveOne( 3, 650, 350, 71 );
        Assert.Equal( live, touch.App.State.Viewport );
        Assert.False( touch.App.State.HasPreview );
        Assert.Empty( touch.Scenario.Scene.Shapes );

        touch.Scenario.Command( restore );
        touch.Scenario.Advance( touch.App.State.Config.Drawing.ReplayStepMs );
        Assert.Equal( Colour, touch.Scenario.Scene.Background );
        Assert.Equal( moved, touch.App.State.Session.PageOffsets[page] );
        Assert.Equal( moved, touch.App.State.Viewport.Offset );
        var restored = touch.App.State.Viewport;
        touch.Move( 300, 580 );
        Assert.Equal( restored, touch.App.State.Viewport );
        touch.Up( 1, 300 );
        touch.Up( 2, 580 );
        touch.Up( 3, 650, 350 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        touch.Down( 4, 600 );
        touch.MoveOne( 4, 650, 350, 71 );
        touch.Up( 4, 650, 350 );
        Assert.Single( touch.Scenario.Scene.Shapes );
    }

    [Theory]
    [InlineData( CommandNames.ReplayDrawing )]
    [InlineData( CommandNames.ExportReplayGif )]
    [InlineData( CommandNames.ExportReplayMp4 )]
    public void OpeningAHistoryPlayerSettlesTheBoardBeforeReadingTheReplaySession( string command )
    {
        var touch = new TouchViewDriver( );
        touch.Scenario
            .Press( 100, 100 )
            .Move( 160, 140 )
            .Release( );
        touch.Join( );
        touch.Move( 320, 520 );
        var view = touch.App.State.Viewport;
        touch.Scenario.Command( command );

        Assert.False( touch.App.IsViewGestureActive );
        Assert.Equal( view.Offset, touch.App.State.Session.PageOffsets[touch.Scenario.Scene.Id] );
        Assert.NotNull( touch.App.State.Replay );
        touch.Move( 340, 540 );
        touch.Down( 3, 600 );
        Assert.Equal( view, touch.App.State.Viewport );
        Assert.Single( touch.Scenario.Scene.Shapes );
        Assert.False( touch.App.State.HasPreview );
    }

    [Theory]
    [InlineData( CommandNames.Undo )]
    [InlineData( CommandNames.Redo )]
    [InlineData( CommandNames.UndoAll )]
    [InlineData( CommandNames.RedoAll )]
    [InlineData( CommandNames.UndoAllDelayed )]
    [InlineData( CommandNames.RedoAllDelayed )]
    [InlineData( CommandNames.CustomUndo )]
    [InlineData( CommandNames.CustomRedo )]
    [InlineData( CommandNames.ReplayDrawing )]
    public void RefusedHistoryAlsoSettlesAndSpendsTouch( string command )
    {
        var touch = new TouchViewDriver( );
        touch.Join( );
        touch.Move( 320, 520 );
        var view = touch.App.State.Viewport;
        touch.Scenario.Command( command );

        Assert.False( touch.App.IsViewGestureActive );
        Assert.False( touch.App.Availability( command ).Available );
        Assert.Equal( view.Offset, touch.App.State.Session.PageOffsets[touch.Scenario.Scene.Id] );
        touch.Move( 340, 540 );
        Assert.Equal( view, touch.App.State.Viewport );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }

    private static Session BackdropHistory( bool redo )
    {
        var session = Session.Create( );
        Background after = Colour;
        if ( redo )
        {
            var before = session.Document.Active with { Background = Colour };
            session = session with { Document = session.Document with { Scenes = [before] } };
            after = new InheritBackground( );
        }

        var kinds = KindCatalog.Create( );
        var changed = DocumentEdits.SetBackground( session, session.Document.ActiveScene, after, kinds );
        Assert.True( changed.Success );
        if ( redo )
        {
            return HistoryEdits.Undo( changed.Value, session.Document.ActiveScene, kinds ).Value;
        }

        return changed.Value;
    }
}
