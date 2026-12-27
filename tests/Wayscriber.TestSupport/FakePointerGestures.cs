namespace Wayscriber.TestSupport;

/// <summary>Pinch wire events and object requests, separate from the compositor's surface and input ownership.</summary>
internal sealed class FakePointerGestures( FakeWaylandCompositor server )
{
    private uint _pinch;

    internal FakeWheelReplay WheelReplay { get; } = new( server );

    internal void Begin( uint fingers = 2, string? outputName = null ) =>
        server.Send( _pinch, 0, FakeWaylandCompositor.U32( server.NextSerial( ) ), FakeWaylandCompositor.U32( 0 ),
            FakeWaylandCompositor.U32( server.RequireOverlaySurface( outputName ) ), FakeWaylandCompositor.U32( fingers ) );

    internal void Update( float scale, int dx = 0, int dy = 0, int rotation = 0 ) =>
        server.Send( _pinch, 1, FakeWaylandCompositor.U32( 0 ), FakeWaylandCompositor.Fixed( dx ), FakeWaylandCompositor.Fixed( dy ),
            FakeWaylandCompositor.I32( ( int ) (scale * 256) ), FakeWaylandCompositor.Fixed( rotation ) );

    internal void End( bool canceled = false ) =>
        server.Send( _pinch, 2, FakeWaylandCompositor.U32( server.NextSerial( ) ), FakeWaylandCompositor.U32( 0 ),
            FakeWaylandCompositor.I32( canceled ? 1 : 0 ) );

    internal bool Handle( uint sender, string request, ReadOnlySpan<byte> args )
    {
        switch ( request )
        {
            case "zwp_pointer_gestures_v1/1":
                _pinch = server.Create( args, "zwp_pointer_gesture_pinch_v1" );
                server.Record( "zwp_pointer_gestures_v1.get_pinch_gesture" );

                return true;
            case "zwp_pointer_gesture_pinch_v1/0":
            case "zwp_pointer_gestures_v1/2":
                server.Record( request );
                server.Destroy( sender );

                return true;
            default:
                return false;
        }
    }
}
