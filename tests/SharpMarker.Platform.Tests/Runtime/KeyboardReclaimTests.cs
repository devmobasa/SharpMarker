using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class KeyboardReclaimTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void UnexpectedConfirmedLossReclaimsOnceAndTheNextCommandReachesTheOverlay( bool across )
    {
        using var f = Create( across );
        Assert.Equal( across ? 2 : 1, f.Runtime.MonitorCount );
        f.Controller.Execute( CommandNames.EnterRectangleMode );
        var before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
        AssertReclaim( f, before, onDemand: true );

        f.Server.EnterKeyboard( "A" );
        f.Server.Chord( 33 ); // F selects Pen through the real keyboard/router path.
        f.Flush( );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ASecondLossWithinOneSecondStaysBlockedEvenAfterTimePasses( )
    {
        using var f = Create( false );
        Lose( f );
        f.Server.EnterKeyboard( );
        f.Flush( );
        var before = f.Server.Requests.Count;
        Lose( f );
        AssertNoReclaim( f, before );

        f.Clock.Advance( TimeSpan.FromSeconds( 5 ) );
        f.Server.EnterKeyboard( );
        Lose( f );
        AssertNoReclaim( f, before );
    }

    [Fact]
    public void FocusFlapsAlreadyQueuedWithTheReclaimDoNotLatchTheFightGuard( )
    {
        using var f = Create( false );
        f.Server.LeaveKeyboard( "A" );
        f.Server.EnterKeyboard( "A" );
        f.Server.LeaveKeyboard( "A" );
        f.Server.EnterKeyboard( "A" );
        f.Flush( );
        f.Clock.Advance( TimeSpan.FromSeconds( 1 ) );
        var before = f.Server.Requests.Count;
        Lose( f );
        AssertReclaim( f, before, onDemand: true );
    }

    [Theory]
    [InlineData( 999, false )]
    [InlineData( 1000, true )]
    public void TheOneSecondWindowUsesTheOwnerClock( int milliseconds, bool reclaims )
    {
        using var f = Create( false );
        Lose( f );
        f.Clock.Advance( TimeSpan.FromMilliseconds( milliseconds ) );
        f.Server.EnterKeyboard( );
        f.Flush( );
        var before = f.Server.Requests.Count;
        Lose( f );
        if ( reclaims )
        {
            AssertReclaim( f, before, onDemand: true );
        }
        else
        {
            AssertNoReclaim( f, before );
        }
    }

    [Theory]
    [InlineData( "pointer" )]
    [InlineData( "key" )]
    [InlineData( "touch" )]
    [InlineData( "pen" )]
    [InlineData( "pen-elsewhere" )]
    public void AnAdmittedPressResetsTheFightGuard( string device )
    {
        using var f = Create( device == "pen-elsewhere", pinned: true );
        Lose( f );
        f.Server.EnterKeyboard( "A" );
        Lose( f );
        f.Server.EnterKeyboard( "A" );
        f.Flush( );
        Press( f, device );
        f.Flush( );
        var before = f.Server.Requests.Count;
        Lose( f );
        AssertReclaim( f, before, onDemand: true );
    }

    [Fact]
    public void AnUnconfirmedOrDuplicateLeaveCannotTakeTheKeyboard( )
    {
        using var f = Create( false );
        Lose( f );
        var before = f.Server.Requests.Count;
        Lose( f );
        AssertNoReclaim( f, before );
    }

    [Theory]
    [InlineData( "dialog" )]
    [InlineData( "capture" )]
    [InlineData( "passthrough" )]
    [InlineData( "external-window" )]
    public void DeliberateForegroundReleaseNeverReclaims( string reason )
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
                Passthrough( f );
                break;
            case "external-window":
                f.Runtime.YieldKeyboardForWindow( );
                break;
        }

        f.Flush( );
        var before = f.Server.Requests.Count;
        Lose( f );
        AssertNoReclaim( f, before );
    }

    [Fact]
    public void AnExternalWindowsClaimStaysReleasedUntilAPressOnTheOverlay( )
    {
        using var f = Create( true );
        f.Runtime.YieldKeyboardForWindow( );
        f.Flush( );
        var before = f.Server.Requests.Count;
        f.Clock.Advance( TimeSpan.FromSeconds( 5 ) );
        f.Runtime.RequestFrame( );
        f.Flush( );
        Lose( f );
        AssertNoReclaim( f, before );
        f.Server.EnterPointer( 200, 120, outputName: "A" );
        f.Server.LeftButton( true );
        f.Flush( );
        Assert.Contains( "zwlr_layer_surface_v1.set_keyboard_interactivity exclusive", f.Server.Requests.Skip( before ) );
        f.Server.EnterKeyboard( "A" );
        f.Flush( );
        before = f.Server.Requests.Count;
        Lose( f );
        AssertReclaim( f, before );
    }

    [Fact]
    public void AClaimChangeResetsTheGuardWithoutWaiting( )
    {
        using var f = Create( false );
        Lose( f );
        f.Server.EnterKeyboard( );
        Lose( f );
        Passthrough( f );
        f.Controller.Execute( CommandNames.TogglePassthrough );
        f.Runtime.RequestFrame( );
        f.Flush( );
        f.Server.EnterKeyboard( );
        f.Flush( );
        var before = f.Server.Requests.Count;
        Lose( f );
        AssertReclaim( f, before );
    }

    [Fact]
    public void AReleaseIntentIsHonoredBeforeTheNextSurfaceCommit( )
    {
        using var f = Create( false );
        f.Controller.Execute( CommandNames.ReturnToTransparent );
        f.Controller.PassthroughSupported = f.Runtime.SupportsPassthrough;
        f.Flush( );
        f.Controller.Execute( CommandNames.TogglePassthrough );

        var before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );

        var requests = f.Server.Requests
            .Skip( before )
            .Where( request => request.StartsWith( "zwlr_layer_surface_v1.set_keyboard_interactivity", StringComparison.Ordinal ) )
            .ToArray( );

        Assert.Equal( ["zwlr_layer_surface_v1.set_keyboard_interactivity none"], requests );
        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void ATransferDoesNotReclaimThePreviousHostOrSpendTheNewHostsRecovery( )
    {
        using var f = Create( true );
        f.Runtime.FocusOutput( true );
        f.Flush( );
        var before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "A" );
        f.Server.EnterKeyboard( "B" );
        f.Flush( );
        AssertNoReclaim( f, before );
        before = f.Server.Requests.Count;
        f.Server.LeaveKeyboard( "B" );
        f.Flush( );
        AssertReclaim( f, before );
    }

    private static void Lose( RuntimeFixture f )
    {
        f.Server.LeaveKeyboard( "A" );
        f.Flush( );
    }

    private static void Passthrough( RuntimeFixture f )
    {
        f.Controller.Execute( CommandNames.ReturnToTransparent );
        f.Controller.PassthroughSupported = f.Runtime.SupportsPassthrough;
        f.Controller.Execute( CommandNames.TogglePassthrough );
        f.Runtime.RequestFrame( );
        f.Flush( );
    }

    private static void Press( RuntimeFixture f, string device )
    {
        switch ( device )
        {
            case "pointer":
                f.Server.EnterPointer( 200, 120 );
                f.Server.LeftButton( true );
                break;
            case "key":
                f.Server.Chord( 33 );
                break;
            case "touch":
                f.Server.SeatCapabilities( 7 );
                f.Flush( );
                f.Server.TouchDown( 1, 200, 120, "A" );
                break;
            case "pen":
            case "pen-elsewhere":
                f.Server.AddTabletTree( );
                f.Flush( );
                var output = device == "pen-elsewhere" ? "B" : "A";
                f.Server.TabletFrame( f.Server.TabletTree!, new( ) { Near = true, Position = (200, 120), Down = true, OutputName = output } );
                break;
        }
    }

    private static RuntimeFixture Create( bool across, bool pinned = false )
    {
        var fixture = new RuntimeFixture( outputs:
        [
            new( 105, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 106, "wl_output", 4, new( "B", 480, 300, 400, 0, 480, 300 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: across ? monitors => Arrange( monitors, pinned ) : null, tablet: true );
        fixture.Server.EnterKeyboard( "A" );
        fixture.Server.EnterPointer( 200, 150, "A" );
        fixture.Flush( );

        return fixture;
    }

    private static MonitorArrangement Arrange( System.Collections.Immutable.ImmutableArray<ConnectedMonitor> monitors, bool pinned ) =>
        new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ) { ToolbarRole = pinned ? "A" : null };

    private static void AssertNoReclaim( RuntimeFixture f, int before ) => Assert.DoesNotContain( f.Server.Requests.Skip( before ),
        request => request.StartsWith( "zwlr_layer_surface_v1.set_keyboard_interactivity", StringComparison.Ordinal ) );

    private static void AssertReclaim( RuntimeFixture f, int before, bool onDemand = false )
    {
        var requests = f.Server.Requests.Skip( before ).ToArray( );
        List<string> expected = ["zwlr_layer_surface_v1.set_keyboard_interactivity none", "zwlr_layer_surface_v1.set_keyboard_interactivity exclusive"];
        if ( onDemand )
        {
            expected.Add( "zwlr_layer_surface_v1.set_keyboard_interactivity on_demand" );
        }

        Assert.Equal( expected,
            requests.Where( request => request.StartsWith( "zwlr_layer_surface_v1.set_keyboard_interactivity", StringComparison.Ordinal ) ) );
        var release = Array.IndexOf( requests, "zwlr_layer_surface_v1.set_keyboard_interactivity none" );
        var claim = Array.IndexOf( requests, "zwlr_layer_surface_v1.set_keyboard_interactivity exclusive" );
        Assert.Contains( "wl_surface.commit", requests[(release + 1)..claim] );
        Assert.Contains( "wl_surface.commit", requests[(claim + 1)..] );
        Assert.Null( f.Server.Failure );
    }
}
