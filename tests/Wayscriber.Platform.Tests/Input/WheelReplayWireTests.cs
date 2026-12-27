using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging.Abstractions;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Platform.Wayland;
using Wayscriber.TestSupport;

namespace Wayscriber.Platform.Tests;

[Collection( "Native environment" )]
public sealed class WheelReplayWireTests
{
    private const uint WlrGlobalId = 201;

    private const int SyncWaitTimeoutMs = 5000;

    [Fact]
    public void EchoedReenterSendsTheCursorImageAgain( )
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

        compositor.SeatCapabilities( 7 );
        owner.Display.Roundtrip( );
        owner.Display.Roundtrip( );
        seat.SetCursor( "crosshair" );
        compositor.EnterPointer( 500, 400 );
        owner.Display.Roundtrip( );
        owner.Display.Roundtrip( );
        var cursorsBefore = CountCursors( compositor );
        Assert.True( cursorsBefore >= 1 );

        events.Clear( );
        compositor.Gestures.WheelReplay.HoldSyncs = true;
        compositor.PointerAxis( 0, 15 );
        compositor.PointerFrame( );
        owner.Display.Dispatch( );
        WaitFor( ( ) => compositor.Gestures.WheelReplay.HeldSyncCount == 2 );

        compositor.Gestures.WheelReplay.AnswerNextSync( );
        compositor.LeavePointer( );
        compositor.EnterPointer( 500, 400 );
        compositor.Gestures.WheelReplay.AnswerAllSyncs( );
        compositor.Gestures.WheelReplay.HoldSyncs = false;
        owner.Display.Roundtrip( );
        owner.Display.Roundtrip( );

        Assert.False( replay.InBatch );
        Assert.True( seat.Mouse.IsEntered );
        Assert.DoesNotContain( events.OfType<FocusChanged>( ), focus => !focus.Gained );
        Assert.Equal( cursorsBefore + 1, CountCursors( compositor ) );
    }

    [Fact]
    public void DiagonalAndStopOnlyFramesEmitAxisSourceAfterEachAxisWithoutEmptyMotionFrame( )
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
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 500 ), new WlFixed( 400 ) );

        // diagonal finger scroll
        var beforeDiagonal = compositor.Requests.Count;
        seat.Mouse.OnAxisSource( WlPointer.AxisSourceEnum.Finger );
        seat.Mouse.OnAxis( 10, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 12.5 ) );
        seat.Mouse.OnAxis( 10, WlPointer.AxisEnum.HorizontalScroll, new WlFixed( -7.5 ) );
        seat.Mouse.OnFrame( );
        owner.Display.Roundtrip( );

        var diagonal = AxisRequests( compositor, beforeDiagonal );

        Assert.Equal(
        [
            "zwlr_virtual_pointer_v1.axis 0 12.5",
            "zwlr_virtual_pointer_v1.axis_source 1",
            "zwlr_virtual_pointer_v1.axis 1 -7.5",
            "zwlr_virtual_pointer_v1.axis_source 1",
            "zwlr_virtual_pointer_v1.frame"
        ], diagonal );

        // stop-only finger lift
        var beforeStop = compositor.Requests.Count;
        seat.Mouse.OnAxisSource( WlPointer.AxisSourceEnum.Finger );
        seat.Mouse.OnAxisStop( 11, WlPointer.AxisEnum.VerticalScroll );
        seat.Mouse.OnAxisStop( 11, WlPointer.AxisEnum.HorizontalScroll );
        seat.Mouse.OnFrame( );
        owner.Display.Roundtrip( );

        var stopOnly = AxisRequests( compositor, beforeStop );

        Assert.Equal(
        [
            "zwlr_virtual_pointer_v1.axis_stop 0",
            "zwlr_virtual_pointer_v1.axis_source 1",
            "zwlr_virtual_pointer_v1.axis_stop 1",
            "zwlr_virtual_pointer_v1.axis_source 1",
            "zwlr_virtual_pointer_v1.frame"
        ], stopOnly );
    }

    private static int CountCursors( FakeWaylandCompositor compositor )
    {
        return compositor.Requests.Count( request =>
            request.StartsWith( "wl_pointer.set_cursor", StringComparison.Ordinal ) ||
            request.Contains( "set_shape", StringComparison.Ordinal ) );
    }

    private static string[] AxisRequests( FakeWaylandCompositor compositor, int skip )
    {
        var requests = compositor
            .Requests.Skip( skip )
            .Where( request => request.StartsWith( "zwlr_virtual_pointer_v1.", StringComparison.Ordinal ) )
            .ToArray( );

        var start = Array.FindIndex( requests, request => request.StartsWith( "zwlr_virtual_pointer_v1.axis", StringComparison.Ordinal ) );
        var end = Array.FindLastIndex( requests, request => request.StartsWith( "zwlr_virtual_pointer_v1.axis", StringComparison.Ordinal ) );
        Assert.True( start >= 0 && end >= start );

        // Include the motion-frame boundary check by slicing up to the first motion after the last axis request.
        var after = Array.FindIndex( requests, end + 1, request => request.StartsWith( "zwlr_virtual_pointer_v1.motion", StringComparison.Ordinal ) );
        Assert.True( after > end );

        return requests[start..after];
    }

    private static void WaitFor( Func<bool> condition )
    {
        var deadline = Environment.TickCount64 + SyncWaitTimeoutMs;
        while ( !condition( ) )
        {
            Assert.True( Environment.TickCount64 < deadline, "Timed out waiting for fake compositor syncs." );
            Thread.Sleep( 1 );
        }
    }
}
