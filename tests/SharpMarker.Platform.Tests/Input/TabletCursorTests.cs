namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TabletCursorTests
{
    [Fact]
    public void ASeatWithoutCursorShapesHidesThePointerAndGivesItsPictureBack( )
    {
        using var client = new TabletClient( enabled: false, cursorShapes: false );
        client.Seat.HideCursor( true );
        client.Compositor.EnterPointer( 100, 220 );
        client.Roundtrip( );
        Assert.DoesNotContain( "wl_pointer.set_cursor surface", client.Compositor.Requests );

        client.Seat.HideCursor( false );
        client.Roundtrip( );

        var cursors = client.Compositor.Requests.Where( request => request.StartsWith( "wl_pointer.set_cursor", StringComparison.Ordinal ) );
        Assert.Equal( ["wl_pointer.set_cursor null", "wl_pointer.set_cursor surface"], cursors );
    }

    [Fact]
    public void ASeatWithoutCursorShapesNeverHidesAPenItCannotRestore( )
    {
        using var client = new TabletClient( cursorShapes: false );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 220), Serial = 93 } );
        client.Seat.HideCursor( true );
        client.Roundtrip( );

        Assert.DoesNotContain( client.Compositor.Requests, request => request.StartsWith( "zwp_tablet_tool_v2.set_cursor", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ShowingTheCursorAgainUsesTheLatestProximitySerialWithoutAnotherEnter( bool tabletOnly )
    {
        using var client = new TabletClient( tabletOnly: tabletOnly );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 220), Serial = 93 } );
        client.Seat.SetCursor( "crosshair" );
        client.Seat.HideCursor( true );
        client.Seat.HideCursor( false );
        client.Roundtrip( );
        var crosshair = client.Compositor.Requests
            .Count( request => request.StartsWith( "tablet_cursor.set_shape serial=93 shape=8", StringComparison.Ordinal ) );

        Assert.Equal( 2, crosshair );
        Assert.Contains( "zwp_tablet_tool_v2.set_cursor serial=93 surface=0", client.Compositor.Requests );
        Assert.Single( client.Events.OfType<StylusProximity>( ) );
        client.Frame( tool, new( ) { Near = false } );
        client.Frame( tool, new( ) { Near = true, Position = (100, 220), Serial = 94 } );
        client.Roundtrip( );
        Assert.Contains( client.Compositor.Requests, request => request.StartsWith( "tablet_cursor.set_shape serial=94 shape=8", StringComparison.Ordinal ) );
        Assert.Null( client.Compositor.Failure );
    }

    [Fact]
    public void AToolArrivingWhileHiddenStartsHiddenOnATabletOnlySeat( )
    {
        using var client = new TabletClient( tabletOnly: true );
        client.Seat.SetCursor( "crosshair" );
        client.Seat.HideCursor( true );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 220), Serial = 101 } );
        client.Roundtrip( );
        Assert.DoesNotContain( client.Compositor.Requests, request => request.StartsWith( "tablet_cursor.set_shape", StringComparison.Ordinal ) );
        Assert.Contains( "zwp_tablet_tool_v2.set_cursor serial=101 surface=0", client.Compositor.Requests );
        client.Seat.HideCursor( false );
        client.Roundtrip( );
        Assert.Contains( client.Compositor.Requests, request => request.StartsWith( "tablet_cursor.set_shape serial=101 shape=8", StringComparison.Ordinal ) );
        Assert.Single( client.Events.OfType<StylusProximity>( ) );
    }

    [Fact]
    public void RemovalDuringContactCancelsAndDestroysTheCursorBeforeTheTool( )
    {
        using var client = new TabletClient( );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 220), Down = true } );
        client.Compositor.RemoveTabletTree( tool );
        client.Roundtrip( );
        client.Roundtrip( );
        Assert.Single( client.Events.OfType<PointerCanceled>( ) );
        Assert.False( client.Events.OfType<StylusProximity>( ).Last( ).Near );
        Assert.Contains( "tablet_cursor.destroy", client.Compositor.Requests );
        Assert.Equal( client.Compositor.TabletObjectsCreated, client.Compositor.TabletObjectsDestroyed );
        Assert.Null( client.Compositor.Failure );
    }

    [Fact]
    public void ToolsWithoutAPressureCapabilityProduceOrdinaryPointerEvents( )
    {
        using var client = new TabletClient( );
        var tool = client.AddTree( pressure: false );
        client.Frame( tool, new( ) { Near = true, Position = (100, 220), Pressure = 65535, Down = true } );
        Assert.All( client.Events.OfType<PointerMoved>( ), input => Assert.Null( input.Pressure ) );
        Assert.Null( Assert.Single( client.Events.OfType<PointerButton>( ) ).Pressure );
    }
}
