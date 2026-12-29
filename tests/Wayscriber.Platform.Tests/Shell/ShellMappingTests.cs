using Microsoft.Extensions.Logging.Abstractions;
using Wayscriber.Platform.Wayland;
using Wayscriber.TestSupport;
using ProtocolNames = Wayscriber.Platform.Wayland.ProtocolNames;

namespace Wayscriber.Platform.Tests;

[Collection( "Native environment" )]
public sealed class ShellMappingTests
{
    /// <summary>The app id and layer namespace on the wire; the owned-compositor proofs find the overlay's surface by this name.</summary>
    [Fact]
    public void TheOverlayNamesItselfWayscriber( ) => Assert.Equal( "wayscriber", ProtocolNames.AppId );

    [Fact]
    public void ConfigureIsPendingUntilApplyingTheFrameAndRemapIsBufferless( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) ) { SurfaceSize = (640, 480) };
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        Assert.True( WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out var error ), error );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        Assert.Equal( (640, 480), surface.Size );
        Assert.DoesNotContain( compositor.Requests, line => line.StartsWith( "ack_configure", StringComparison.Ordinal ) );
        surface.UnmapForDialog( );
        owner.Display.Roundtrip( );
        surface.RemapAfterDialog( );
        owner.Display.Roundtrip( );
        Assert.Contains( "zwlr_layer_surface_v1.set_keyboard_interactivity exclusive", compositor.Requests );
        Assert.NotNull( surface.Claim.Deadline );
        Assert.Null( compositor.Failure );
    }

    /// <summary>
    /// A configure that arrives while a dialog holds the surface unmapped belongs to the mapping that ended, and one left from before the
    /// unmap is not acknowledged either: the surface waits for the remap's own configure before it attaches a buffer.
    /// </summary>
    [Fact]
    public void AConfigureDuringADialogIsLeftForTheRemapsOwn( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) ) { SurfaceSize = (640, 480) };
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        Assert.True( WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out var error ), error );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        Assert.True( surface.NeedsAttachment );

        surface.UnmapForDialog( );
        compositor.ConfigureLayer( 800, 600 );
        owner.Display.Roundtrip( );

        Assert.False( surface.Configured );
        Assert.False( surface.NeedsAttachment );
        surface.RemapAfterDialog( );
        owner.Display.Roundtrip( );
        Assert.True( surface.Configured );
        Assert.True( surface.NeedsAttachment );
        Assert.Equal( (640, 480), surface.Size );
        Assert.Null( compositor.Failure );
    }

    [Fact]
    public void ScalePublishesOnlyAtOutputDoneAndRemovalClosesTheTarget( )
    {
        using var compositor = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( 105, "wl_output", 4, new( "TEST", 640, 480, 0, 0, 640,
                480 ) )
        ] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, Assert.Single( owner.Outputs ), new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        compositor.OutputScale( "TEST", 3, false );
        owner.Display.Roundtrip( );
        Assert.Equal( 2, surface.Scale );
        compositor.OutputScale( "TEST", 3, true );
        owner.Display.Roundtrip( );
        Assert.Equal( 3, surface.Scale );
        compositor.RemoveGlobal( 105 );
        owner.Display.Roundtrip( );
        Assert.True( surface.Closed );
    }

    /// <summary>
    /// A fullscreen toplevel asked for on one output, shown on another, and remapped after a dialog once the first output is unplugged asks
    /// for fullscreen on no particular output, rather than naming the output whose proxy is released with its removal. The output is marked
    /// removed with its proxy still valid, as the removal does just before it releases it, so the old request would name it.
    /// </summary>
    [Fact]
    public void RemappingAfterTheRequestedOutputIsUnpluggedAsksForNoParticularOutput( )
    {
        using var server = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ), new( 102, "wl_shm", 1 ), new( 103, "xdg_wm_base", 7 ),
            new( 105, "wl_output", 4, new( "A", 640, 480, 0, 0, 640, 480 ) ), new( 106, "wl_output", 4, new( "B", 640, 480, 640, 0, 640, 480 ) ) );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        var outputs = owner.Outputs.ToArray( );
        using var surface = new OverlaySurface( owner, outputs[0], new XdgShellAdapter( NullLogger.Instance, false, null ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        using var buffer = new ShmBuffer( owner.Shm!, 640, 480, false, NullLogger.Instance );
        surface.OnConfigured( 42, 640, 480 );
        surface.Attach( buffer.Buffer, [new( 0, 0, 640, 480 )] );
        surface.OnEnter( outputs[1].Output );
        owner.Display.Roundtrip( );

        outputs[0].NotifyRemoval( );
        surface.UnmapForDialog( );
        surface.RemapAfterDialog( );
        owner.Display.Roundtrip( );

        Assert.False( surface.Closed );
        Assert.Equal( "fullscreen output null", server.Requests.Last( request => request.StartsWith( "fullscreen output ", StringComparison.Ordinal ) ) );
        Assert.Null( server.Failure );
    }

    [Fact]
    public void EnterNewOutputBeforeLeavingOldOutputKeepsGnomeInputAndLastLeaveSuspends( )
    {
        using var server = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( 105, "wl_output", 4, new( "A", 640, 480, 0, 0, 640,
                480 ) ),
            new( 106, "wl_output", 4, new( "B", 640, 480, 640, 0, 640,
                480 ) )
        ] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new ConfirmedShell( ), NullLogger.Instance );
        var outputs = owner.Outputs.ToArray( );
        surface.KeyboardFocus( true );
        surface.OnEnter( outputs[0].Output );
        Assert.True( surface.AcceptsInput );
        surface.OnEnter( outputs[1].Output );
        surface.OnLeave( outputs[0].Output );
        Assert.True( surface.AcceptsInput );
        surface.OnLeave( outputs[1].Output );
        Assert.False( surface.AcceptsInput );
        surface.OnEnter( outputs[0].Output );
        Assert.True( surface.AcceptsInput );
    }

    [Fact]
    public void KeyboardReleaseCommitPrecedesDialogNullAttachment( )
    {
        using var server = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        surface.UnmapForDialog( );
        owner.Display.Roundtrip( );
        var requests = server.Requests.ToList( );
        var release = requests.LastIndexOf( "zwlr_layer_surface_v1.set_keyboard_interactivity none" );
        var attach = requests.LastIndexOf( "wl_surface.attach null" );
        Assert.Contains( "wl_surface.commit", requests
            .Skip( release + 1 )
            .Take( attach - release - 1 ) );
    }

    [Fact]
    public void ScaleTrackingSurvivesNullOutputEvents( )
    {
        using var compositor = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( 105, "wl_output", 4, new( "TEST", 640, 480, 0, 0, 640,
                480 ) )
        ] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        var output = Assert.Single( owner.Outputs );
        using var surface = new OverlaySurface( owner, output, new ConfirmedShell( ), NullLogger.Instance );
        surface.KeyboardFocus( true );

        surface.OnEnter( null! );
        Assert.False( surface.AcceptsInput );

        surface.OnEnter( output.Output );
        Assert.True( surface.AcceptsInput );

        surface.OnEnter( null! );
        compositor.OutputScale( "TEST", 3, true );
        owner.Display.Roundtrip( );

        Assert.Equal( 3, surface.Scale );
        Assert.NotNull( surface.CaptureOutput );

        surface.OnLeave( null! );
        compositor.OutputScale( "TEST", 4, true );
        owner.Display.Roundtrip( );

        Assert.Equal( 4, surface.Scale );
        Assert.True( surface.AcceptsInput );
    }

    private sealed class ConfirmedShell : IWaylandShellAdapter
    {
        private readonly LayerShellAdapter _inner = new( NullLogger.Instance );

        public string ProtocolName => "focus-test";

        public bool RequiresFocusConfirmation => true;

        public bool SupportsKeyboardClaim => false;

        public bool TryAssignRole( WaylandConnection c, WaylandConnection.OutputHost? o, global::Wayland.WlSurface s, IWaylandShellEvents e ) =>
            _inner.TryAssignRole( c, o, s, e );

        public void AcknowledgeConfigure( uint serial, int width, int height ) => _inner.AcknowledgeConfigure( serial, width, height );

        public void ReleaseKeyboard( ) => _inner.ReleaseKeyboard( );

        public void PrepareRemap( ) => _inner.PrepareRemap( );

        public void ShareKeyboard( ) => _inner.ShareKeyboard( );

        public void ClaimKeyboard( ) => _inner.ClaimKeyboard( );

        public void Dispose( ) => _inner.Dispose( );
    }
}
