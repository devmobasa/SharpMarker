using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// One finger acts as the left button, as in Wayscriber: it draws on the canvas and clicks the chrome. Other fingers and the mouse stay
/// out of its stroke, and a cancel from the compositor, or the touch device going away, abandons it.
/// </summary>
[Collection( "Native environment" )]
public sealed class TouchTests
{
    /// <summary>The seat's touch capability binds wl_touch; a finger's down, motion and up draw a stroke.</summary>
    [Fact]
    public void AFingerOnTheCanvasDrawsAStroke( )
    {
        using var fixture = Touchable( );

        var before = fixture.Controller.Build( );
        Assert.DoesNotContain( before, node => node.Key.Owner.StartsWith( "zoom-pill:move-", StringComparison.Ordinal ) );
        Assert.DoesNotContain( before, node => node.Key.Layer >= NodeLayer.Chrome && node.Bounds.Contains( new( 200, 200 ) ) );

        fixture.Server.TouchDown( 0, 200, 200 );
        fixture.Server.TouchMotion( 0, 260, 240 );
        fixture.Server.TouchMotion( 0, 320, 260 );
        fixture.Server.TouchUp( 0 );
        fixture.Pump( );

        Assert.Contains( "get_touch", fixture.Server.Requests );
        Assert.Single( fixture.Controller.State.Scene.Shapes );
        Assert.Contains( fixture.Controller.Build( ), node => node.Key.Owner == "zoom-pill:move-right" );
    }

    /// <summary>A finger on a toolbar button clicks it, as the left button does.</summary>
    [Fact]
    public void AFingerOnTheToolbarClicksIt( )
    {
        using var fixture = Touchable( );
        var select = fixture
            .Controller.Build( )
            .Single( node => node.Key.Owner == "toolbar:tool.select" ).Bounds.Center;

        fixture.Server.TouchDown( 0, ( int ) select.X, ( int ) select.Y );
        fixture.Server.TouchUp( 0 );
        fixture.Pump( );

        Assert.Equal( Tool.Select, fixture.Controller.State.Session.Tools.CurrentTool );
        Assert.Empty( fixture.Controller.State.Scene.Shapes );
    }

    /// <summary>The compositor taking the touch, or the touch device going away, abandons the stroke under way; the next finger draws.</summary>
    [Fact]
    public void ACancelOrALostDeviceAbandonsTheStroke( )
    {
        using var fixture = Touchable( );

        fixture.Server.TouchDown( 0, 200, 200 );
        fixture.Server.TouchMotion( 0, 300, 260 );
        fixture.Server.TouchCancel( );
        fixture.Pump( );
        Assert.Empty( fixture.Controller.State.Scene.Shapes );

        // Abandoned, not left unfinished: a release from the mouse finds no stroke to finish.
        fixture.Server.EnterPointer( 600, 600 );
        fixture.Server.LeftButton( false );
        fixture.Pump( );
        Assert.Empty( fixture.Controller.State.Scene.Shapes );

        fixture.Server.TouchDown( 1, 200, 300 );
        fixture.Server.TouchMotion( 1, 300, 360 );
        fixture.Server.SeatCapabilities( 3 );
        fixture.Flush( );
        Assert.Empty( fixture.Controller.State.Scene.Shapes );

        fixture.Server.SeatCapabilities( 7 );
        fixture.Flush( );
        fixture.Flush( );
        fixture.Server.TouchDown( 2, 200, 400 );
        fixture.Server.TouchMotion( 2, 300, 460 );
        fixture.Server.TouchUp( 2 );
        fixture.Pump( );

        Assert.Single( fixture.Controller.State.Scene.Shapes );
    }

