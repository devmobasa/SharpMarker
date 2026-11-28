using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TabletTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void NativeTabletBindingRequiresOptIn( bool enabled )
    {
        using var client = new TabletClient( enabled );
        var requests = client.Compositor.Requests;
        Assert.Equal( enabled, requests.Contains( "bind zwp_tablet_manager_v2 v1" ) );
        Assert.Equal( enabled, requests.Contains( "zwp_tablet_manager_v2.get_tablet_seat" ) );
        Assert.Null( client.Compositor.Failure );
    }

    [Fact]
    public void RemovalDestroysTheWholeTreeInChildFirstOrderWhileTheSeatStaysAlive( )
    {
        using var client = new TabletClient( );
        const int cycles = 8;
        for ( var cycle = 0; cycle < cycles; cycle++ )
        {
            var tree = client.AddTree( );
            client.Compositor.RemoveTabletTree( tree, repeat: true );
            client.Roundtrip( );
            client.Roundtrip( );

            Assert.Equal( (cycle + 1) * 6, client.Compositor.TabletObjectsCreated );
            Assert.Equal( client.Compositor.TabletObjectsCreated, client.Compositor.TabletObjectsDestroyed );
            Assert.Null( client.Compositor.Failure );
        }

        Assert.DoesNotContain( "zwp_tablet_seat_v2.destroy", client.Compositor.Requests );
    }

    [Fact]
    public void SeatLossDestroysRemainingChildrenAndReplacementBindsANewTabletSeat( )
    {
        using var client = new TabletClient( );
        client.AddTree( );
        client.Compositor.RemoveGlobal( 104 );
        client.Roundtrip( );
        client.Roundtrip( );

        Assert.Null( client.Connection.Seat );
        Assert.Equal( 6, client.Compositor.TabletObjectsDestroyed );
        Assert.Contains( "zwp_tablet_seat_v2.destroy", client.Compositor.Requests );
        client.Compositor.AnnounceGlobal( new( 105, "wl_seat", 5 ) );
        client.Roundtrip( );
        client.Roundtrip( );
        client.AddTree( );
        client.Compositor.RemoveGlobal( 105 );
        client.Roundtrip( );
        client.Roundtrip( );

        Assert.Equal( 12, client.Compositor.TabletObjectsDestroyed );
        Assert.Equal( 2, client.Compositor.Requests.Count( request => request == "zwp_tablet_manager_v2.get_tablet_seat" ) );
        Assert.Null( client.Compositor.Failure );
    }
}

internal sealed class TabletClient : IDisposable
{
    private readonly NativeEnvironmentVariable _inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

    internal TabletClient( bool enabled = true, bool tabletOnly = false, bool cursorShapes = true,
        FingerDrawingMode fingerDrawing = FingerDrawingMode.UnlessPenNearby, TimeProvider? time = null )
    {
        FakeGlobal[] globals = [.. FakeWaylandCompositor.OverlayGlobals( ), new( 110, "zwp_tablet_manager_v2", 1 )];
        if ( cursorShapes )
        {
            globals = [.. globals, new( 111, "wp_cursor_shape_manager_v1", 1 )];
        }

        Compositor = new( globals );
        Assert.True( WaylandConnection.TryCreate( NullLogger.Instance, Compositor.SocketPath, out var connection, out var error ), error );
        Connection = connection!;
        Assert.True( Connection.Initialize( enabled, fingerDrawing ) );
        if ( tabletOnly )
        {
            Compositor.SeatCapabilities( 0 );
            Roundtrip( );
        }

        Surface = new( Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        PointerEvents = new( Events.Add );
        Seat = new( Connection, Surface, Observe, _ => default, time ?? TimeProvider.System, NullLogger.Instance );
        Roundtrip( );
    }

    internal FakeWaylandCompositor Compositor { get; }

    internal WaylandConnection Connection { get; }

    internal OverlaySurface Surface { get; }

    internal SeatInput Seat { get; }

    internal List<InputEvent> Events { get; } = [];

    internal Action<InputEvent>? Input { get; set; }

    private TouchPointerSink PointerEvents { get; }

    private void Observe( InputEvent input )
    {
        PointerEvents.Handle( input );
        Input?.Invoke( input );
    }

    internal void Roundtrip( ) => Connection.Display.Roundtrip( );

    internal FakeTabletTree AddTree( bool eraser = false, bool pressure = true )
    {
        Compositor.AddTabletTree( eraser, pressure );
        Roundtrip( );

        return Assert.IsType<FakeTabletTree>( Compositor.TabletTree );
    }

    internal void Frame( FakeTabletTree tree, FakeTabletFrame frame )
    {
        Compositor.TabletFrame( tree, frame );
        Roundtrip( );
    }

    public void Dispose( )
    {
        Seat.Dispose( );
        Surface.Dispose( );
        Connection.Dispose( );
        Compositor.Dispose( );
        _inherited.Dispose( );
    }
}
