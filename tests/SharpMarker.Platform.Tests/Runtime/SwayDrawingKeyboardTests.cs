using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class SwayDrawingKeyboardTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PresenceHoldsTheClaimAcrossFirstUseDepartureAndReturn( bool across )
    {
        using var f = Create( across );
        Assert.Equal( "exclusive", LastMode( f ) );
        f.Server.Chord( 33 );
        f.Flush( );
        Assert.Equal( "exclusive", LastMode( f ) );

        f.Server.LeavePointer( "A", frame: false );
        f.Flush( );
        Assert.Equal( "on_demand", LastMode( f ) );
        var before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        Assert.Empty( Modes( f, before ) );

        f.Server.EnterPointer( 200, 150, "A" );
        f.Flush( );
        Assert.Equal( "exclusive", LastMode( f ) );
    }

    [Fact]
    public void CrossingHostsTransfersOnceWithoutAnOnDemandGapOrReclaim( )
    {
        using var f = Create( true );
        var before = f.Server.Requests.Count;
        f.Server.LeavePointer( "A", frame: false );
        f.Server.EnterPointer( 200, 150, "B" );
        f.Flush( );
        Assert.Empty( Modes( f, before ) );
        f.Clock.Advance( TimeSpan.FromMilliseconds( 500 ) );
        f.Flush( );
        Assert.Equal( ["exclusive", "none"], Modes( f, before ) );

        before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "A" );
        f.Server.EnterKeyboard( "B" );
        f.Flush( );
        Assert.Empty( Modes( f, before ) );
        f.Server.LeaveKeyboard( "B" );
        f.Flush( );
        Assert.Equal( ["none", "exclusive"], Modes( f, before ) );
    }

    [Theory]
    [InlineData( "dialog" )]
    [InlineData( "capture" )]
    [InlineData( "passthrough" )]
    [InlineData( "external-window" )]
    [InlineData( "hidden" )]
    public void DeliberateReleaseWinsOverPresenceAndReturn( string reason )
    {
        using var f = Create( false );
        switch ( reason )
        {
            case "dialog":
                f.Runtime.UnmapForDialog( );
                break;
            case "capture":
                Assert.True( f.Runtime.SuppressForCapture( new( 901 ), _ => { } ) );
                break;
            case "passthrough":
                f.Controller.Execute( CommandNames.ReturnToTransparent );
                f.Controller.PassthroughSupported = f.Runtime.SupportsPassthrough;
                f.Controller.Execute( CommandNames.TogglePassthrough );
                f.Runtime.RequestFrame( );
                break;
            case "external-window":
                f.Runtime.YieldKeyboardForWindow( );
                break;
            case "hidden":
                f.Server.Chord( 16, 29 );
                break;
        }

        f.Flush( );
        if ( reason == "hidden" )
        {
            Assert.True( f.Runtime.ExitRequested );
        }

        var before = f.Server.Requests.Count;
        f.Server.LeavePointer( "A" );
        f.Server.EnterPointer( 200, 150, "A" );
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        Assert.Empty( Modes( f, before ) );
    }

    [Theory]
    [InlineData( "touch" )]
    [InlineData( "pen" )]
    public void AdmittedContactAndProximityUseTheSamePresenceRule( string device )
    {
        using var f = Create( false );
        f.Server.LeavePointer( "A" );
        f.Flush( );
        Assert.Equal( "on_demand", LastMode( f ) );
        if ( device == "touch" )
        {
            f.Server.SeatCapabilities( 7 );
            f.Flush( );
            f.Server.TouchDown( 1, 200, 150, "A" );
        }
        else
        {
            f.Server.AddTabletTree( );
            f.Flush( );
            f.Server.TabletFrame( f.Server.TabletTree!, new( ) { Near = true, Position = (200, 150), OutputName = "A" } );
        }

        f.Flush( );
        Assert.Equal( "exclusive", LastMode( f ) );
        if ( device == "touch" )
        {
            f.Server.TouchUp( 1 );
        }
        else
        {
            f.Server.TabletFrame( f.Server.TabletTree!, new( ) { Near = false } );
        }

        f.Flush( );
        Assert.Equal( "on_demand", LastMode( f ) );
    }

    [Fact]
    public void ASecondLossWaitsForInteractionEvenWithPresence( )
    {
        using var f = Create( false );
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        f.Server.EnterKeyboard( "A" );
        f.Flush( );
        var before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        Assert.Empty( Modes( f, before ) );

        f.Server.EnterKeyboard( "A" );
        f.Server.Chord( 33 );
        f.Flush( );
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        Assert.Equal( ["none", "exclusive"], Modes( f, before ) );
    }

    [Fact]
    public void RemappingAfterPointerDepartureDoesNotRestoreAStaleExclusiveClaim( )
    {
        using var f = Create( false );
        f.Runtime.UnmapForDialog( );
        f.Server.LeavePointer( "A" );
        f.Flush( );
        var before = f.Server.Requests.Count;
        f.Runtime.RemapAfterDialog( );
        f.Flush( );
        Assert.DoesNotContain( "exclusive", CommittedModes( f, before ) );
        Assert.Equal( "on_demand", LastMode( f ) );
    }

    [Fact]
    public void APendingPassthroughReleaseDoesNotReclaimBeforeItsCommit( )
    {
        using var f = Create( false );
        f.Controller.Execute( CommandNames.ReturnToTransparent );
        f.Controller.PassthroughSupported = f.Runtime.SupportsPassthrough;
        f.Flush( );
        f.Controller.Execute( CommandNames.TogglePassthrough );
        var before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        Assert.Equal( ["none"], Modes( f, before ) );
    }

    private static string LastMode( RuntimeFixture f ) => Modes( f, 0 ).Last( );

    private static IEnumerable<string> CommittedModes( RuntimeFixture f, int before )
    {
        var pending = "";
        foreach ( var request in f.Server.Requests.Skip( before ) )
        {
            if ( request.StartsWith( "zwlr_layer_surface_v1.set_keyboard_interactivity ", StringComparison.Ordinal ) )
            {
                pending = request.Split( ' ' ).Last( );
            }

            if ( request == "wl_surface.commit" )
            {
                yield return pending;
            }
        }
    }

    private static string[] Modes( RuntimeFixture f, int before ) => f.Server.Requests
        .Skip( before )
        .Where( request => request.StartsWith( "zwlr_layer_surface_v1.set_keyboard_interactivity ", StringComparison.Ordinal ) )
        .Select( request => request.Split( ' ' ).Last( ) )
        .ToArray( );

    private static RuntimeFixture Create( bool across )
    {
        var f = new RuntimeFixture( outputs:
        [
            new( 105, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 106, "wl_output", 4, new( "B", 480, 300, 400, 0, 480, 300 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: across ? monitors =>
            new MonitorArrangement( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ) : null,
            tablet: true, swayKeyboard: true );
        f.Server.EnterKeyboard( "A" );
        f.Server.EnterPointer( 200, 150, "A" );
        f.Flush( );

        return f;
    }
}
