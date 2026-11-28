using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class CheckpointProtocolTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void XdgRoleSelectsMaximizedOnlyOnGnomeAndGeometryPrecedesAck( bool gnome )
    {
        using var server = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ), new( 102, "wl_shm", 1 ), new( 103, "xdg_wm_base", 7 ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new XdgShellAdapter( NullLogger.Instance, gnome, null ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        using var buffer = new ShmBuffer( owner.Shm!, 320, 200, false, NullLogger.Instance );
        surface.OnConfigured( 42, 320, 200 );
        surface.Attach( buffer.Buffer, [new( 0, 0, 320, 200 )] );
        owner.Display.Roundtrip( );
        var requests = server.Requests.ToList( );
        Assert.Contains( gnome ? "maximized" : "fullscreen output null", requests );
        Assert.DoesNotContain( gnome ? "fullscreen output null" : "maximized", requests );
        Assert.InRange( requests.IndexOf( "geometry 0,0,320,200" ), 0, requests.IndexOf( "xdg_surface.ack_configure" ) - 1 );
    }

    [Fact]
    public void EmptyInputRegionProofDistinguishesAPopulatedRegion( )
    {
        using var server = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var region = owner.Compositor!.CreateRegion( );
        surface.Surface.SetInputRegion( region );
        region.Add( 0, 0, 10, 20 );
        surface.Surface.SetInputRegion( region );
        region.Destroy( );
        owner.Display.Roundtrip( );
        Assert.Contains( "input empty", server.Requests );
        Assert.Equal( "input populated", server.Requests.Last( request => request.StartsWith( "input " ) ) );
    }

    [Fact]
    public void SubtractingADisjointRectangleDoesNotEmptyTheInputRegion( )
    {
        using var server = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var region = owner.Compositor!.CreateRegion( );
        region.Add( 0, 0, 10, 20 );
        region.Subtract( 30, 40, 10, 20 );
        surface.Surface.SetInputRegion( region );
        region.Destroy( );
        owner.Display.Roundtrip( );
        Assert.Equal( "input populated", server.Requests.Last( request => request.StartsWith( "input " ) ) );
    }

    [Fact]
    public void RefusingXdgOverlayPublishesEmptyInputUntilKeyboardFocusArrives( )
    {
        using var server = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ), new( 102, "wl_shm", 1 ), new( 103, "xdg_wm_base", 7 ),
            new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                200 ) ) );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new XdgShellAdapter( NullLogger.Instance, true, null ), NullLogger.Instance );
        surface.OnConfigured( 42, 320, 200 );
        surface.ApplyRegions( false );
        owner.Display.Roundtrip( );
        Assert.False( surface.AcceptsInput );
        Assert.Equal( "input empty", server.Requests.Last( request => request.StartsWith( "input " ) ) );
        surface.OnEnter( Assert.Single( owner.Outputs )
            .Output );

        surface.KeyboardFocus( true );
        surface.ApplyRegions( false );
        owner.Display.Roundtrip( );
        Assert.True( surface.AcceptsInput );
        Assert.Equal( "input full", server.Requests.Last( request => request.StartsWith( "input " ) ) );
    }

    [Fact]
    public void PreV4DamageUsesTheFractionalRasterScaleWithOutwardRounding( )
    {
        using var server = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor
                .OverlayGlobals( )
                .Where( item => item.Interface != "wl_compositor" ),
            new( 101, "wl_compositor", 3 )
        ] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        Assert.Equal( 3, surface.Surface.Version );
        using var buffer = new ShmBuffer( owner.Shm!, 32, 32, false, NullLogger.Instance );
        surface.Attach( buffer.Buffer, [new( 4, 5, 7, 9 )], rasterScale: 1.25f );
        surface.Surface.Commit( );
        owner.Display.Roundtrip( );
        Assert.Contains( "damage 3,4,3,4", server.Requests );
    }

    [Theory]
    [InlineData( 1u, 1u )]
    [InlineData( 3u, 3u )]
    [InlineData( 99u, 4u )]
    public void LayerVersionIsClampedAndOldRolesNeverSendOnDemand( uint advertised, uint bound )
    {
        using var server = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor
                .OverlayGlobals( )
                .Where( item => item.Interface != "zwlr_layer_shell_v1" ),
            new( 103, "zwlr_layer_shell_v1", advertised )
        ] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        Assert.Contains( $"bind zwlr_layer_shell_v1 v{bound}", server.Requests );
        Assert.Contains( "anchor 15", server.Requests );
        Assert.Contains( "exclusive zone -1", server.Requests );
        if ( advertised < 4 )
        {
            Assert.DoesNotContain( "zwlr_layer_surface_v1.set_keyboard_interactivity on_demand", server.Requests );
        }
    }

    [Fact]
    public void XdgRoleHandlesPingActivationZeroSizeAndRegions( )
    {
        using var server = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ), new( 102, "wl_shm", 1 ), new( 103, "xdg_wm_base", 7 ),
            new( 104, "xdg_activation_v1", 1 ) );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new XdgShellAdapter( NullLogger.Instance, false, "owned-token" ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        server.PingXdg( );
        owner.Display.Roundtrip( );
        owner.Display.Roundtrip( );
        Assert.Contains( "pong 777", server.Requests );
        Assert.Contains( "activation token", server.Requests );
        surface.OnConfigured( 42, 0, 0 );
        Assert.Equal( (1920, 1080), surface.Size );
        using var buffer = new ShmBuffer( owner.Shm!, 1920, 1080, false, NullLogger.Instance );
        surface.ApplyRegions( true );
        surface.Attach( buffer.Buffer, [new( 0, 0, 1920, 1080 )] );
        owner.Display.Roundtrip( );
        Assert.Contains( "xdg_surface.ack_configure", server.Requests );
        Assert.Contains( "input full", server.Requests );
        Assert.Contains( "opaque full", server.Requests );
    }

    [Fact]
    public void AbandonRetiresCallbackAndAllowsFreshMapping( )
    {
        var frames = new FrameRequestCoalescer( true );
        var old = frames.MarkFrameSubmitted( );
        frames.DeferRender( );
        frames.Abandon( );
        Assert.False( frames.IsAwaitingFrameCallback );
        Assert.False( frames.CompleteFrameCallback( old )
            .Accepted );

        Assert.True( frames.TryScheduleRender( ) );
        var fresh = frames.MarkFrameSubmitted( );
        Assert.False( frames.CompleteFrameCallback( old )
            .Accepted );

        Assert.True( frames.CompleteFrameCallback( fresh )
            .Accepted );
    }

    [Fact]
    public void ClaimUsesInjectedTimeProviderFrequency( )
    {
        var clock = new ManualTimeProvider( );
        var claim = new DialogKeyboardClaim( clock );
        claim.Hold( clock.GetTimestamp( ) );
        clock.Advance( TimeSpan.FromMilliseconds( 999 ) );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnTick( clock.GetTimestamp( ) ) );
        clock.Advance( TimeSpan.FromMilliseconds( 1 ) );
        Assert.Equal( DialogKeyboardTransition.ShareKeyboard, claim.OnTick( clock.GetTimestamp( ) ) );
    }
}
