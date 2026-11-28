using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TabletFrameTests
{
    private const string SelectionCommandId = "tool.select";

    private const string ChipDrawNode = "passthrough-chip:draw";

    private const string ToolbarSelectNode = "toolbar:tool.select";

    /// <summary>Where another monitor's surface sits relative to the toolbar's.</summary>
    private const float OtherMonitor = 1000;

    [Fact]
    public void PassthroughKeepsTheChipClickableDropsBarrelBindingsAndLetsTheTabletDrawAfterDraw( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.Add( new( SelectionCommandId ), ["StylusPrimary"] ) };
        var scenario = Scenario.Start( config );
        scenario.App.PassthroughSupported = true;
        scenario.Command( CommandNames.TogglePassthrough );
        using var client = new TabletClient( );
        client.Input = input => scenario.App.Handle( input );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (250, 250), Down = true } );
        client.Frame( tool, new( ) { Down = false, Button = (0x14b, true) } );
        client.Frame( tool, new( ) { Button = (0x14b, false) } );
        Assert.Empty( scenario.App.State.Scene.Shapes );
        Assert.Equal( Tool.Pen, scenario.App.State.Session.Tools.CurrentTool );
        var draw = scenario.App
            .Build( )
            .Single( node => node.Key.Owner == ChipDrawNode ).Bounds.Center;

        client.Frame( tool, new( ) { Position = (( int ) draw.X, ( int ) draw.Y), Down = true } );
        client.Frame( tool, new( ) { Down = false } );
        Assert.False( scenario.App.PassingThrough );
        client.Frame( tool, new( ) { Position = (250, 250), Down = true } );
        client.Frame( tool, new( ) { Position = (350, 250), Down = false } );
        Assert.Single( scenario.App.State.Scene.Shapes );
        client.Frame( tool, new( ) { Button = (0x14b, true) } );
        client.Frame( tool, new( ) { Button = (0x14b, false) } );
        Assert.Equal( Tool.Select, scenario.App.State.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ATabletTipClicksTheToolbarThroughTheSameRouterAsAMouse( )
    {
        var scenario = Scenario.Start( );
        using var client = new TabletClient( );
        client.Input = input => scenario.App.Handle( input );
        var select = scenario.App
            .Build( )
            .Single( node => node.Key.Owner == ToolbarSelectNode ).Bounds.Center;

        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (( int ) select.X, ( int ) select.Y), Down = true } );
        client.Frame( tool, new( ) { Down = false } );
        Assert.Equal( Tool.Select, scenario.App.State.Session.Tools.CurrentTool );
        Assert.Empty( scenario.App.State.Scene.Shapes );
    }

    [Fact]
    public void FramesCarryPressPressureAndStationaryContactSamplesButDeduplicateHover( )
    {
        using var client = new TabletClient( );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 200), Pressure = 0 } );
        Assert.Single( client.Events.OfType<PointerMoved>( ) );
        client.Frame( tool, new( ) { Position = (100, 200), Pressure = 30000 } );
        Assert.Single( client.Events.OfType<PointerMoved>( ) );
        client.Frame( tool, new( ) { Down = true, Pressure = 32768 } );
        var press = Assert.Single( client.Events.OfType<PointerButton>( ) );
        Assert.True( press.Pressed );
        Assert.InRange( press.Pressure!.Value, .5000f, .5001f );
        client.Events.Clear( );
        client.Frame( tool, new( ) { Pressure = 65535 } );
        var sample = Assert.Single( client.Events.OfType<PointerMoved>( ) );
        Assert.Equal( new( 100, 200 ), sample.Position );
        Assert.Equal( PointerButtons.Left, sample.Held );
        Assert.Equal( 1, sample.Pressure );
        client.Frame( tool, new( ) { Pressure = 65535 } );
        Assert.Single( client.Events.OfType<PointerMoved>( ) );
    }

    /// <summary>
    /// A pen that crosses onto a monitor showing another page ends its stroke at the edge with its pressure, however far its last sample was
    /// from it, and hovers there until its tip lifts.
    /// </summary>
    [Fact]
    public void APenCrossingOntoAnotherPageEndsItsStrokeAtTheEdge( )
    {
        using var client = new TabletClient( );
        client.Seat.UsePlaces( _ => default( Vector2 ), ( _, _ ) => true, OtherPage.EdgeOn );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 200), Down = true, Pressure = 32768 } );
        client.Events.Clear( );

        client.Frame( tool, new( ) { Position = (400, 200) } );
        client.Frame( tool, new( ) { Position = (450, 200), Down = false } );

        var edge = new Point2( OtherPage.Start - 1, 200 );
        var release = Assert.Single( client.Events.OfType<PointerButton>( ) );
        Assert.Equal( (edge, false), (release.Position, release.Pressed) );
        Assert.InRange( release.Pressure!.Value, .5000f, .5001f );

        var moves = client.Events.OfType<PointerMoved>( );
        Assert.Equal( [(edge, PointerButtons.Left), (new( 400, 200 ), PointerButtons.None), (new( 450, 200 ), PointerButtons.None)],
            moves.Select( moved => (moved.Position, moved.Held) ) );
    }

    /// <summary>
    /// A pen near another monitor when the toolbar moves to it is placed again relative to the toolbar's new surface: one whose hover asked
    /// for the toolbar draws there once it comes, and one that drew there at that monitor's place now draws at the new surface's own.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void APenNearTheMonitorTheToolbarMovesToIsPlacedAgain( bool keepsToolbar )
    {
        using var client = new TabletClient( );
        var toolbar = client.Surface;
        using var other = new OverlaySurface( client.Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        client.Seat.KeepsToolbar = keepsToolbar;
        client.Seat.UsePlaces( surface => surface == toolbar.Surface ? default : new Vector2( OtherMonitor, 0 ), ( _, _ ) => true,
            ( _, _ ) => null );

        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 200) } );
        toolbar = other;
        client.Seat.Activate( other );
        client.Frame( tool, new( ) { Position = (150, 200) } );

        var hover = client
            .Events.OfType<PointerMoved>( )
            .Last( );

        Assert.True( client
            .Events.OfType<StylusProximity>( )
            .Last( ).Near );
        Assert.Equal( (new Point2( 150, 200 ), PointerButtons.None), (hover.Position, hover.Held) );
    }

    /// <summary>
    /// A pen left on the monitor the toolbar moved away from, by Next monitor, no longer draws there; its tip going down there brings the
    /// toolbar back, as a finger's does, and the pen draws there once the toolbar has come.
    /// </summary>
    [Fact]
    public void APenLeftOnTheMonitorTheToolbarLeftBringsItBackWithItsTip( )
    {
        using var client = new TabletClient( );
        using var other = new OverlaySurface( client.Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var toolbar = other;
        client.Seat.UsePlaces( surface => surface == toolbar.Surface ? default : new Vector2( OtherMonitor, 0 ), ( _, _ ) => true,
            ( _, _ ) => null );

        client.Seat.Activate( other );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 200) } );

        toolbar = client.Surface;
        client.Seat.Activate( client.Surface );
        client.Frame( tool, new( ) { Position = (150, 200), Down = true } );

        Assert.False( client
            .Events.OfType<StylusProximity>( )
            .Last( ).Near );
        Assert.Equal( (other.Surface, true), client.Seat.TakePressedElsewhere( ) );

        toolbar = other;
        client.Seat.Activate( other );
        client.Frame( tool, new( ) { Down = false } );
        client.Frame( tool, new( ) { Position = (160, 200), Down = true } );

        var press = client
            .Events.OfType<PointerButton>( )
            .Last( );

        Assert.Equal( (new Point2( 160, 200 ), true), (press.Position, press.Pressed) );
    }

    /// <summary>
    /// A pen that arrives at another monitor already touching, its proximity and tip in one frame, asks for the toolbar as a touch, as a
    /// finger or click does, rather than as a hover, which a zoom or freeze would keep from coming.
    /// </summary>
    [Fact]
    public void APenArrivingTouchingAnotherMonitorAsksForTheToolbarAsATouch( )
    {
        using var client = new TabletClient( );
        using var other = new OverlaySurface( client.Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        client.Seat.UsePlaces( surface => surface == client.Surface.Surface ? default : new Vector2( OtherMonitor, 0 ), ( _, _ ) => true,
            ( _, _ ) => null );

        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 200), Down = true } );

        Assert.Equal( (other.Surface, true), client.Seat.TakePressedElsewhere( ) );
        Assert.Empty( client.Events.OfType<PointerButton>( ) );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void UpThenProximityOutCommitsAndAbnormalLossCancels( bool normalUp, bool tabletOnly )
    {
        var scenario = Scenario.Start( );
        using var client = new TabletClient( tabletOnly: tabletOnly );
        client.Input = input => scenario.App.Handle( input );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 220), Down = true, Pressure = 32768 } );
        client.Frame( tool, new( ) { Position = (200, 220), Pressure = 65535 } );
        client.Frame( tool, new( ) { Down = normalUp ? false : null, Near = false } );
        Assert.Equal( normalUp ? 1 : 0, scenario.App.State.Scene.Shapes.Length );
        Assert.Equal( normalUp ? 0 : 1, client.Events.OfType<PointerCanceled>( ).Count( ) );
        Assert.Equal( [true, false], client.Events.OfType<StylusProximity>( ).Select( item => item.Near ) );
    }

    [Fact]
    public void MouseMotionWheelAndSwallowedButtonReleasesCannotEnterATabletStroke( )
    {
        var scenario = Scenario.Start( );
        using var client = new TabletClient( );
        client.Input = input => scenario.App.Handle( input );
        client.Compositor.EnterPointer( 300, 220 );
        client.Roundtrip( );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 220), Down = true } );
        client.Events.Clear( );
        client.Compositor.MovePointer( 700, 450 );
        client.Compositor.Scroll( false, 1 );
        client.Compositor.LeftButton( true );
        client.Roundtrip( );
        Assert.Empty( client.Events.OfType<PointerMoved>( ) );
        Assert.Empty( client.Events.OfType<Scrolled>( ) );
        Assert.Empty( client.Events.OfType<PointerButton>( ) );
        client.Frame( tool, new( ) { Position = (200, 220), Down = false } );
        client.Compositor.LeftButton( false );
        client.Roundtrip( );
        var stroke = Assert.IsType<StrokeShape>( Assert.Single( scenario.App.State.Scene.Shapes ) );
        Assert.All( stroke.Points, point => Assert.Equal( 0, point.Y ) );
        Assert.Equal( new( 700, 450 ), client.Events.OfType<PointerMoved>( ).Last( ).Position );
        Assert.Single( client.Events.OfType<PointerButton>( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TabletHoverCannotMoveTheAdmittedMouseOrTouchContact( bool touch )
    {
        using var client = new TabletClient( );
        client.Compositor.SeatCapabilities( 7 );
        client.Roundtrip( );
        client.Roundtrip( );
        client.Compositor.EnterPointer( 100, 220 );
        client.Roundtrip( );
        if ( touch )
        {
            client.Compositor.TouchDown( 1, 100, 220 );
        }
        else
        {
            client.Compositor.LeftButton( true );
        }

        client.Roundtrip( );
        client.Events.Clear( );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (700, 450), Down = touch ? null : true } );
        client.Frame( tool, new( ) { Position = (710, 460), Down = touch ? null : false } );
        Assert.Empty( client.Events.OfType<PointerMoved>( ) );
        Assert.Empty( client.Events.OfType<PointerButton>( ) );
        if ( touch )
        {
            client.Compositor.TouchMotion( 1, 200, 220 );
            client.Compositor.TouchUp( 1 );
        }
        else
        {
            client.Compositor.MovePointer( 200, 220 );
            client.Compositor.LeftButton( false );
        }

        client.Roundtrip( );
        Assert.Equal( new( 710, 460 ), client.Events.OfType<PointerMoved>( ).Last( ).Position );
        Assert.Single( client.Events.OfType<PointerButton>( ) );
    }

    [Fact]
    public void AnotherToolAndItsLossDoNotCancelTheContactOwner( )
    {
        using var client = new TabletClient( );
        var first = client.AddTree( );
        var second = client.AddTree( );
        client.Frame( first, new( ) { Near = true, Position = (100, 220), Down = true } );
        client.Events.Clear( );
        client.Frame( second, new( ) { Near = true, Position = (600, 400), Down = true } );
        client.Frame( second, new( ) { Position = (700, 450), Near = false } );
        Assert.Empty( client.Events.OfType<PointerMoved>( ) );
        Assert.Empty( client.Events.OfType<PointerButton>( ) );
        Assert.Empty( client.Events.OfType<PointerCanceled>( ) );
        client.Frame( first, new( ) { Position = (200, 220), Down = false } );
        Assert.Single( client.Events.OfType<PointerButton>( ) );
    }

    [Fact]
    public void LosingTheMouseWhileATabletHoversCancelsTheMouseBeforeReturningToTabletHover( )
    {
        using var client = new TabletClient( );
        var tool = client.AddTree( );
        client.Compositor.EnterPointer( 100, 220 );
        client.Compositor.LeftButton( true );
        client.Roundtrip( );
        client.Frame( tool, new( ) { Near = true, Position = (600, 400) } );
        client.Events.Clear( );
        client.Compositor.SeatCapabilities( 2 );
        client.Roundtrip( );
        Assert.Single( client.Events.OfType<PointerCanceled>( ) );
        Assert.Equal( new( 600, 400 ), Assert.Single( client.Events.OfType<PointerMoved>( ) ).Position );
    }

    [Fact]
    public void LosingTheMouseDoesNotTakeAnAdmittedTabletStrokeFromItsOwner( )
    {
        var scenario = Scenario.Start( );
        using var client = new TabletClient( );
        client.Input = input => scenario.App.Handle( input );
        client.Compositor.EnterPointer( 500, 300 );
        client.Roundtrip( );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 220), Down = true } );
        client.Compositor.SeatCapabilities( 2 );
        client.Roundtrip( );
        Assert.Empty( client.Events.OfType<PointerCanceled>( ) );
        client.Frame( tool, new( ) { Position = (200, 220), Down = false } );
        Assert.Single( scenario.Scene.Shapes );
    }

    [Fact]
    public void SeatLossCancelsTheTipAndProximityBeforeAReplacementToolDraws( )
    {
        var scenario = Scenario.Start( );
        using var client = new TabletClient( );
        client.Input = input => scenario.App.Handle( input );
        var eraser = client.AddTree( eraser: true );
        client.Frame( eraser, new( ) { Near = true, Position = (100, 220), Down = true } );
        Assert.Contains( client.Events, input => input is StylusProximity { Near: true, Eraser: true } );
        client.Compositor.RemoveGlobal( 104 );
        client.Roundtrip( );
        client.Roundtrip( );
        Assert.Single( client.Events.OfType<PointerCanceled>( ) );
        Assert.False( client.Events.OfType<StylusProximity>( ).Last( ).Near );
        Assert.Empty( scenario.Scene.Shapes );
        client.Compositor.AnnounceGlobal( new( 105, "wl_seat", 5 ) );
        client.Roundtrip( );
        client.Roundtrip( );
        var pen = client.AddTree( );
        client.Frame( pen, new( ) { Near = true, Position = (100, 220), Down = true } );
        client.Frame( pen, new( ) { Position = (200, 220), Down = false } );
        Assert.Single( scenario.Scene.Shapes );
        Assert.Null( client.Compositor.Failure );
    }
}
