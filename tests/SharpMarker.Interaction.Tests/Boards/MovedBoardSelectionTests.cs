using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Wayscriber issue 422: on a board moved with Space+drag or zoomed in, a dragged or nudged selection jumped, because its canvas position was
/// clamped against screen pixels; its fix also found the drag stopped at the visible edge. The board here moves so far that the shape's canvas
/// position lies outside the screen's pixel size, and the selection follows the pointer and the nudge past the edge of the output.
/// </summary>
public sealed class MovedBoardSelectionTests
{
    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    public void ASelectionFollowsThePointerAndTheNudgePastTheEdgeOfAMovedBoard( float zoom )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.Space )
            .Press( 700, 500 )
            .Move( 400, 300 )
            .Move( 100, 100 )
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        Assert.Equal( new Vector2( 600, 400 ), s.App.State.Viewport.Offset );

        if ( zoom > 1 )
        {
            s.Scroll( MathF.Log( zoom ) / MathF.Log( 1.1f ), Modifiers.Ctrl | Modifiers.Alt );
        }

        Assert.Equal( zoom, s.App.State.Viewport.Zoom, 3 );

        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 300 )
            .Move( 350, 330 )
            .Move( 400, 360 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 350, 330 )
            .Release( );

        Assert.Single( s.App.State.Selection );
        var before = Bounds( s );

        // A drag of 440 by 60 screen pixels moves the shape that far on the screen, its right side 40 past the edge of the output.
        s
            .Press( 350, 330 )
            .Move( 570, 360 )
            .Move( 790, 390 )
            .Release( );

        var dragged = Bounds( s );
        var view = s.App.State.Viewport;
        var start = view.ToScreen( before );
        var end = view.ToScreen( dragged );
        Assert.Equal( 440, end.Left - start.Left, 1 );
        Assert.Equal( 60, end.Top - start.Top, 1 );

        // An arrow nudge moves it one screen pixel, and Shift+arrow ten, past the edge too; while zoomed the arrows pan the view unless the
        // zoom is locked.
        if ( zoom > 1 )
        {
            s.Command( CommandNames.ToggleZoomLock );
        }

        s
            .Key( TestKeys.ArrowRight )
            .Key( "Shift+ArrowDown" );

        var nudged = Bounds( s );
        Assert.Equal( 1, (nudged.Left - dragged.Left) * view.Zoom, 2 );
        Assert.Equal( 10, (nudged.Top - dragged.Top) * view.Zoom, 2 );

        // End brings its right side back to the edge of the output, wherever the board was moved to.
        s.Key( TestKeys.End );
        Assert.Equal( view.Size.Width, view.ToScreen( Bounds( s ) ).Right, 2 );
    }

    private static Rect2 Bounds( Scenario s ) => s.App.State.Kinds.SelectionBounds( s.Scene.Shapes, s.App.State.ShapeContext )!.Value;
}
