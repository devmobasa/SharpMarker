using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class PalmHandlingTests
{
    private const string ToolbarSelectNode = "toolbar:tool.select";

    private const int OtherMonitorLogicalPx = 800;

    private const uint AllCapabilities = 7;

    private const uint PointerAndKeyboard = 3;

    private const uint OriginalSeat = 104;

    private const uint ReplacementSeat = 105;

    [Theory]
    [InlineData( FingerDrawingMode.UnlessPenNearby )]
    [InlineData( FingerDrawingMode.Always )]
    public void PenTipAbandonsFingerInkAndDrainsEveryFingerBeforeDrawingResumes( FingerDrawingMode mode )
    {
        var time = new ManualTimeProvider( );
        using var client = Touchable( time, mode );
        var scenario = Scenario.Start( );
        client.Input = input => scenario.App.Handle( input );
        StrokeStart( client, 1 );
        Assert.True( scenario.App.State.HasPreview );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (400, 300) } );
        Assert.True( scenario.App.State.HasPreview );
        client.Frame( tool, new( ) { Down = true } );

        Assert.Single( client.Events.OfType<PointerCanceled>( ) );
        Assert.Empty( scenario.Scene.Shapes );
        Assert.Equal( 0, scenario.UndoCount );
        client.Frame( tool, new( ) { Position = (500, 350), Down = false, Near = false } );
        var penStroke = Assert.IsType<StrokeShape>( Assert.Single( scenario.Scene.Shapes ) );

        Assert.Equal( new Point2( 400, 300 ), penStroke.Placement.Origin );
        Assert.Equal( 1, scenario.UndoCount );

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        client.Events.Clear( );
        client.Compositor.TouchMotion( 1, 600, 400 );
        StrokeStart( client, 2 );
        client.Compositor.TouchUp( 1 );
        StrokeStart( client, 3 );
        client.Compositor.TouchUp( 2 );
        client.Compositor.TouchUp( 3 );
        client.Roundtrip( );
        Assert.Empty( client.Events );
        Assert.Single( scenario.Scene.Shapes );

        DrawFinger( client, 4 );
        Assert.Equal( 2, scenario.Scene.Shapes.Length );
        Assert.Equal( 2, scenario.UndoCount );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void ASequenceStartingNearAnyPenHasNoCanvasChromeOrPlacementEffects( bool toolbar, bool reverse )
    {
        var time = new ManualTimeProvider( );
        using var client = Touchable( time );
        var scenario = Scenario.Start( );
        client.Input = input => scenario.App.Handle( input );
        var first = client.AddTree( );
        var second = client.AddTree( );
        client.Frame( first, new( ) { Near = true, Position = (400, 300) } );
        client.Frame( second, new( ) { Near = true, Position = (500, 300) } );
        client.Frame( reverse ? second : first, new( ) { Near = false } );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        var point = new Point2( 200, 220 );
        if ( toolbar )
        {
            point = scenario.App
                .Build( )
                .Single( node => node.Key.Owner == ToolbarSelectNode ).Bounds.Center;
        }

        client.Events.Clear( );
        client.Compositor.TouchDown( 1, ( int ) point.X, ( int ) point.Y );
        client.Compositor.TouchMotion( 1, 250, 250 );
        client.Compositor.TouchDown( 2, 260, 250 );
        client.Roundtrip( );
        Assert.Empty( client.Events );
        Assert.Null( client.Seat.TakePressedElsewhere( ) );
        client.Frame( reverse ? first : second, new( ) { Near = false } );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        client.Events.Clear( );
        client.Compositor.TouchUp( 1 );
        DrawFinger( client, 3 );
        client.Compositor.TouchUp( 2 );
        client.Roundtrip( );

        Assert.Empty( client.Events );
        Assert.Empty( scenario.Scene.Shapes );
        Assert.Equal( Tool.Pen, scenario.Session.Tools.CurrentTool );
        DrawFinger( client, 4 );
        Assert.Single( scenario.Scene.Shapes );
    }

    [Theory]
    [InlineData( false, 999, false )]
    [InlineData( false, 1000, true )]
    [InlineData( true, 999, false )]
    [InlineData( true, 1000, true )]
    public void QuietWindowUsesTheInjectedClockIncludingToolRemoval( bool removed, int milliseconds, bool draws )
    {
        // A non-default frequency catches treating timestamp ticks as milliseconds.
        var time = new ManualTimeProvider( timestamp: 0, frequency: TimeSpan.TicksPerSecond );
        using var client = Touchable( time );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (400, 300) } );
        if ( removed )
        {
            client.Compositor.RemoveTabletTree( tool );
            client.Roundtrip( );
        }
        else
        {
            client.Frame( tool, new( ) { Near = false } );
        }

        time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );
        client.Events.Clear( );
        DrawFinger( client, 1 );

        Assert.Equal( draws ? 2 : 0, client.Events.OfType<PointerButton>( ).Count( ) );
        if ( !draws )
        {
            Assert.Empty( client.Events );
        }
    }

    [Fact]
    public void AlwaysAllowsFingerDrawingWhileAPenHovers( )
    {
        using var client = Touchable( new ManualTimeProvider( ), FingerDrawingMode.Always );
        var scenario = Scenario.Start( );
        client.Input = input => scenario.App.Handle( input );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (400, 300) } );

        DrawFinger( client, 1 );

        Assert.Single( scenario.Scene.Shapes );
    }

    [Fact]
    public void WithoutNativeTabletBindingTheDefaultAllowsFingerDrawing( )
    {
        using var client = Touchable( new ManualTimeProvider( ), nativeTablet: false );
        var scenario = Scenario.Start( );
        client.Input = input => scenario.App.Handle( input );

        DrawFinger( client, 1 );

        Assert.Single( scenario.Scene.Shapes );
        Assert.DoesNotContain( "bind zwp_tablet_manager_v2 v1", client.Compositor.Requests );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CancelOrTouchDeviceLossEndsQuarantine( bool lost )
    {
        var time = new ManualTimeProvider( );
        using var client = Touchable( time );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (400, 300) } );
        StrokeStart( client, 1 );
        client.Frame( tool, new( ) { Near = false } );
        if ( lost )
        {
            client.Compositor.SeatCapabilities( PointerAndKeyboard );
            client.Roundtrip( );
            client.Compositor.SeatCapabilities( AllCapabilities );
            client.Roundtrip( );
            client.Roundtrip( );
        }
        else
        {
            client.Compositor.TouchCancel( );
            client.Roundtrip( );
        }

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        client.Events.Clear( );
        DrawFinger( client, 2 );

        Assert.Equal( 2, client.Events.OfType<PointerButton>( ).Count( ) );
    }

    [Fact]
    public void LosingTheSeatStartsThePenQuietWindow( )
    {
        var time = new ManualTimeProvider( );
        using var client = Touchable( time );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (400, 300) } );
        client.Compositor.RemoveGlobal( OriginalSeat );
        client.Roundtrip( );
        client.Roundtrip( );
        client.Compositor.AnnounceGlobal( new( ReplacementSeat, "wl_seat", 5 ) );
        client.Roundtrip( );
        client.Roundtrip( );
        EnableTouch( client );
        time.Advance( TimeSpan.FromMilliseconds( 999 ) );
        client.Events.Clear( );
        DrawFinger( client, 1 );
        Assert.Empty( client.Events );

        time.Advance( TimeSpan.FromMilliseconds( 1 ) );
        DrawFinger( client, 2 );
        Assert.Equal( 2, client.Events.OfType<PointerButton>( ).Count( ) );
    }

    [Fact]
    public void OverflowCancelsTheContactAndRequiresCompositorCancelForRecovery( )
    {
        using var client = Touchable( new ManualTimeProvider( ) );
        var scenario = Scenario.Start( );
        client.Input = input => scenario.App.Handle( input );
        const int fingers = 7;
        for ( var id = 0; id < fingers; id++ )
        {
            StrokeStart( client, id );
        }

        Assert.Empty( scenario.Scene.Shapes );
        Assert.Equal( 0, scenario.UndoCount );
        Assert.False( scenario.App.State.HasPreview );
        client.Events.Clear( );
        // Drain stored slots first, then add another overflow finger before the old overflow lifts.
        for ( var id = 0; id < fingers - 1; id++ )
        {
            client.Compositor.TouchUp( id );
        }

        DrawFinger( client, fingers );
        client.Compositor.TouchUp( fingers - 1 );
        client.Roundtrip( );
        Assert.Empty( client.Events );

        DrawFinger( client, fingers + 1 );
        Assert.Empty( client.Events );
        client.Compositor.TouchCancel( );
        client.Roundtrip( );
        DrawFinger( client, fingers + 2 );
        Assert.Single( scenario.Scene.Shapes );
    }

    [Fact]
    public void RejectedContactsOnAnotherMonitorNeverAskForToolbarPlacement( )
    {
        using var client = Touchable( new ManualTimeProvider( ) );
        using var other = new OverlaySurface( client.Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        client.Seat.UsePlaces( surface => surface == client.Surface.Surface ? default : new Vector2( OtherMonitorLogicalPx, 0 ), ( _, _ ) => true,
            ( _, _ ) => null );
        var tool = client.AddTree( );
        // The fake compositor targets the most recently created overlay surface, on the other monitor.
        client.Frame( tool, new( ) { Near = true, Position = (400, 300) } );
        Assert.NotNull( client.Seat.TakePressedElsewhere( ) );
        Assert.Empty( client.Events.OfType<StylusProximity>( ) );
        client.Events.Clear( );

        StrokeStart( client, 1 );
        DrawFinger( client, 2 );
        client.Compositor.TouchUp( 1 );
        client.Roundtrip( );

        Assert.Empty( client.Events );
        Assert.Null( client.Seat.TakePressedElsewhere( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RetiringTheSurfaceEndsQuarantine( bool replace )
    {
        var time = new ManualTimeProvider( );
        using var client = Touchable( time );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (400, 300) } );
        StrokeStart( client, 1 );
        client.Frame( tool, new( ) { Near = false } );
        using var other = new OverlaySurface( client.Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        if ( replace )
        {
            client.Seat.ReplaceSurface( other );
        }
        else
        {
            client.Seat.Activate( other );
        }

        // Register the replacement shell surface before TouchDown chooses its wire-event target.
        client.Roundtrip( );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        client.Events.Clear( );
        DrawFinger( client, 2 );

        Assert.Equal( 2, client.Events.OfType<PointerButton>( ).Count( ) );
    }

    [Fact]
    public void AnAcceptedSequenceStillAllowsANewFingerAfterItsOwnerLifts( )
    {
        using var client = Touchable( new ManualTimeProvider( ) );
        var scenario = Scenario.Start( );
        client.Input = input => scenario.App.Handle( input );
        StrokeStart( client, 1 );
        StrokeStart( client, 2 );
        client.Compositor.TouchUp( 1 );
        client.Roundtrip( );

        DrawFinger( client, 3 );
        Assert.Equal( 2, scenario.Scene.Shapes.Length );
        client.Events.Clear( );
        client.Compositor.TouchMotion( 2, 400, 300 );
        client.Compositor.TouchUp( 2 );
        client.Roundtrip( );
        Assert.Empty( client.Events );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ANewFingerChecksForPalmsWhenAnIgnoredFingerStillRemains( bool recentlyLeft )
    {
        var time = new ManualTimeProvider( );
        using var client = Touchable( time );
        var scenario = Scenario.Start( );
        client.Input = input => scenario.App.Handle( input );
        StrokeStart( client, 1 );
        StrokeStart( client, 2 );
        client.Compositor.TouchUp( 1 );
        client.Roundtrip( );
        Assert.Single( scenario.Scene.Shapes );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (400, 300) } );
        if ( recentlyLeft )
        {
            client.Frame( tool, new( ) { Near = false } );
            time.Advance( TimeSpan.FromMilliseconds( 999 ) );
        }

        client.Events.Clear( );
        DrawFinger( client, 3 );
        Assert.Empty( client.Events );
        Assert.Single( scenario.Scene.Shapes );
        if ( !recentlyLeft )
        {
            client.Frame( tool, new( ) { Near = false } );
        }

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        client.Events.Clear( );
        DrawFinger( client, 4 );
        client.Compositor.TouchUp( 2 );
        client.Roundtrip( );
        Assert.Empty( client.Events );

        DrawFinger( client, 5 );
        Assert.Equal( 2, scenario.Scene.Shapes.Length );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void APenQuarantinesFingersLeftAfterAnOwnerOrPageEdgeLift( bool pageEdge )
    {
        using var client = Touchable( new ManualTimeProvider( ), FingerDrawingMode.Always );
        var scenario = Scenario.Start( );
        client.Input = input => scenario.App.Handle( input );
        if ( pageEdge )
        {
            client.Seat.UsePlaces( _ => default( Vector2 ), ( _, _ ) => true, OtherPage.EdgeOn );
        }

        client.Compositor.TouchDown( 1, 100, 220 );
        client.Compositor.TouchDown( 2, 150, 220 );
        client.Compositor.TouchMotion( 1, pageEdge ? 400 : 200, 220 );
        if ( !pageEdge )
        {
            client.Compositor.TouchUp( 1 );
        }

        client.Roundtrip( );
        Assert.Single( scenario.Scene.Shapes );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 250), Down = true } );
        client.Frame( tool, new( ) { Position = (200, 250), Down = false, Near = false } );
        Assert.Equal( 2, scenario.Scene.Shapes.Length );
        client.Events.Clear( );
        DrawFinger( client, 3 );
        Assert.Empty( client.Events );
        client.Compositor.TouchUp( 2 );
        if ( pageEdge )
        {
            client.Compositor.TouchUp( 1 );
        }

        client.Roundtrip( );
        client.Seat.UsePlaces( _ => default( Vector2 ), ( _, _ ) => true, ( _, _ ) => null );
        DrawFinger( client, 4 );
        Assert.Equal( 3, scenario.Scene.Shapes.Length );
    }

    private static TabletClient Touchable( ManualTimeProvider time, FingerDrawingMode mode = FingerDrawingMode.UnlessPenNearby,
        bool nativeTablet = true )
    {
        var client = new TabletClient( enabled: nativeTablet, fingerDrawing: mode, time: time );
        EnableTouch( client );

        return client;
    }

    private static void EnableTouch( TabletClient client )
    {
        client.Compositor.SeatCapabilities( AllCapabilities );
        client.Roundtrip( );
        client.Roundtrip( );
    }

    private static void StrokeStart( TabletClient client, int id )
    {
        client.Compositor.TouchDown( id, 200, 220 );
        client.Compositor.TouchMotion( id, 300, 250 );
        client.Roundtrip( );
    }

    private static void DrawFinger( TabletClient client, int id )
    {
        StrokeStart( client, id );
        client.Compositor.TouchUp( id );
        client.Roundtrip( );
    }
}
