using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class KeyboardReclaimPointerTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void LeavingForAnotherClientRespectsItsKeyboardEvenBeforeThePointerFrame( bool across )
    {
        using var f = Create( across );
        f.Server.Chord( 33 );
        f.Flush( );
        var before = f.Server.Requests.Count;
        f.Server.LeavePointer( "A", frame: false );
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );

        Assert.DoesNotContain( f.Server.Requests.Skip( before ), IsKeyboardRequest );
        Assert.Null( f.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AnOnDemandClaimRecoversWithThePointerPresentAndReturnsToOnDemand( bool across )
    {
        using var f = Create( across );
        f.Server.Chord( 33 );
        f.Flush( );
        Assert.Contains( "zwlr_layer_surface_v1.set_keyboard_interactivity on_demand", f.Server.Requests );

        var before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        var requests = f.Server.Requests
            .Skip( before )
            .Where( IsKeyboardRequest )
            .ToArray( );

        Assert.Equal( ["zwlr_layer_surface_v1.set_keyboard_interactivity none",
            "zwlr_layer_surface_v1.set_keyboard_interactivity exclusive", "zwlr_layer_surface_v1.set_keyboard_interactivity on_demand"], requests );
        Assert.Null( f.Server.Failure );
    }

    [Theory]
    [InlineData( "touch", true )]
    [InlineData( "touch", false )]
    [InlineData( "pen", true )]
    [InlineData( "pen", false )]
    public void TouchContactOrPenProximityQualifiesOnlyUntilItEnds( string device, bool present )
    {
        using var f = Create( false );
        f.Server.LeavePointer( "A" );
        f.Flush( );
        if ( device == "touch" )
        {
            f.Server.SeatCapabilities( 7 );
            f.Flush( );
            f.Server.TouchDown( 1, 200, 150, "A" );
            f.Flush( );
            if ( !present )
            {
                f.Server.TouchUp( 1 );
            }
        }
        else
        {
            f.Server.AddTabletTree( );
            f.Flush( );
            f.Server.TabletFrame( f.Server.TabletTree!, new( ) { Near = true, Position = (200, 150), OutputName = "A" } );
            f.Flush( );
            if ( !present )
            {
                f.Server.TabletFrame( f.Server.TabletTree!, new( ) { Near = false } );
            }
        }

        f.Flush( );
        var before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        Assert.Equal( present, f.Server.Requests.Skip( before ).Any( IsKeyboardRequest ) );
        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void ALeaveQueuedWithOurFirstUseTransitionToOnDemandDoesNotReclaim( )
    {
        using var f = Create( false );
        f.Runtime.UnmapForDialog( );
        f.Runtime.RemapAfterDialog( );
        f.Server.EnterKeyboard( "A" );
        f.Server.EnterPointer( 200, 150, "A" );
        f.Flush( );

        var before = f.Server.Requests.Count;
        f.Server.Chord( 33 );
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        var requests = f.Server.Requests
            .Skip( before )
            .Where( IsKeyboardRequest )
            .ToArray( );

        Assert.Equal( ["zwlr_layer_surface_v1.set_keyboard_interactivity on_demand"], requests );
        Assert.Null( f.Server.Failure );
    }

    private static bool IsKeyboardRequest( string request ) =>
        request.StartsWith( "zwlr_layer_surface_v1.set_keyboard_interactivity", StringComparison.Ordinal );

    private static RuntimeFixture Create( bool across )
    {
        var fixture = new RuntimeFixture( outputs:
        [
            new( 105, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 106, "wl_output", 4, new( "B", 480, 300, 400, 0, 480, 300 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: across ? monitors =>
            new MonitorArrangement( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ) : null, tablet: true );
        fixture.Server.EnterKeyboard( "A" );
        fixture.Server.EnterPointer( 200, 150, "A" );
        fixture.Flush( );

        return fixture;
    }
}
