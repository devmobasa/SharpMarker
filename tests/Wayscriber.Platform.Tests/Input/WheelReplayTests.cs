using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging.Abstractions;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Platform.Wayland;
using Wayscriber.TestSupport;

namespace Wayscriber.Platform.Tests;

[Collection( "Native environment" )]
public sealed class WheelReplayTests
{
    private const uint WlrGlobalId = 201;

    private const uint KwinGlobalId = 202;

    private const uint LeftButton = 0x110;

    [Fact]
    public void OptionOffBindsNeitherInjectorAndDispatchesNormalScroll( )
    {
        using var compositor = new FakeWaylandCompositor(
            [.. FakeWaylandCompositor.OverlayGlobals( ), new( WlrGlobalId, "zwlr_virtual_pointer_manager_v1", 2 ),
                new( KwinGlobalId, "org_kde_kwin_fake_input", 6 )] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: false, out var injector ) );
        Assert.Null( injector );
        Assert.DoesNotContain( compositor.Requests, r => r.Contains( "zwlr_virtual_pointer_manager_v1", StringComparison.Ordinal ) );
        Assert.DoesNotContain( compositor.Requests, r => r.Contains( "org_kde_kwin_fake_input", StringComparison.Ordinal ) );

        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 100 ), new WlFixed( 100 ) );
        seat.Mouse.OnAxisSource( WlPointer.AxisSourceEnum.Wheel );
        seat.Mouse.OnAxisDiscrete( WlPointer.AxisEnum.VerticalScroll, 1 );
        seat.Mouse.OnAxis( 10, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnFrame( );

        Assert.Equal( -1f, Assert.Single( events.OfType<Scrolled>( ) ).Steps );
    }

    [Fact]
    public void WlrIsPreferredOverKwinAndClampsToAdvertisedV1( )
    {
        using var compositor = new FakeWaylandCompositor(
            [.. FakeWaylandCompositor.OverlayGlobals( ), new( KwinGlobalId, "org_kde_kwin_fake_input", 6 ),
                new( WlrGlobalId, "zwlr_virtual_pointer_manager_v1", 1 )] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: true, out var injector ) );
        Assert.NotNull( injector );
        using ( injector )
        {
            Assert.Contains( "bind zwlr_virtual_pointer_manager_v1 v1", compositor.Requests );
            Assert.DoesNotContain( compositor.Requests, r => r.Contains( "org_kde_kwin_fake_input", StringComparison.Ordinal ) );
        }
    }

    [Fact]
    public void KwinFallbackBindsV1AuthenticatesSendsContinuousAxisAndSkipsDestroy( )
    {
        using var compositor = new FakeWaylandCompositor(
            [.. FakeWaylandCompositor.OverlayGlobals( ), new( KwinGlobalId, "org_kde_kwin_fake_input", 6 )] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: true, out var injector ) );
        Assert.NotNull( injector );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        using var replay = new WheelReplay( injector, NullLogger.Instance );
        using var seat = new SeatInput( owner, surface, _ => { }, _ => default, TimeProvider.System, NullLogger.Instance,
            replay, ( _, _ ) => true, ( ) => true );

        owner.Display.Roundtrip( );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 200 ), new WlFixed( 200 ) );
        seat.Mouse.OnAxisSource( WlPointer.AxisSourceEnum.Finger );
        seat.Mouse.OnAxis( 5, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnAxisStop( 6, WlPointer.AxisEnum.VerticalScroll );
        seat.Mouse.OnFrame( );
        owner.Display.Roundtrip( );

        Assert.Contains( "bind org_kde_kwin_fake_input v1", compositor.Requests );
        Assert.Contains( "org_kde_kwin_fake_input.authenticate wayscriber: scroll the window under the overlay", compositor.Requests );
        Assert.Contains( "org_kde_kwin_fake_input.axis 0 15", compositor.Requests );
        seat.Dispose( );
        owner.Display.Roundtrip( );
        Assert.DoesNotContain( "org_kde_kwin_fake_input.destroy", compositor.Requests );
    }

    [Fact]
    public void MissingInjectorGlobalsLogsOneWarningAndReturnsNull( )
    {
        var logger = new RecordingLogger( );
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( logger, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: true, out var injector ) );
        Assert.Null( injector );
        Assert.Single( logger.Warnings );
        Assert.Contains( "zwlr_virtual_pointer_manager_v1", logger.Warnings[0], StringComparison.Ordinal );
    }

    [Fact]
    public void WholeNotchesHandlesDiscreteAndValue120( )
    {
        var discreteOnly = new RawAxis { Discrete = 2, Seen = true };
        var fullValue120 = new RawAxis { Discrete = 1, Value120 = -240, Seen = true };
        var partialValue120 = new RawAxis { Discrete = 1, Value120 = 60, Seen = true };

        Assert.Equal( 2, PointerInjector.WholeNotches( in discreteOnly ) );
        Assert.Equal( -2, PointerInjector.WholeNotches( in fullValue120 ) );
        Assert.Equal( 0, PointerInjector.WholeNotches( in partialValue120 ) );
    }

    [Fact]
    public void WlrReplayEmitsExpectedWireOrderWithSeparateAxisStopFrame( )
    {
        using var compositor = new FakeWaylandCompositor(
            [.. FakeWaylandCompositor.OverlayGlobals( ), new( WlrGlobalId, "zwlr_virtual_pointer_manager_v1", 2 )] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: true, out var injector ) );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        using var replay = new WheelReplay( injector, NullLogger.Instance );
        using var seat = new SeatInput( owner, surface, _ => { }, _ => default, TimeProvider.System, NullLogger.Instance,
            replay, ( _, _ ) => true, ( ) => true );

        owner.Display.Roundtrip( );
        var before = compositor.Requests.Count;
        compositor.Gestures.WheelReplay.HoldSyncs = true;
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 500 ), new WlFixed( 400 ) );
        seat.Mouse.OnAxisSource( WlPointer.AxisSourceEnum.Wheel );
        seat.Mouse.OnAxis( 10, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnAxisValue120( WlPointer.AxisEnum.VerticalScroll, 120 );
        seat.Mouse.OnAxisStop( 11, WlPointer.AxisEnum.VerticalScroll );
        seat.Mouse.OnFrame( );
        WaitFor( ( ) => compositor.Gestures.WheelReplay.HeldSyncCount == 2 );
        compositor.Gestures.WheelReplay.AnswerAllSyncs( );
        compositor.Gestures.WheelReplay.HoldSyncs = false;
        owner.Display.Roundtrip( );

        var sequence = compositor
            .Requests.Skip( before )
            .Where( r => r.StartsWith( "wl_display.sync", StringComparison.Ordinal ) ||
                         r.StartsWith( "input ", StringComparison.Ordinal ) ||
                         r == "wl_surface.commit" ||
                         r.StartsWith( "zwlr_virtual_pointer_v1.", StringComparison.Ordinal ) )
            .Select( r => r.StartsWith( "wl_display.sync", StringComparison.Ordinal ) ? "sync" : r )
            .ToArray( );

        Assert.Equal(
        [
            "sync",
            "zwlr_virtual_pointer_v1.motion dx=-1 dy=0",
            "zwlr_virtual_pointer_v1.frame",
            "input empty",
            "wl_surface.commit",
            "zwlr_virtual_pointer_v1.motion dx=1 dy=0",
            "zwlr_virtual_pointer_v1.frame",
            "zwlr_virtual_pointer_v1.axis_source 0",
            "zwlr_virtual_pointer_v1.axis_discrete 0 15 1",
            "zwlr_virtual_pointer_v1.frame",
            "zwlr_virtual_pointer_v1.axis_source 0",
            "zwlr_virtual_pointer_v1.axis_stop 0",
            "zwlr_virtual_pointer_v1.frame",
            "input full",
            "wl_surface.commit",
            "zwlr_virtual_pointer_v1.motion dx=-1 dy=0",
            "zwlr_virtual_pointer_v1.frame",
            "zwlr_virtual_pointer_v1.motion dx=1 dy=0",
            "zwlr_virtual_pointer_v1.frame",
            "sync"
        ], sequence );
    }

    [Fact]
    public void EchoedPointerAndKeyboardFocusAreSuppressedAndSwayDoesNotReclaim( )
    {
        using var compositor = new FakeWaylandCompositor(
            [.. FakeWaylandCompositor.OverlayGlobals( ), new( WlrGlobalId, "zwlr_virtual_pointer_manager_v1", 2 )] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: true, out var injector ) );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var replay = new WheelReplay( injector, NullLogger.Instance );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance,
            replay, ( _, _ ) => true, ( ) => true );

        seat.Keyboard.Drawing.ReclaimAllowed = ( ) => true;
        owner.Display.Roundtrip( );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 500 ), new WlFixed( 400 ) );
        seat.Mouse.OnFrame( );
        seat.Keyboard.OnEnter( 2, surface.Surface, ReadOnlySpan<int>.Empty );
        events.Clear( );
        var beforeRequests = compositor.Requests.Count;

        compositor.Gestures.WheelReplay.HoldSyncs = true;
        seat.Mouse.OnAxis( 10, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnFrame( );
        WaitFor( ( ) => compositor.Gestures.WheelReplay.HeldSyncCount == 2 );
        compositor.Gestures.WheelReplay.AnswerNextSync( );
        owner.Display.Dispatch( );
        Assert.True( replay.InBatch );

        seat.Mouse.OnLeave( 3, surface.Surface );
        seat.Keyboard.OnLeave( 4, surface.Surface );
        seat.Mouse.OnMotion( 11, new WlFixed( 499 ), new WlFixed( 400 ) );
        seat.Mouse.OnAxis( 12, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnFrame( );
        seat.Mouse.OnEnter( 5, surface.Surface, new WlFixed( 500 ), new WlFixed( 400 ) );
        seat.Keyboard.OnEnter( 6, surface.Surface, ReadOnlySpan<int>.Empty );

        compositor.Gestures.WheelReplay.AnswerAllSyncs( );
        compositor.Gestures.WheelReplay.HoldSyncs = false;
        owner.Display.Roundtrip( );

        Assert.False( replay.InBatch );
        Assert.Empty( events.OfType<FocusChanged>( ) );
        Assert.Empty( events.OfType<Scrolled>( ) );
        Assert.Empty( events.OfType<PointerMoved>( ) );
        Assert.DoesNotContain( compositor.Requests.Skip( beforeRequests ),
            r => r.Contains( "set_keyboard_interactivity", StringComparison.Ordinal ) );
    }

    [Fact]
    public void RealLeaveDuringBatchWithoutReturnFiresOnSyncEnd( )
    {
        using var compositor = new FakeWaylandCompositor(
            [.. FakeWaylandCompositor.OverlayGlobals( ), new( WlrGlobalId, "zwlr_virtual_pointer_manager_v1", 2 )] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: true, out var injector ) );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var replay = new WheelReplay( injector, NullLogger.Instance );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance,
            replay, ( _, _ ) => true, ( ) => true );

        owner.Display.Roundtrip( );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 500 ), new WlFixed( 400 ) );
        seat.Mouse.OnFrame( );
        seat.Keyboard.OnEnter( 2, surface.Surface, ReadOnlySpan<int>.Empty );
        events.Clear( );

        compositor.Gestures.WheelReplay.HoldSyncs = true;
        seat.Mouse.OnAxis( 10, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnFrame( );
        WaitFor( ( ) => compositor.Gestures.WheelReplay.HeldSyncCount == 2 );
        compositor.Gestures.WheelReplay.AnswerNextSync( );
        owner.Display.Dispatch( );

        seat.Mouse.OnLeave( 3, surface.Surface );
        seat.Keyboard.OnLeave( 4, surface.Surface );
        Assert.True( seat.Mouse.IsEntered );
        Assert.True( seat.Keyboard.Drawing.Focused );

        compositor.Gestures.WheelReplay.AnswerAllSyncs( );
        compositor.Gestures.WheelReplay.HoldSyncs = false;
        owner.Display.Roundtrip( );

        Assert.False( seat.Mouse.IsEntered );
        Assert.False( seat.Keyboard.Drawing.Focused );
        Assert.Contains( events.OfType<FocusChanged>( ), f => !f.Gained );
    }

    [Fact]
    public void RacingPressPreventsFalseStrikesAndSuppressesEchoMotion( )
    {
        using var compositor = new FakeWaylandCompositor(
            [.. FakeWaylandCompositor.OverlayGlobals( ), new( WlrGlobalId, "zwlr_virtual_pointer_manager_v1", 2 )] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: true, out var injector ) );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var replay = new WheelReplay( injector, NullLogger.Instance );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance,
            replay, ( _, _ ) => true, ( ) => true );

        owner.Display.Roundtrip( );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 500 ), new WlFixed( 400 ) );
        for ( var round = 0; round < WheelReplay.StrikesToDisable; round++ )
        {
            events.Clear( );
            compositor.Gestures.WheelReplay.HoldSyncs = true;
            seat.Mouse.OnAxis( 10, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
            seat.Mouse.OnFrame( );
            WaitFor( ( ) => compositor.Gestures.WheelReplay.HeldSyncCount == 2 );

            seat.Mouse.OnButton( 1, 11, LeftButton, WlPointer.ButtonStateEnum.Pressed );
            compositor.Gestures.WheelReplay.AnswerNextSync( );
            owner.Display.Dispatch( );

            seat.Mouse.OnMotion( 12, new WlFixed( 499 ), new WlFixed( 400 ) );
            seat.Mouse.OnAxis( 13, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
            seat.Mouse.OnFrame( );
            seat.Mouse.OnMotion( 14, new WlFixed( 500 ), new WlFixed( 400 ) );

            compositor.Gestures.WheelReplay.AnswerAllSyncs( );
            compositor.Gestures.WheelReplay.HoldSyncs = false;
            owner.Display.Roundtrip( );
            seat.Mouse.OnButton( 2, 15, LeftButton, WlPointer.ButtonStateEnum.Released );

            Assert.Empty( events.OfType<Scrolled>( ) );
            Assert.All( events.OfType<PointerMoved>( ), moved => Assert.Equal( new Point2( 500, 400 ), moved.Position ) );
        }

        Assert.True( replay.Available );
    }

    [Fact]
    public void ThreeConsecutiveNonGrabbedMissesDisableReplayAndLeaveResetsCounter( )
    {
        var logger = new RecordingLogger( );
        using var compositor = new FakeWaylandCompositor(
            [.. FakeWaylandCompositor.OverlayGlobals( ), new( WlrGlobalId, "zwlr_virtual_pointer_manager_v1", 2 )] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( logger, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: true, out var injector ) );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var replay = new WheelReplay( injector, logger );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, logger,
            replay, ( _, _ ) => true, ( ) => true );

        owner.Display.Roundtrip( );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 500 ), new WlFixed( 400 ) );

        foreach ( var leaves in new[] { false, false, true, false, false } )
        {
            RunRound( compositor, owner, seat, surface, leaves );
        }

        Assert.True( replay.Available );
        RunRound( compositor, owner, seat, surface, leaves: false );
        Assert.False( replay.Available );
        Assert.Single( logger.Warnings );

        events.Clear( );
        seat.Mouse.OnAxisDiscrete( WlPointer.AxisEnum.VerticalScroll, 1 );
        seat.Mouse.OnFrame( );
        Assert.Single( events.OfType<Scrolled>( ) );
    }

    [Fact]
    public void MultiMonitorRawLeaveResetsStrikesAndActivePassthroughSkipsReplay( )
    {
        using var compositor = new FakeWaylandCompositor(
            [.. FakeWaylandCompositor.OverlayGlobals( ), new( WlrGlobalId, "zwlr_virtual_pointer_manager_v1", 2 )] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        Assert.True( owner.Initialize( false, FingerDrawingMode.UnlessPenNearby, scrollPassthrough: true, out var injector ) );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var passingThrough = false;
        using var replay = new WheelReplay( injector, NullLogger.Instance );
        using var seat = new SeatInput( owner, surface, _ => { }, _ => default, TimeProvider.System, NullLogger.Instance,
            replay, ( _, _ ) => true, ( ) => true, ( ) => passingThrough );

        seat.UsePlaces( s => s == surface.Surface ? default( Vector2 ) : null, ( _, _ ) => true, ( _, _ ) => null );
        owner.Display.Roundtrip( );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 500 ), new WlFixed( 400 ) );

        RunRound( compositor, owner, seat, surface, leaves: false );
        RunRound( compositor, owner, seat, surface, leaves: false );
        RunRound( compositor, owner, seat, surface, leaves: true );
        RunRound( compositor, owner, seat, surface, leaves: false );
        Assert.True( replay.Available );

        passingThrough = true;
        var before = compositor.Requests.Count;
        seat.Mouse.OnAxis( 10, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnFrame( );
        owner.Display.Roundtrip( );
        Assert.DoesNotContain( compositor.Requests.Skip( before ), r => r.StartsWith( "input empty", StringComparison.Ordinal ) );

        // A mirror surface in independent passthrough must not replay even while the toolbar monitor is interactive.
        passingThrough = false;
        using var mirror = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        mirror.InputArea = default( Rect2 );
        Assert.True( seat.IsPassingThrough( mirror.Surface ) );
        Assert.False( replay.TryReplay( owner.Display, owner.Compositor!, owner.Seat!, mirror.Surface, new( 500, 400 ),
            new RawWheelFrame { Time = 11, Vertical = new RawAxis { Value = 15, Seen = true } }, seat.IsPassingThrough( mirror.Surface ) ) );
    }

    private static void RunRound( FakeWaylandCompositor compositor, WaylandConnection owner, SeatInput seat, OverlaySurface surface, bool leaves )
    {
        compositor.Gestures.WheelReplay.HoldSyncs = true;
        seat.Mouse.OnAxis( 10, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnFrame( );
        WaitFor( ( ) => compositor.Gestures.WheelReplay.HeldSyncCount == 2 );
        compositor.Gestures.WheelReplay.AnswerNextSync( );
        owner.Display.Dispatch( );

        if ( leaves )
        {
            seat.Mouse.OnLeave( 11, surface.Surface );
            seat.Mouse.OnEnter( 12, surface.Surface, new WlFixed( 500 ), new WlFixed( 400 ) );
        }

        compositor.Gestures.WheelReplay.AnswerAllSyncs( );
        compositor.Gestures.WheelReplay.HoldSyncs = false;
        owner.Display.Roundtrip( );
    }

    private static void WaitFor( Func<bool> condition )
    {
        var deadline = Environment.TickCount64 + 5000;
        while ( !condition( ) )
        {
            Assert.True( Environment.TickCount64 < deadline, "Timed out waiting for fake compositor syncs." );
            Thread.Sleep( 1 );
        }
    }
}