    /// <summary>
    /// While a finger is down a second finger, the mouse's motion, buttons and wheel, and the pointer leaving, all stay out of its stroke;
    /// the finger's own motion goes out with its frame.
    /// </summary>
    [Fact]
    public void OtherFingersAndTheMouseStayOutOfAStroke( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var seat = new SeatInput( owner, surface, new TouchPointerSink( events.Add ).Handle, _ => default, TimeProvider.System, NullLogger.Instance );
        WlTouch.IEvents touch = seat;
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 10 ), new WlFixed( 10 ) );
        seat.Mouse.Flush( );
        events.Clear( );

        touch.OnDown( 2, 0, surface.Surface, 5, new WlFixed( 100 ), new WlFixed( 120 ) );
        touch.OnDown( 3, 0, surface.Surface, 6, new WlFixed( 400 ), new WlFixed( 400 ) );
        seat.Mouse.OnMotion( 0, new WlFixed( 600 ), new WlFixed( 600 ) );
        seat.Mouse.OnButton( 4, 0, 0x111, WlPointer.ButtonStateEnum.Pressed );
        seat.Mouse.OnAxis( 0, WlPointer.AxisEnum.VerticalScroll, new WlFixed( 15 ) );
        touch.OnMotion( 0, 6, new WlFixed( 420 ), new WlFixed( 420 ) );
        touch.OnMotion( 0, 5, new WlFixed( 140 ), new WlFixed( 150 ) );
        touch.OnFrame( );
        seat.Mouse.OnLeave( 5, surface.Surface );
        touch.OnUp( 6, 0, 6 );
        touch.OnUp( 7, 0, 5 );

        Assert.Equal( [
            "PointerMoved 100,120 None", "PointerButton 100,120 Left True", "PointerMoved 140,150 Left", "PointerButton 140,150 Left False",
            "PointerLeft"
        ], events.Select( Describe ) );
    }

    /// <summary>A finger on another surface, or on the overlay while it takes no input, as during a dialog, is not the overlay's.</summary>
    [Fact]
    public void AFingerElsewhereIsNotTheOverlays( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var seat = new SeatInput( owner, surface, new TouchPointerSink( events.Add ).Handle, _ => default, TimeProvider.System, NullLogger.Instance );
        WlTouch.IEvents touch = seat;
        var other = owner.Compositor!.CreateSurface( );

        touch.OnDown( 1, 0, other, 0, new WlFixed( 10 ), new WlFixed( 10 ) );
        touch.OnMotion( 0, 0, new WlFixed( 20 ), new WlFixed( 20 ) );
        touch.OnFrame( );
        touch.OnUp( 2, 0, 0 );
        touch.OnCancel( );
        surface.UnmapForDialog( );
        touch.OnDown( 3, 0, surface.Surface, 1, new WlFixed( 10 ), new WlFixed( 10 ) );
        touch.OnUp( 4, 0, 1 );

        Assert.Empty( events );
        other.Destroy( );
    }

    /// <summary>A finger is not taken while a mouse button is held, so it never runs into a mouse stroke; once the button is up it is.</summary>
    [Fact]
    public void AFingerWaitsForAHeldMouseButton( )
    {
        using var probe = new SeatProbe( );
        probe.Seat.Mouse.OnEnter( 1, probe.Surface.Surface, new WlFixed( 10 ), new WlFixed( 10 ) );
        probe.Seat.Mouse.OnButton( 2, 0, 0x110, WlPointer.ButtonStateEnum.Pressed );
        probe.Events.Clear( );

        probe.Touch.OnDown( 3, 0, probe.Surface.Surface, 0, new WlFixed( 100 ), new WlFixed( 120 ) );
        Assert.Empty( probe.Events );
        probe.Seat.Mouse.OnButton( 4, 0, 0x110, WlPointer.ButtonStateEnum.Released );
        probe.Events.Clear( );
        probe.Touch.OnDown( 5, 0, probe.Surface.Surface, 1, new WlFixed( 100 ), new WlFixed( 120 ) );

        Assert.Equal( ["PointerMoved 100,120 None", "PointerButton 100,120 Left True"], probe.Events.Select( Describe ) );
    }

    /// <summary>
    /// The pointer keeps its own place while a finger is down, whether it moves or enters meanwhile, and takes over there once the finger
    /// lifts, so its next click lands where it rests.
    /// </summary>
    [Fact]
    public void ThePointerTakesOverWhereItRestsOnceTheFingerLifts( )
    {
        using var probe = new SeatProbe( );
        probe.Touch.OnDown( 1, 0, probe.Surface.Surface, 0, new WlFixed( 100 ), new WlFixed( 120 ) );
        probe.Seat.Mouse.OnEnter( 2, probe.Surface.Surface, new WlFixed( 600 ), new WlFixed( 600 ) );
        probe.Seat.Mouse.OnMotion( 0, new WlFixed( 30 ), new WlFixed( 40 ) );
        probe.Seat.Mouse.OnFrame( );
        probe.Touch.OnMotion( 0, 0, new WlFixed( 140 ), new WlFixed( 150 ) );
        probe.Touch.OnFrame( );
        probe.Touch.OnUp( 3, 0, 0 );
        probe.Seat.Mouse.OnButton( 4, 0, 0x110, WlPointer.ButtonStateEnum.Pressed );

        Assert.Equal( [
            "PointerMoved 100,120 None", "PointerButton 100,120 Left True", "PointerMoved 140,150 Left", "PointerButton 140,150 Left False",
            "PointerMoved 30,40 None", "PointerButton 30,40 Left True"
        ], probe
            .Events.Where( input => input is not FocusChanged )
            .Select( Describe ) );
    }

    /// <summary>
    /// A finger that crosses onto a monitor showing another page lifts at the edge: its stroke is drawn up to the edge, however far its last
    /// sample was from it, and the rest of its motion and its lift go nowhere.
    /// </summary>
    [Fact]
    public void AFingerCrossingOntoAnotherPageLiftsAtTheEdge( )
    {
        using var probe = new SeatProbe( );
        probe.Seat.UsePlaces( _ => default( Vector2 ), ( _, _ ) => true, OtherPage.EdgeOn );
        probe.Touch.OnDown( 1, 0, probe.Surface.Surface, 0, new WlFixed( 100 ), new WlFixed( 120 ) );
        probe.Events.Clear( );

        probe.Touch.OnMotion( 0, 0, new WlFixed( 400 ), new WlFixed( 120 ) );
        probe.Touch.OnFrame( );
        probe.Touch.OnMotion( 0, 0, new WlFixed( 450 ), new WlFixed( 120 ) );
        probe.Touch.OnFrame( );
        probe.Touch.OnUp( 2, 0, 0 );

        Assert.Equal( ["PointerMoved 299,120 Left", "PointerButton 299,120 Left False", "PointerLeft"], probe.Events.Select( Describe ) );
    }

    /// <summary>A mouse frame in the middle of a touch frame does not end it: only where the finger is when its frame ends goes out.</summary>
    [Fact]
    public void AMouseFrameDoesNotEndATouchFrame( )
    {
        using var probe = new SeatProbe( );
        probe.Touch.OnDown( 1, 0, probe.Surface.Surface, 0, new WlFixed( 100 ), new WlFixed( 120 ) );
        probe.Events.Clear( );

        probe.Touch.OnMotion( 0, 0, new WlFixed( 110 ), new WlFixed( 110 ) );
        probe.Seat.Mouse.OnFrame( );
        probe.Seat.Mouse.Flush( );
        probe.Touch.OnMotion( 0, 0, new WlFixed( 130 ), new WlFixed( 130 ) );
        probe.Touch.OnFrame( );

        Assert.Equal( ["PointerMoved 130,130 Left"], probe.Events.Select( Describe ) );
    }

    /// <summary>A mouse button pressed while a finger is down goes nowhere, and so does its release after the finger lifts.</summary>
    [Fact]
    public void AMouseButtonPressedDuringAStrokeGoesNowhere( )
    {
        using var probe = new SeatProbe( );
        probe.Seat.Mouse.OnEnter( 1, probe.Surface.Surface, new WlFixed( 10 ), new WlFixed( 10 ) );
        probe.Touch.OnDown( 2, 0, probe.Surface.Surface, 0, new WlFixed( 100 ), new WlFixed( 120 ) );

        probe.Seat.Mouse.OnButton( 3, 0, 0x111, WlPointer.ButtonStateEnum.Pressed );
        probe.Touch.OnUp( 4, 0, 0 );
        probe.Seat.Mouse.OnButton( 5, 0, 0x111, WlPointer.ButtonStateEnum.Released );

        Assert.DoesNotContain( probe.Events, input => input is PointerButton { Button: MouseButton.Right } );
    }

    /// <summary>
    /// A press swallowed during a stroke whose release never comes, as when the pointer leaves for a dialog, leaves nothing behind: the next
    /// press and its release go out as ever.
    /// </summary>
    [Fact]
    public void ASwallowedPressWhoseReleaseIsLostLeavesNothingBehind( )
    {
        using var probe = new SeatProbe( );
        probe.Seat.Mouse.OnEnter( 1, probe.Surface.Surface, new WlFixed( 10 ), new WlFixed( 10 ) );
        probe.Touch.OnDown( 2, 0, probe.Surface.Surface, 0, new WlFixed( 100 ), new WlFixed( 120 ) );
        probe.Seat.Mouse.OnButton( 3, 0, 0x110, WlPointer.ButtonStateEnum.Pressed );
        probe.Seat.Mouse.OnLeave( 4, probe.Surface.Surface );
        probe.Touch.OnUp( 5, 0, 0 );
        probe.Seat.Mouse.OnEnter( 6, probe.Surface.Surface, new WlFixed( 20 ), new WlFixed( 20 ) );
        probe.Events.Clear( );

        probe.Seat.Mouse.OnButton( 7, 0, 0x110, WlPointer.ButtonStateEnum.Pressed );
        probe.Seat.Mouse.OnButton( 8, 0, 0x110, WlPointer.ButtonStateEnum.Released );

        Assert.Equal( ["PointerMoved 20,20 None", "PointerButton 20,20 Left True", "PointerButton 20,20 Left False"], probe
            .Events.Where( input => input is not FocusChanged )
            .Select( Describe ) );
    }

    /// <summary>
    /// A cancel with the mouse still over the overlay ends the finger's press without the pointer leaving, so what the pointer shows stays,
    /// and the pointer takes over where it rests.
    /// </summary>
    [Fact]
    public void ACancelWithTheMouseOverTheOverlayIsNoLeave( )
    {
        using var probe = new SeatProbe( );
        probe.Seat.Mouse.OnEnter( 1, probe.Surface.Surface, new WlFixed( 10 ), new WlFixed( 10 ) );
        probe.Seat.Mouse.Flush( );
        probe.Touch.OnDown( 2, 0, probe.Surface.Surface, 0, new WlFixed( 100 ), new WlFixed( 120 ) );

        probe.Touch.OnCancel( );

        Assert.DoesNotContain( probe.Events, input => input is PointerLeft );
        Assert.Equal( ["PointerButton 100,120 Left True", "PointerCanceled", "PointerMoved 10,10 None"], probe
            .Events.TakeLast( 3 )
            .Select( Describe ) );
    }

    /// <summary>Pointer motion during a stroke is forgotten when the pointer leaves, so nothing hovers after the finger lifts or is cancelled.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void APointerThatLeftDuringAStrokeLeavesNoHover( bool cancel )
    {
        using var probe = new SeatProbe( );
        probe.Seat.Mouse.OnEnter( 1, probe.Surface.Surface, new WlFixed( 10 ), new WlFixed( 10 ) );
        probe.Seat.Mouse.Flush( );
        probe.Touch.OnDown( 2, 0, probe.Surface.Surface, 0, new WlFixed( 100 ), new WlFixed( 120 ) );
        probe.Seat.Mouse.OnMotion( 0, new WlFixed( 30 ), new WlFixed( 40 ) );
        probe.Seat.Mouse.OnLeave( 3, probe.Surface.Surface );

        if ( cancel )
        {
            probe.Touch.OnCancel( );
        }
        else
        {
            probe.Touch.OnUp( 4, 0, 0 );
        }

        probe.Seat.Mouse.Flush( );

        Assert.IsType<PointerLeft>( probe.Events[^1] );
    }

    /// <summary>The mouse going away while a finger draws takes nothing from its stroke.</summary>
    [Fact]
    public void LosingTheMouseKeepsAStroke( )
    {
        using var fixture = Touchable( );
        fixture.Server.TouchDown( 0, 200, 200 );
        fixture.Server.TouchMotion( 0, 260, 240 );
        fixture.Pump( );

        fixture.Server.SeatCapabilities( 6 );
        fixture.Flush( );
        fixture.Server.TouchMotion( 0, 320, 260 );
        fixture.Server.TouchUp( 0 );
        fixture.Pump( );

        Assert.Single( fixture.Controller.State.Scene.Shapes );
    }

    private static RuntimeFixture Touchable( )
    {
        // Leave these canvas strokes clear of the status line when the wider board pan pill makes it stack above the pill.
        var fixture = new RuntimeFixture( size: new( 400, 400 ) );
        fixture.Server.SeatCapabilities( 7 );

        // One roundtrip sends the capability, the next has the compositor take the request for the touch device.
        fixture.Flush( );
        fixture.Flush( );

        return fixture;
    }

    /// <summary>A seat on the fake compositor, its overlay surface and the events it sends.</summary>
    private sealed class SeatProbe : IDisposable
    {
        private readonly FakeWaylandCompositor _compositor = new( FakeWaylandCompositor.OverlayGlobals( ) );

        private readonly IDisposable _inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

        private readonly WaylandConnection _connection;

        internal SeatProbe( )
        {
            WaylandConnection.TryCreate( NullLogger.Instance, _compositor.SocketPath, out var connection, out _ );
            _connection = connection!;
            _connection.Initialize( );
            Surface = new( _connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
            Seat = new( _connection, Surface, new TouchPointerSink( Events.Add ).Handle, _ => default, TimeProvider.System, NullLogger.Instance );
        }

        internal List<InputEvent> Events { get; } = [];

        internal OverlaySurface Surface { get; }

        internal SeatInput Seat { get; }

        internal WlTouch.IEvents Touch => Seat;

        public void Dispose( )
        {
            Seat.Dispose( );
            Surface.Dispose( );
            _connection.Dispose( );
            _inherited.Dispose( );
            _compositor.Dispose( );
        }
    }

    private static string Describe( InputEvent input ) => input switch
    {
        PointerMoved moved => FormattableString.Invariant( $"PointerMoved {moved.Position.X},{moved.Position.Y} {moved.Held}" ),
        PointerButton button => FormattableString.Invariant( $"PointerButton {button.Position.X},{button.Position.Y} {button.Button} {button.Pressed}" ),
        _ => input.GetType( )
            .Name
    };
}
