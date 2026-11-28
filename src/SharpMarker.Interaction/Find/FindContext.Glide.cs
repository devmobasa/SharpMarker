using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Find;

/// <summary>
/// A match off the screen comes into view with a short slide, so it is clear where it was: the board moves, or on a live page the view
/// pans, easing out over <see cref="GlideMs"/>. Reduced motion moves at once. Another step, closing Find, a page change or a frame that must be
/// still finishes the slide where it was going, so nothing is left half-way, and a slide only ever moves the page it began on.
/// </summary>
internal sealed partial class FindContext
{
    private const double GlideMs = 350;

    private FrameSchedule? _glide;

    private Vector2 _glideTotal;

    private Vector2 _glideApplied;

    private bool _glideMovesBoard;

    private SceneId _glideScene;

    internal bool IsGliding => _glide is not null;

    internal long? GlideDue => _glide?.Due;

    /// <summary>Starts moving the board, or the view, by <paramref name="delta"/>; at once with reduced motion.</summary>
    private void Glide( Vector2 delta )
    {
        _glideTotal = delta;
        _glideApplied = default;
        _glideMovesBoard = owner.Scenes.BoardMovable;
        _glideScene = Page;
        _glide = new( Clock, Clock.Timestamp, FrameSchedule.FrameMs );
        if ( owner.State.Config.Ui.MotionReduced )
        {
            FinishGlide( );
        }
    }

    /// <summary>Moves the slide on to where it is due at <paramref name="now"/>, and asks for the next frame until it ends.</summary>
    internal void AdvanceGlide( long now )
    {
        if ( _glide is not { } glide || !glide.Reached( now ) )
        {
            return;
        }

        if ( Page != _glideScene )
        {
            _glide = null;

            return;
        }

        var elapsed = glide.Elapsed( now );
        if ( elapsed >= GlideMs )
        {
            FinishGlide( );

            return;
        }

        var amount = 1 - MathF.Pow( 1 - ( float ) (elapsed / GlideMs), 3 );
        StepGlide( _glideTotal * amount );
        glide.WakeAt( FrameSchedule.NextFrame( elapsed, GlideMs ) );
    }

    /// <summary>Ends a slide where it was going and keeps where the board ends, as a move by hand does.</summary>
    internal void FinishGlide( )
    {
        if ( _glide is null )
        {
            return;
        }

        _glide = null;
        if ( Page != _glideScene )
        {
            return;
        }

        StepGlide( _glideTotal );
        if ( _glideMovesBoard )
        {
            owner.Scenes.SettleBoard( );
        }
    }

    /// <summary>Moves by what is left to reach <paramref name="reached"/> of the whole slide, so a move by hand meanwhile is kept.</summary>
    private void StepGlide( Vector2 reached )
    {
        var step = new Vector2( reached.X - _glideApplied.X, reached.Y - _glideApplied.Y );
        _glideApplied = reached;
        if ( _glideMovesBoard )
        {
            owner.Scenes.MoveBoard( step );
        }
        else
        {
            owner.ChangeView( Viewport.PanBy( step ) );
        }
    }
}
