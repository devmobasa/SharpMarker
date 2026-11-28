using static SharpMarker.TestSupport.FakeWaylandCompositor;

namespace SharpMarker.TestSupport;

/// <summary>Physical touch event batches; framing is explicit when tests need several changes in one protocol frame.</summary>
internal static class FakeTouchEvents
{
    /// <summary>A finger down on the layer surface at (<paramref name = "x"/>, <paramref name = "y"/>): <c>wl_touch.down</c> and a frame.</summary>
    public static void TouchDown( this FakeWaylandCompositor compositor, int id, int x, int y, string? outputName = null, bool frame = true )
    {
        var surface = compositor.RequireOverlaySurface( outputName );
        compositor.Send( compositor.RequireTouch( ), 0, U32( compositor.NextSerial( ) ), U32( 0 ), U32( surface ), I32( id ), Fixed( x ), Fixed( y ) );

        if ( frame )
        {
            compositor.TouchFrame( );
        }
    }

    /// <summary>A finger moved to (<paramref name = "x"/>, <paramref name = "y"/>): <c>wl_touch.motion</c> and a frame.</summary>
    public static void TouchMotion( this FakeWaylandCompositor compositor, int id, int x, int y, bool frame = true )
    {
        compositor.Send( compositor.RequireTouch( ), 2, U32( 0 ), I32( id ), Fixed( x ), Fixed( y ) );
        if ( frame )
        {
            compositor.TouchFrame( );
        }
    }

    /// <summary>A finger lifted: <c>wl_touch.up</c> and a frame.</summary>
    public static void TouchUp( this FakeWaylandCompositor compositor, int id, bool frame = true )
    {
        compositor.Send( compositor.RequireTouch( ), 1, U32( compositor.NextSerial( ) ), U32( 0 ), I32( id ) );
        if ( frame )
        {
            compositor.TouchFrame( );
        }
    }

    /// <summary>Ends a batch of physical touch changes with wl_touch.frame.</summary>
    public static void TouchFrame( this FakeWaylandCompositor compositor ) => compositor.Send( compositor.RequireTouch( ), 3 );

    /// <summary>The compositor takes the touch for itself: <c>wl_touch.cancel</c>.</summary>
    public static void TouchCancel( this FakeWaylandCompositor compositor ) => compositor.Send( compositor.RequireTouch( ), 4 );
}
