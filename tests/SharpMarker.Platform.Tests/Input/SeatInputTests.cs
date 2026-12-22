using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class SeatInputTests
{
    [Fact]
    public void PointerMotionFlushesAtDispatchEndAndScrollUsesOnePrecisionSource( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance );
        seat.Mouse.OnEnter( 42, surface.Surface, new WlFixed( 20 ), new WlFixed( 30 ) );
        seat.Mouse.OnMotion( 1, new WlFixed( 50 ), new WlFixed( 60 ) );
        seat.Mouse.OnAxis( 1, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnAxisDiscrete( WlPointer.AxisEnum.VerticalScroll, 1 );
        seat.Mouse.OnAxisValue120( WlPointer.AxisEnum.VerticalScroll, 60 );
        seat.Mouse.Flush( );
        Assert.Equal( new Point2( 50, 60 ), Assert.Single( events.OfType<PointerMoved>( ) )
            .Position );

        Assert.Equal( -.5f, Assert.Single( events.OfType<Scrolled>( ) )
            .Steps );

        seat.Mouse.Flush( );
        Assert.Single( events.OfType<Scrolled>( ) );
        var other = owner.Compositor!.CreateSurface( );
        seat.Mouse.OnEnter( 43, other, new WlFixed( 90 ), new WlFixed( 90 ) );
        seat.Mouse.OnMotion( 2, new WlFixed( 100 ), new WlFixed( 100 ) );
        seat.Mouse.Flush( );
        Assert.Single( events.OfType<PointerMoved>( ) );
        other.Destroy( );
    }

    /// <summary>The enter tells where the pointer rests, so it goes out with the frame as motion; a ruler opened before it moves starts there.</summary>
    [Fact]
    public void ThePointersEnterPositionGoesOutAsMotion( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance );

        seat.Mouse.OnEnter( 42, surface.Surface, new WlFixed( 120 ), new WlFixed( 80 ) );
        seat.Mouse.OnFrame( );

        Assert.Equal( new Point2( 120, 80 ), Assert.Single( events.OfType<PointerMoved>( ) )
            .Position );
    }

    [Fact]
    public void AWheelNotchUpScrollsUpwardAndANotchDownScrollsDownward( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 20 ), new WlFixed( 30 ) );

        // Wayland reports a notch up as negative vertical motion, in each of its three precisions.
        seat.Mouse.OnAxisSource( WlPointer.AxisSourceEnum.Wheel );
        seat.Mouse.OnAxis( 1, WlPointer.AxisEnum.VerticalScroll, new WlFixed( -15 ) );
        seat.Mouse.OnAxisDiscrete( WlPointer.AxisEnum.VerticalScroll, -1 );
        seat.Mouse.OnAxisValue120( WlPointer.AxisEnum.VerticalScroll, -120 );
        seat.Mouse.OnFrame( );
        seat.Mouse.OnAxis( 2, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 30 ) );
        seat.Mouse.OnFrame( );

        var scrolls = events
            .OfType<Scrolled>( )
            .ToArray( );

        Assert.Equal( [1f, -2f], scrolls.Select( scroll => scroll.Steps ) );
        Assert.All( scrolls, scroll => Assert.Equal( ScrollAxis.Vertical, scroll.Axis ) );
    }

    [Fact]
    public void HorizontalScrollPreservesFractionalValue120Steps( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 20 ), new WlFixed( 30 ) );
        seat.Mouse.OnAxis( 1, WlPointer.AxisEnum.HorizontalScroll, new WlFixed( 15 ) );
        seat.Mouse.OnAxisDiscrete( WlPointer.AxisEnum.HorizontalScroll, 1 );
        seat.Mouse.OnAxisValue120( WlPointer.AxisEnum.HorizontalScroll, 30 );
        seat.Mouse.Flush( );
        var scroll = Assert.Single( events.OfType<Scrolled>( ) );
        Assert.Equal( ScrollAxis.Horizontal, scroll.Axis );
        Assert.Equal( .25f, scroll.Steps );
    }

    [Fact]
    public void RepeatRetiresWhenTheRouterOwnerChangesAndEmitsOnlyOnePerTick( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        var clock = new ManualTimeProvider( );
        var focus = new KeyboardOwner( null, 1, 1, 1 );
        using var seat = new SeatInput( owner, surface, events.Add, _ => focus, clock, NullLogger.Instance );
        owner.Display.Roundtrip( ); // Delivers the transferred keymap after the adapter claims its events.
        seat.Keyboard.OnEnter( 1, surface.Surface, ReadOnlySpan<int>.Empty );
        seat.Keyboard.OnRepeatInfo( 25, 100 );
        seat.Keyboard.OnKey( 2, 0, 106, WlKeyboard.KeyStateEnum.Pressed );
        clock.Advance( TimeSpan.FromSeconds( 1 ) );
        seat.Keyboard.Tick( );
        Assert.Single( events.OfType<KeyEvent>( ), key => key.Repeat );
        focus = focus with { StackVersion = 2 };
        clock.Advance( TimeSpan.FromSeconds( 1 ) );
        seat.Keyboard.Tick( );
        Assert.Null( seat.Keyboard.RepeatDeadline );
        Assert.Single( events.OfType<KeyEvent>( ), key => key.Repeat );
    }

    [Fact]
    public void EnablingTextProtocolWithoutAnInputMethodKeepsOrdinaryTypingWorking( )
    {
        using var compositor = new FakeWaylandCompositor( [.. FakeWaylandCompositor.OverlayGlobals( ), new( 105, "zwp_text_input_manager_v3", 1 )] );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance );
        owner.Display.Roundtrip( );
        seat.Keyboard.OnEnter( 1, surface.Surface, ReadOnlySpan<int>.Empty );
        seat.Keyboard.EnableText( new Rect2( 10, 10, 11, 30 ) );
        compositor.TextEnter( );
        owner.Display.Roundtrip( );
        seat.Keyboard.OnKey( 2, 0, 30, WlKeyboard.KeyStateEnum.Pressed );
        Assert.Equal( "a", Assert.Single( events.OfType<KeyEvent>( ) )
            .Text );
    }
}
