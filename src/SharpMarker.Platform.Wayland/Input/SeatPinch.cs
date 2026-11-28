using global::Wayland;
using global::Wayland.SourceGenerator;
using PointerGesturesUnstable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>Owns the optional pinch child of a pointer; swipe and hold are never requested.</summary>
internal sealed class SeatPinch( WaylandConnection connection, Action<InputEvent> dispatch, TimeProvider time ) : IDisposable,
    ZwpPointerGesturePinchV1.IEvents
{
    private ZwpPointerGesturesV1? _manager;

    private ZwpPointerGesturePinchV1? _pinch;

    private bool _active;

    internal WlPointer? Pointer { get; private set; }

    internal Func<WlSurface, Point2?>? Locate { get; set; }

    private long Now => time.GetTimestamp( );

    internal bool Rebind( )
    {
        var pointerChanged = Pointer != connection.Pointer;
        if ( !pointerChanged && _manager == connection.PointerGestures )
        {
            return false;
        }

        Dispose( );
        Pointer = connection.Pointer;
        _manager = connection.PointerGestures;
        if ( Pointer is not null && _manager is not null )
        {
            _pinch = _manager.GetPinchGesture( Pointer );
            _pinch.Events = this;
        }

        return pointerChanged;
    }

    public void OnBegin( uint serial, uint time, WlSurface surface, uint fingers )
    {
        Cancel( );
        var position = Locate?.Invoke( surface );
        if ( fingers < TouchpadPinchLimits.MinimumFingers || position is null )
        {
            return;
        }

        _active = true;
        dispatch( new TouchpadPinchStarted( Now, position.Value, fingers ) );
    }

    public void OnUpdate( uint time, WlFixed dx, WlFixed dy, WlFixed scale, WlFixed rotation )
    {
        if ( _active )
        {
            dispatch( new TouchpadPinchUpdated( Now, ( float ) ( double ) scale ) );
        }
    }

    public void OnEnd( uint serial, uint time, int cancelled )
    {
        if ( !_active )
        {
            return;
        }

        _active = false;
        dispatch( new TouchpadPinchEnded( Now, cancelled != 0 ) );
    }

    internal void Cancel( )
    {
        if ( _active )
        {
            _active = false;
            dispatch( new TouchpadPinchEnded( Now, true ) );
        }
    }

    public void Dispose( )
    {
        Cancel( );
        _pinch?.Destroy( );
        _pinch = null;
    }
}
