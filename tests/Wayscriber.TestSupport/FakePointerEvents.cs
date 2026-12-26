using static Wayscriber.TestSupport.FakeWaylandCompositor;

namespace Wayscriber.TestSupport;

internal static class FakePointerEvents
{
    public static void LeavePointer( this FakeWaylandCompositor compositor, string? outputName = null, bool frame = true )
    {
        compositor.Send( compositor.RequirePointer( ), 1, U32( compositor.NextSerial( ) ), U32( compositor.RequireOverlaySurface( outputName ) ) );
        if ( frame )
        {
            compositor.Send( compositor.RequirePointer( ), 5 );
        }
    }
}
