using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class PanelContext
{
    private (long Session, long Chrome, bool Board)? _panBackdrop;

    public SceneId PanPage => _owner.State.Scene.Id;

    public bool PillPanRelevant => _owner.State.Config.Touch.Gestures == true || _owner.TouchInput.HasTouched || _owner.TouchInput.HasUsedPen;

    public bool PillPanAvailable
    {
        get
        {
            var view = _owner.State.Viewport;

            return !view.Locked && (ReadPanBoard( ) ? _owner.State.Config.Boards.PanEnabled : view.Zoom > 1);
        }
    }

    public bool MotionReduced => _owner.State.Config.Ui.MotionReduced;

    public void SettlePillMotion( ) => _owner.State.Surfaces.Find<ZoomPillSurface>( )?.SettleMotion( );

    public bool CanMovePillView( Vector2 delta )
    {
        if ( !PillPanAvailable )
        {
            return false;
        }

        var view = _owner.State.Viewport;
        if ( ReadPanBoard( ) )
        {
            return CanShift( view.Offset.X, -delta.X / view.Zoom, -Viewport.MaxOffset, Viewport.MaxOffset ) ||
                CanShift( view.Offset.Y, -delta.Y / view.Zoom, -Viewport.MaxOffset, Viewport.MaxOffset );
        }

        return CanShift( view.Pan.X, delta.X, -(view.Zoom - 1) * view.Size.Width, 0 ) ||
            CanShift( view.Pan.Y, delta.Y, -(view.Zoom - 1) * view.Size.Height, 0 );
    }

    public Outcome MovePillView( Vector2 delta )
    {
        if ( ReadPanBoard( ) && _owner.State.Config.Boards.PanEnabled )
        {
            return _owner.Scenes.MoveBoard( delta );
        }

        var touch = _owner.TouchInput.EndForViewCommand( );
        _owner.ChangeView( _owner.State.Viewport.PanBy( delta ) );

        return touch.Combine( Outcome.Consumed );
    }

    public void SettlePillView( )
    {
        _owner.ViewMotion.Settle( );
        _owner.Scenes.SettleBoard( );
    }

    private bool ReadPanBoard( )
    {
        var revisions = _owner.State.Revisions;
        if ( _panBackdrop is not { } cached || cached.Session != revisions.Session || cached.Chrome != revisions.Chrome )
        {
            _panBackdrop = (revisions.Session, revisions.Chrome, _owner.State.Backdrop.Board is not null);
        }

        return _panBackdrop.Value.Board;
    }

    private static bool CanShift( float value, float delta, float minimum, float maximum ) => Math.Clamp( value + delta, minimum, maximum ) != value;
}
