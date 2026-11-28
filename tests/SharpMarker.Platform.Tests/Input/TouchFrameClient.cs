using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>Real wl_touch transport, with raw frames observed before the Interaction adapter.</summary>
internal sealed class TouchFrameClient : IDisposable
{
    private readonly IDisposable _inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

    internal TouchFrameClient( Action<InputEvent>? input = null, TimeProvider? time = null, bool pointerGestures = false )
    {
        Server = new( [.. FakeWaylandCompositor.OverlayGlobals( ),
            new( 110, "wl_output", 4, new FakeOutput( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 111, "wl_output", 4, new FakeOutput( "B", 400, 240, 400, 0, 400, 240 ) ),
            new( 112, "zxdg_output_manager_v1", 3 )] );

        if ( pointerGestures )
        {
            Server.AnnounceGlobal( new( 113, "zwp_pointer_gestures_v1", 3 ) );
        }

        Assert.True( WaylandConnection.TryCreate( NullLogger.Instance, Server.SocketPath, out var connection, out var error ), error );
        Connection = connection!;
        Assert.True( Connection.Initialize( ) );
        var outputs = Connection.OutputValues.ToArray( );
        Surface = new( Connection, outputs.Single( output => output.Committed!.Name == "A" ),
            new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );

        Other = new( Connection, outputs.Single( output => output.Committed!.Name == "B" ),
            new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );

        Seat = new( Connection, Surface, input ?? Events.Add, _ => default, time ?? TimeProvider.System, NullLogger.Instance );
        Seat.UsePlaces( surface => surface == Surface.Surface ? default( Vector2 ) : new( 400, 0 ), RefuseElsewhere, ( _, _ ) => null );
        Server.SeatCapabilities( 7 );
        Roundtrip( );
        Roundtrip( );
    }

    internal FakeWaylandCompositor Server { get; }

    internal WaylandConnection Connection { get; }

    internal OverlaySurface Surface { get; }

    internal OverlaySurface Other { get; }

    internal SeatInput Seat { get; }

    internal List<InputEvent> Events { get; } = [];

    internal int PlacementRequests { get; private set; }

    private bool RefuseElsewhere( global::Wayland.WlSurface surface, MouseButton button )
    {
        PlacementRequests++;

        return false;
    }

    internal void Roundtrip( ) => Connection.Display.Roundtrip( );

    public void Dispose( )
    {
        Seat.Dispose( );
        Other.Dispose( );
        Surface.Dispose( );
        Connection.Dispose( );
        Server.Dispose( );
        _inherited.Dispose( );
    }
}
