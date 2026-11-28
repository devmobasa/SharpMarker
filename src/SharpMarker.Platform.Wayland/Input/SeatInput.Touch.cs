using global::Wayland;
using global::Wayland.SourceGenerator;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

internal sealed partial class SeatInput
{
    public void OnDown( uint serial, uint time, WlSurface surface, int id, WlFixed x, WlFixed y ) =>
        _fingers.OnDown( serial, time, surface, id, x, y );

    public void OnUp( uint serial, uint time, int id ) => _fingers.OnUp( serial, time, id );

    void WlTouch.IEvents.OnMotion( uint time, int id, WlFixed x, WlFixed y ) => _fingers.OnMotion( time, id, x, y );

    void WlTouch.IEvents.OnFrame( ) => _fingers.OnFrame( );

    public void OnCancel( ) => _fingers.OnCancel( );

    public void OnShape( int id, WlFixed major, WlFixed minor ) => _fingers.OnShape( id, major, minor );

    public void OnOrientation( int id, WlFixed orientation ) => _fingers.OnOrientation( id, orientation );

    internal void CancelTouch( bool quarantine = false, bool preserve = false, TouchCancelReason reason = TouchCancelReason.SurfaceGone ) =>
        _fingers.Cancel( reason, quarantine, preserve );

    internal void TouchCoordinatesChanged( ) => _fingers.CoordinatesChanged( );

    internal bool PenContact => _contact is SeatContact.Pen;

    /// <summary>The finger that owns the gesture, if any.</summary>
    internal int? FingerContact => (_contact as SeatContact.Finger)?.Id;

    internal (int Width, int Height) TouchSize => _surface.Size;

    internal bool AcceptsTouch => _surface.AcceptsInput;

    internal bool TouchKeepsHover => _entered || HasTabletFocus;

    internal Vector2? PlaceTouch( WlSurface surface, bool secondary ) => secondary ? PlaceOf( surface ) : PlaceContact( surface, pressed: true );

    internal void StartTouch( int id, Vector2 place )
    {
        FlushFrame( );
        Take( new( ContactStep.FingerDown, Place: place, Finger: id ) );
    }

    internal void TouchPressed( ) => _surface.ResetKeyboardReclaim( );

    internal void NoteTouchPosition( Point2 position ) => _lastPosition = position;

    internal Point2? TouchEdgeBefore( Point2 position ) => PageEdgeBefore( position );

    internal void ReleaseTouch( int id )
    {
        Take( new( ContactStep.FingerLifted, Finger: id ) );
        _surface.Input( );
        ReturnToHover( );
    }

    internal void AbandonTouch( )
    {
        Take( new( ContactStep.FingerCanceled ) );
        if ( !TouchKeepsHover )
        {
            _lastPosition = null;

            return;
        }

        ReturnToHover( );
    }
}
