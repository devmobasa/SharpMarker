using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class SceneCommands
{
    /// <summary>Where the boards panel grows from: the board peek, else the board badge, else the middle of the view.</summary>
    private Point2 PanelOrigin( )
    {
        var peek = State.Surfaces.Items
            .OfType<BoardPeekSurface>( )
            .FirstOrDefault( );

        if ( peek is not null )
        {
            return peek.MotionOrigin;
        }

        var badge = State.Surfaces.Items
            .OfType<BoardBadgeSurface>( )
            .FirstOrDefault( );

        return badge?.Resting?.Center ?? new Point2( State.Viewport.Size.Width / 2, State.Viewport.Size.Height / 2 );
    }

    private PageTransitionVisual SnapshotBeforeSwitch( )
    {
        var scene = State.Scene;
        var view = State.Viewport;

        return new( scene, State.Backdrop, view, scene, State.Backdrop, view, 0, 0, State.Backdrop.IsLive );
    }

    private void AnimateSwitch( PageTransitionVisual before )
    {
        State.Surfaces.Remove( PageTransitionSurface.SurfaceId );
        if ( State.Config.Ui.MotionReduced || before.Previous.Id == State.Scene.Id )
        {
            return;
        }

        var after = State.Scene;
        var direction = State.Session.Document.Scenes.IndexOf( after ) > State.Session.Document.Scenes.IndexOf( before.Previous ) ? 1 : -1;
        var fade = before.Previous.Board != after.Board || before.Before.IsLive || State.Backdrop.IsLive;
        var snapshot = before with { Next = after, After = State.Backdrop, NextView = State.Viewport, Direction = direction, FadeOnly = fade };
        State.Surfaces.Push( new PageTransitionSurface( _owner.CanvasView, snapshot ) );
    }
}
