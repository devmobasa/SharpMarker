using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>The evdev button codes of wl_pointer, as the overlay maps them to its buttons; the side buttons follow Wayscriber.</summary>
[Collection( "Native environment" )]
public sealed class EvdevButtonTests
{
    [Theory]
    [InlineData( 0x110u, MouseButton.Left )]
    [InlineData( 0x111u, MouseButton.Right )]
    [InlineData( 0x112u, MouseButton.Middle )]
    [InlineData( 0x113u, MouseButton.Back )]
    [InlineData( 0x114u, MouseButton.Forward )]
    [InlineData( 0x115u, MouseButton.Forward )]
    [InlineData( 0x116u, MouseButton.Back )]
    [InlineData( 0x117u, MouseButton.Extra1 )]
    [InlineData( 0x118u, MouseButton.Extra2 )]
    [InlineData( 0x119u, MouseButton.Extra3 )]
    [InlineData( 0x11au, MouseButton.Extra4 )]
    public void EachCodeMapsToItsButton( uint code, MouseButton expected )
    {
        Assert.True( EvdevButtons.TryMap( code, out var button ) );
        Assert.Equal( expected, button );
    }

    [Theory]
    [InlineData( 0u )]
    [InlineData( 0x10fu )]
    [InlineData( 0x11bu )]
    [InlineData( 0x120u )]
    [InlineData( 0x14au )]
    public void OtherCodesAreNotTheOverlays( uint code ) => Assert.False( EvdevButtons.TryMap( code, out _ ) );

    [Fact]
    public void EveryButtonHasItsOwnHeldFlag( )
    {
        var flags = Enum.GetValues<MouseButton>( )
            .Select( EvdevButtons.Flag )
            .ToArray( );

        Assert.Equal( flags.Length, flags.Distinct( )
            .Count( ) );

        Assert.Equal( PointerButtons.Extra4, EvdevButtons.Flag( MouseButton.Extra4 ) );
        Assert.Equal( PointerButtons.StylusPrimary, EvdevButtons.Flag( MouseButton.StylusPrimary ) );
        Assert.Equal( PointerButtons.StylusSecondary, EvdevButtons.Flag( MouseButton.StylusSecondary ) );
        Assert.Equal( 0x7ff, flags.Aggregate( 0, ( all, flag ) => all | ( int ) flag ) );
    }

    /// <summary>The seat reports a side button's press and release, and the motion between them, which does not count a shortcut button as held.</summary>
    [Fact]
    public void ASideButtonReachesTheOverlayAsAButtonEvent( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var seat = new SeatInput( owner, surface, events.Add, _ => default, TimeProvider.System, NullLogger.Instance );
        seat.Mouse.OnEnter( 1, surface.Surface, new WlFixed( 10 ), new WlFixed( 10 ) );
        seat.Mouse.Flush( );
        events.Clear( );

        seat.Mouse.OnButton( 2, 0, 0x117, WlPointer.ButtonStateEnum.Pressed );
        seat.Mouse.OnMotion( 0, new WlFixed( 30 ), new WlFixed( 40 ) );
        seat.Mouse.Flush( );
        seat.Mouse.OnButton( 3, 0, 0x117, WlPointer.ButtonStateEnum.Released );
        seat.Mouse.OnButton( 4, 0, 0x11b, WlPointer.ButtonStateEnum.Pressed );

        Assert.Equal( [MouseButton.Extra1, MouseButton.Extra1], events.OfType<PointerButton>( )
            .Select( button => button.Button ) );

        Assert.Equal( [true, false], events.OfType<PointerButton>( )
            .Select( button => button.Pressed ) );

        Assert.Equal( PointerButtons.None, Assert.Single( events.OfType<PointerMoved>( ) )
            .Held );
    }

    /// <summary>A held side button is a shortcut, so it does not keep a finger from drawing.</summary>
    [Fact]
    public void AHeldSideButtonDoesNotBlockATouch( )
    {
        using var probe = new SeatProbe( );

        probe.Seat.Mouse.OnButton( 2, 0, 0x117, WlPointer.ButtonStateEnum.Pressed );
        probe.Touch.OnDown( 3, 0, probe.Surface.Surface, 5, new WlFixed( 100 ), new WlFixed( 120 ) );

        Assert.Contains( probe.Events.OfType<PointerButton>( ), button => button is { Button: MouseButton.Left, Pressed: true } );
    }

    /// <summary>A finger down does not drop a side button's press or release, which the shortcut needs.</summary>
    [Fact]
    public void ASideButtonStillReachesTheOverlayDuringATouch( )
    {
        using var probe = new SeatProbe( );

        probe.Touch.OnDown( 2, 0, probe.Surface.Surface, 5, new WlFixed( 100 ), new WlFixed( 120 ) );
        probe.Events.Clear( );
        probe.Seat.Mouse.OnButton( 3, 0, 0x116, WlPointer.ButtonStateEnum.Pressed );
        probe.Seat.Mouse.OnButton( 4, 0, 0x116, WlPointer.ButtonStateEnum.Released );

        Assert.Equal( [true, false], probe.Events.OfType<PointerButton>( )
            .Where( button => button.Button == MouseButton.Back )
            .Select( button => button.Pressed ) );
    }

    private sealed class SeatProbe : IDisposable
    {
        private readonly FakeWaylandCompositor _compositor = new( FakeWaylandCompositor.OverlayGlobals( ) );

        private readonly NativeEnvironmentVariable _inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

        private readonly WaylandConnection _connection;

        internal SeatProbe( )
        {
            WaylandConnection.TryCreate( NullLogger.Instance, _compositor.SocketPath, out var connection, out _ );
            _connection = connection!;
            _connection.Initialize( );
            Surface = new( _connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
            Seat = new( _connection, Surface, new TouchPointerSink( Events.Add ).Handle, _ => default, TimeProvider.System, NullLogger.Instance );
            Seat.Mouse.OnEnter( 1, Surface.Surface, new WlFixed( 10 ), new WlFixed( 10 ) );
            Seat.Mouse.Flush( );
            Events.Clear( );
        }

        internal OverlaySurface Surface { get; }

        internal SeatInput Seat { get; }

        internal List<InputEvent> Events { get; } = [];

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
}
