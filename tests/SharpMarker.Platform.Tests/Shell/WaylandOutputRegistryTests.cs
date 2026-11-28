using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// The production <see cref = "WaylandConnection"/> against an in-process fake compositor: optional
/// xdg-output geometry in either announcement order, and the destroy order of its objects.
/// </summary>
[Collection( "Native environment" )]
public sealed class WaylandOutputRegistryTests
{
    private static readonly FakeOutput Dp1 = new( "DP-1", 3840, 2160, 2304, 0, 2304,
        1296 );

    private static readonly FakeOutput Hdmi = new( "HDMI-A-1", 1920, 1080, 0, 0, 1536,
        864 );

    [Theory( Timeout = 10_000 )]
    [InlineData( true )]
    [InlineData( false )]
    public async Task OutputsCommitTheirXdgGeometryWhetherTheManagerIsAnnouncedFirstOrLast( bool managerFirst )
    {
        await Task.Yield( );
        var outputs = new[] { new FakeGlobal( 1, "wl_output", 4, Dp1 ), new FakeGlobal( 2, "wl_output", 4, Hdmi ) };
        var manager = new FakeGlobal( 3, "zxdg_output_manager_v1", 3 );
        using var compositor = new FakeWaylandCompositor( managerFirst ? [manager, .. outputs] : [.. outputs, manager] );
        using var connection = Connect( compositor );
        connection.Initialize( );
        Assert.Equal( [Committed( Dp1 ), Committed( Hdmi )], connection
            .Outputs.OrderBy( output => output.GlobalId )
            .Select( output => output.Committed ) );

        Assert.All( connection.Outputs, output => Assert.True( output.HasXdgOutput ) );
        Assert.Equal( 1, compositor.Requests.Count( request => request == "zxdg_output_manager_v1.get_xdg_output DP-1" ) );
        Assert.Equal( 1, compositor.Requests.Count( request => request == "zxdg_output_manager_v1.get_xdg_output HDMI-A-1" ) );
        Assert.Null( compositor.Failure );
    }

    [Fact( Timeout = 10_000 )]
    public async Task AnXdgOutputManagerOlderThanV3IsNotBoundAndOutputsCommitWithoutLogicalGeometry( )
    {
        await Task.Yield( );
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 1, "zxdg_output_manager_v1", 2 ), new FakeGlobal( 2, "wl_output", 4, Dp1 ) );
        using var connection = Connect( compositor );
        connection.Initialize( );
        var output = Assert.Single( connection.Outputs );
        Assert.False( output.HasXdgOutput );
        Assert.Equal( Committed( Dp1 ) with { Logical = null }, output.Committed );
        Assert.DoesNotContain( compositor.Requests, request => request.StartsWith( "bind zxdg_output_manager_v1", StringComparison.Ordinal ) );
    }

    [Fact( Timeout = 10_000 )]
    public async Task AReplacedManagerLeavesEachXdgOutputToBeDestroyedBeforeItsOutput( )
    {
        await Task.Yield( );
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 1, "wl_output", 4, Dp1 ), new FakeGlobal( 2, "zxdg_output_manager_v1", 3 ) );
        using var connection = Connect( compositor );
        connection.Initialize( );

        // The manager is removed and a new one announced, then a second output appears.
        compositor.RemoveGlobal( 2 );
        compositor.AnnounceGlobal( new FakeGlobal( 3, "zxdg_output_manager_v1", 3 ) );
        compositor.AnnounceGlobal( new FakeGlobal( 4, "wl_output", 4, Hdmi ) );
        Settle( connection );

        // DP-1 keeps the xdg_output of the destroyed manager; HDMI-A-1 gets one from the new manager.
        Assert.DoesNotContain( "zxdg_output_v1.destroy DP-1", compositor.Requests );
        Assert.Equal( 1, compositor.Requests.Count( request => request == "zxdg_output_manager_v1.get_xdg_output DP-1" ) );
        Assert.Contains( "zxdg_output_manager_v1.get_xdg_output HDMI-A-1", compositor.Requests );
        Assert.Equal( Committed( Hdmi ), connection.Outputs.Single( output => output.GlobalId == 4 )
            .Committed );

        // Removing DP-1 destroys its xdg_output before releasing the wl_output.
        compositor.RemoveGlobal( 1 );
        Settle( connection );
        var requests = compositor.Requests.ToList( );
        Assert.True( requests.IndexOf( "zxdg_output_manager_v1.destroy" ) < requests.LastIndexOf( "bind zxdg_output_manager_v1 v3" ) );
        Assert.True( requests.IndexOf( "zxdg_output_v1.destroy DP-1" ) < requests.IndexOf( "wl_output.release DP-1" ) );
        Assert.Equal( 4u, Assert.Single( connection.Outputs )
            .GlobalId );

        Assert.Null( compositor.Failure );
    }

    [Fact]
    public void AnExplicitUtf8SocketPathTakesPrecedenceOverAnInheritedDescriptor( )
    {
        using var compositor = new FakeWaylandCompositor( "wayland-画", new FakeGlobal( 1, "wl_output", 4, Dp1 ) );

        // A descriptor number that is not open: libwayland would fail to connect through it.
        using var inherited = NativeEnvironmentVariable.Set( "WAYLAND_SOCKET", "1021" );
        using var connection = Connect( compositor );
        connection.Initialize( );
        Assert.Equal( Committed( Dp1 ) with { Logical = null }, Assert.Single( connection.Outputs )
            .Committed );

        Assert.Null( compositor.Failure );
    }

    [Fact]
    public void SeatDevicesFollowCapabilityChangesAndRemoval( )
    {
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 1, "wl_seat", 5 ) );
        using var connection = Connect( compositor );
        connection.Initialize( );
        connection.EnableInput( );
        Assert.NotNull( connection.Pointer );
        Assert.NotNull( connection.Keyboard );
        var first = connection.Pointer;
        compositor.SeatCapabilities( 2 );
        Settle( connection );
        Assert.Null( connection.Pointer );
        Assert.NotNull( connection.Keyboard );
        compositor.SeatCapabilities( 1 );
        Settle( connection );
        Assert.NotSame( first, connection.Pointer );
        Assert.Null( connection.Keyboard );
        compositor.RemoveGlobal( 1 );
        Settle( connection );
        Assert.Null( connection.Pointer );
        Assert.Null( connection.Seat );
        Assert.Null( compositor.Failure );
    }

    private static WaylandConnection Connect( FakeWaylandCompositor compositor )
    {
        // libwayland connects to an inherited WAYLAND_SOCKET before it looks at the display name.
        // The absolute socket path bypasses WAYLAND_DISPLAY and XDG_RUNTIME_DIR.
        using var inheritedSocket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        Assert.True( WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out var error ), error );

        return Assert.IsType<WaylandConnection>( connection );
    }

    /// <summary>Delivers posted changes, then the binds and requests the client sends in response.</summary>
    private static void Settle( WaylandConnection connection )
    {
        for ( var roundtrip = 0; roundtrip < 3; roundtrip++ )
        {
            Assert.True( connection.Display.Roundtrip( ) >= 0 );
        }
    }

    private static OutputGeometry Committed( FakeOutput output ) => new( output.Name, new PixelSize( output.ModeWidth, output.ModeHeight ),
        OutputTransform.Normal, new LogicalRect( output.X, output.Y, output.LogicalWidth, output.LogicalHeight ) );
}
