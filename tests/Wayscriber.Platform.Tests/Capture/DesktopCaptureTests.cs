using global::Wayland;
using Wayscriber.Platform.Wayland;
using Wayscriber.TestSupport;

namespace Wayscriber.Platform.Tests;

/// <summary>
/// Direct capture on the overlay's own connection, against scripted capture protocols. These prove the request and event sequences,
/// the fallback order, deadlines and storage reuse; the fake never writes pixels, which the owned compositor proofs check.
/// </summary>
[Collection( "Native environment" )]
public sealed class DesktopCaptureTests
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds( 2 );

    private const uint Rgb565 = 0x36314752;

    private const uint Xrgb2101010 = 0x30335258;

    private const uint Argb2101010 = 0x30335241;

    private const uint Xbgr2101010 = 0x30334258;

    private const uint Abgr2101010 = 0x30334241;

    [Fact]
    public void ExtComesFirstWithAFreshSessionAndGivesAVerifiedFrame( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext", "wlr"] );
        Assert.Equal( ["ext", "wlr"], fixture.Runtime.DesktopCaptureBackends );

        var result = Capture( fixture );

        using var frame = Assert.IsType<DesktopFrame>( result.Frame );
        Assert.Equal( ("ext", true, 400, 240), (frame.Backend, frame.Verified, frame.Width, frame.Height) );
        Assert.Equal( new Wayscriber.Domain.CaptureGeometry( "TEST", 0, 0, 400, 240, 400,
            240 ), frame.Output );

        var requests = fixture.Server.Requests;
        Assert.True( Order( requests, "ext.create_source", "ext.create_session", "ext.attach_buffer", "ext.capture", "ext_image_copy_capture_frame_v1.destroy",
            "ext_image_copy_capture_session_v1.destroy", "ext_image_capture_source_v1.destroy" ) );

        Assert.DoesNotContain( requests, request => request.StartsWith( "wlr.", StringComparison.Ordinal ) );
    }

    [Fact]
    public void AFailedExtFrameFallsBackToWlrWithoutTheCursor( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext", "wlr"] );
        fixture.Server.Ext = new( FakeCaptureOutcome.Failed );

        using var frame = Assert.IsType<DesktopFrame>( Capture( fixture )
            .Frame );

        Assert.Equal( ("wlr", true), (frame.Backend, frame.Verified) );
        Assert.True( Order( fixture.Server.Requests, "ext.capture", "ext_image_copy_capture_frame_v1.destroy", "wlr.capture_output overlay_cursor=0",
            "wlr.copy", "zwlr_screencopy_frame_v1.destroy" ) );
    }

    /// <summary>Each backend gets an equal share of the time left, so a stalled ext frame still leaves wlr its turn.</summary>
    [Fact]
    public void AStalledExtFrameLeavesTheRestOfTheBudgetToWlr( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext", "wlr"] );
        fixture.Server.Ext = new( FakeCaptureOutcome.Withheld );
        var results = new List<DesktopCaptureResult>( );
        Assert.True( fixture.Runtime.CaptureDesktop( Budget, results.Add ) );
        fixture.Pump( );
        Assert.Empty( results );

        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 999 ) );
        fixture.Pump( );
        Assert.Empty( results );
        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 1 ) );
        fixture.Pump( );

        using var frame = Assert.IsType<DesktopFrame>( Assert.Single( results )
            .Frame );

        Assert.Equal( "wlr", frame.Backend );
        Assert.Contains( "ext_image_copy_capture_frame_v1.destroy", fixture.Server.Requests );
        fixture.Server.ReleaseCaptures( true );
        fixture.Flush( );
        Assert.Single( results );
    }

    /// <summary>A frame the compositor failed because its constraints changed is retried once, in new storage.</summary>
    [Fact]
    public void ChangedConstraintsAreRetriedOnceInNewStorage( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext"] );
        fixture.Server.Ext = new( FakeCaptureOutcome.Renegotiate );
        var pools = Pools( fixture );

        using var frame = Assert.IsType<DesktopFrame>( Capture( fixture )
            .Frame );

        Assert.Equal( "ext", frame.Backend );
        Assert.Equal( 2, fixture.Server.Requests.Count( request => request == "ext.capture" ) );
        Assert.Equal( pools + 2, Pools( fixture ) );
    }

    /// <summary>A change to the output ends its capture at once; the frame the compositor still sends is not used.</summary>
    [Fact]
    public void AnOutputThatChangesDuringTheCaptureIsRefused( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext"] );
        fixture.Server.Ext = new( FakeCaptureOutcome.Withheld );
        var results = new List<DesktopCaptureResult>( );
        Assert.True( fixture.Runtime.CaptureDesktop( Budget, results.Add ) );
        fixture.Pump( );

        fixture.Server.OutputScale( "TEST", 1, commit: true );
        fixture.Flush( );
        var result = Assert.Single( results );
        Assert.Null( result.Frame );
        Assert.Equal( "The output changed during the capture", result.Failure?.Format( UiText.English ) );
        Assert.Contains( "ext_image_copy_capture_frame_v1.destroy", fixture.Server.Requests );

        fixture.Server.ReleaseCaptures( true );
        fixture.Flush( );
        Assert.Single( results );
    }

    /// <summary>Storage a frame still leases is never reused; once returned, the next capture of the same shape reuses it.</summary>
    [Fact]
    public void StorageIsReusedOnlyAfterItsFrameIsReturned( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext"] );
        var pools = Pools( fixture );
        var first = Capture( fixture ).Frame!;

        var second = Capture( fixture ).Frame!;

        Assert.Equal( pools + 2, Pools( fixture ) );

        first.Dispose( );
        second.Dispose( );
        Capture( fixture )
            .Frame!.Dispose( );

        Assert.Equal( pools + 2, Pools( fixture ) );
    }

    /// <summary>Storage whose capture timed out may still be written by the compositor, so it is retired, never reused.</summary>
    [Fact]
    public void StorageOfATimedOutCaptureIsNeverReused( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext"] );
        fixture.Server.Ext = new( FakeCaptureOutcome.Withheld );
        var results = new List<DesktopCaptureResult>( );
        Assert.True( fixture.Runtime.CaptureDesktop( Budget, results.Add ) );
        fixture.Pump( );
        fixture.Clock.Advance( Budget );
        fixture.Pump( );
        Assert.Contains( "timed out", Assert.Single( results )
            .Failure?.Format( UiText.English ) );

        var pools = Pools( fixture );

        fixture.Server.Ext = new( );
        Capture( fixture )
            .Frame!.Dispose( );

        Assert.Equal( pools + 1, Pools( fixture ) );
    }

    [Fact]
    public void FormatsItCannotReadMoveOnToTheNextBackend( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext", "wlr"] );
        fixture.Server.Ext = new( Formats: [Rgb565] );

        var result = Capture( fixture );

        Assert.Equal( "wlr", Assert.IsType<DesktopFrame>( result.Frame )
            .Backend );

        result.Frame!.Dispose( );
    }

    /// <summary>A monitor that offers only formats with ten bits a colour is captured directly, by either protocol.</summary>
    [Theory]
    [InlineData( "ext", Xrgb2101010 )]
    [InlineData( "ext", Argb2101010 )]
    [InlineData( "ext", Xbgr2101010 )]
    [InlineData( "ext", Abgr2101010 )]
    [InlineData( "wlr", Xrgb2101010 )]
    [InlineData( "wlr", Xbgr2101010 )]
    public void AMonitorWithOnlyTenBitFormatsIsCapturedDirectly( string backend, uint format )
    {
        using var fixture = new RuntimeFixture( capture: [backend] );
        fixture.Server.Ext = new( Formats: [format] );
        fixture.Server.Wlr = new( Formats: [format] );

        using var frame = Assert.IsType<DesktopFrame>( Capture( fixture )
            .Frame );

        Assert.Equal( (backend, true), (frame.Backend, frame.Verified) );
    }

    /// <summary>Eight bits a colour need no conversion, so they are taken wherever they are offered, also last.</summary>
    [Theory]
    [InlineData( "Xrgb8888" )]
    [InlineData( "Argb8888" )]
    [InlineData( "Xbgr8888" )]
    [InlineData( "Abgr8888" )]
    public void AnEightBitFormatIsPreferredToEveryTenBitOne( string format )
    {
        var eightBit = Enum.Parse<WlShm.FormatEnum>( format );
        WlShm.FormatEnum[] tenBit =
        [
            WlShm.FormatEnum.Xrgb2101010, WlShm.FormatEnum.Argb2101010, WlShm.FormatEnum.Xbgr2101010, WlShm.FormatEnum.Abgr2101010
        ];

        Assert.Equal( eightBit, DesktopCapture.Choose( [.. tenBit, eightBit] ) );
        Assert.All( tenBit, only => Assert.Equal( only, DesktopCapture.Choose( [only] ) ) );
    }

    [Fact]
    public void WithoutAnyBackendNothingIsCaptured( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext"] );
        fixture.Server.Ext = new( FakeCaptureOutcome.Stopped );

        var result = Capture( fixture );

        Assert.Null( result.Frame );
        Assert.Equal( "Desktop capture failed (ext: the session stopped)", result.Failure?.Format( UiText.English ) );
    }

    [Theory]
    [InlineData( "wlr" )]
    [InlineData( "portal" )]
    public void ACaptureCanBeForcedToOneBackendOrNone( string forced )
    {
        using var fixture = new RuntimeFixture( capture: ["ext", "wlr"], captureBackend: forced );

        var result = Capture( fixture );

        if ( forced == "portal" )
        {
            Assert.Equal( ("Direct capture is turned off", true), (result.Failure?.Format( UiText.English ), result.Frame is null) );

            return;
        }

        using var frame = Assert.IsType<DesktopFrame>( result.Frame );
        Assert.Equal( "wlr", frame.Backend );
        Assert.DoesNotContain( "ext.create_session", fixture.Server.Requests );
    }

    /// <summary>Before version 3 a wlr frame describes one shm buffer and no buffer_done follows, so the copy starts on that buffer.</summary>
    [Theory]
    [InlineData( 1u )]
    [InlineData( 2u )]
    public void AnOlderWlrCopiesOnItsOneBuffer( uint version )
    {
        using var fixture = new RuntimeFixture( capture: ["wlr"], screencopyVersion: version );

        using var frame = Assert.IsType<DesktopFrame>( Capture( fixture )
            .Frame );

        Assert.Equal( ("wlr", true), (frame.Backend, frame.Verified) );
        Assert.True( Order( fixture.Server.Requests, "wlr.capture_output overlay_cursor=0", "wlr.copy", "zwlr_screencopy_frame_v1.destroy" ) );
    }

    /// <summary>
    /// A removed output's proxy is released: its capture ends with the removal, and no later backend is started on that output, even once
    /// the stalled attempt's time runs out.
    /// </summary>
    [Fact]
    public void ARemovedOutputEndsItsCaptureBeforeAnotherBackendUsesIt( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext", "wlr"] );
        fixture.Server.AnnounceGlobal( new FakeGlobal( 120, "wl_output", 4, new FakeOutput( "SECOND", 400, 240, 400, 0, 400,
            240 ) ) );

        fixture.Flush( );
        fixture.Server.Ext = new( FakeCaptureOutcome.Withheld );
        var results = new List<DesktopCaptureResult>( );
        Assert.True( fixture.Runtime.CaptureDesktop( Budget, results.Add, "SECOND" ) );
        fixture.Pump( );
        Assert.Empty( results );

        fixture.Server.RemoveGlobal( 120 );
        fixture.Flush( );
        Assert.Equal( "The output changed during the capture", Assert.Single( results )
            .Failure?.Format( UiText.English ) );

        fixture.Clock.Advance( Budget );
        fixture.Pump( );

        Assert.Single( results );
        Assert.DoesNotContain( fixture.Server.Requests, request => request.StartsWith( "wlr.", StringComparison.Ordinal ) );
        Assert.Null( fixture.Server.Failure );
    }

    /// <summary>
    /// Region selection unmaps the overlay, and a compositor may then report it leaving its output; the read after the selection still
    /// captures that output.
    /// </summary>
    [Fact]
    public void TheOverlaysOutputStaysItsCaptureTargetWhileADialogUnmapsIt( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext"] );
        fixture.Server.EnterOutput( "TEST" );
        fixture.Flush( );
        fixture.Runtime.UnmapForDialog( );
        fixture.Server.LeaveOutput( "TEST" );
        fixture.Flush( );

        var result = Capture( fixture );

        using var frame = Assert.IsType<DesktopFrame>( result.Frame );
        Assert.Equal( "TEST", frame.Output.Name );
    }

    [Fact]
    public void OneCaptureRunsAtATimeAndCancelingEndsIt( )
    {
        using var fixture = new RuntimeFixture( capture: ["ext"] );
        fixture.Server.Ext = new( FakeCaptureOutcome.Withheld );
        var results = new List<DesktopCaptureResult>( );
        Assert.True( fixture.Runtime.CaptureDesktop( Budget, results.Add ) );
        fixture.Pump( );

        Assert.False( fixture.Runtime.CaptureDesktop( Budget, results.Add ) );
        fixture.Runtime.CancelDesktopCapture( );

        Assert.Equal( "Capture canceled", Assert.Single( results )
            .Failure?.Format( UiText.English ) );

        fixture.Pump( );
        Assert.Contains( "ext_image_copy_capture_frame_v1.destroy", fixture.Server.Requests );
    }

    [Fact]
    public void PrematureReadyWithoutStorageFailsCleanlyAndDoesNotWedgeCapture( )
    {
        using var fixture = new RuntimeFixture( capture: ["wlr"] );
        fixture.Server.Wlr = new( FakeCaptureOutcome.PrematureReady );

        var failed = Capture( fixture );

        Assert.Null( failed.Frame );
        Assert.Equal( "Desktop capture failed (wlr: the frame failed)", failed.Failure?.Format( UiText.English ) );

        fixture.Server.Wlr = new( );
        using var recovered = Assert.IsType<DesktopFrame>( Capture( fixture )
            .Frame );

        Assert.Equal( ("wlr", true), (recovered.Backend, recovered.Verified) );
    }

    private static DesktopCaptureResult Capture( RuntimeFixture fixture )
    {
        var results = new List<DesktopCaptureResult>( );
        Assert.True( fixture.Runtime.CaptureDesktop( Budget, results.Add ) );
        fixture.Pump( );

        return Assert.Single( results );
    }

    private static int Pools( RuntimeFixture fixture ) => fixture.Server.Requests.Count( request => request == "wl_shm.create_pool" );

    /// <summary>Whether the requests contain these in this order, with anything between.</summary>
    private static bool Order( IReadOnlyList<string> requests, params string[] expected )
    {
        var next = 0;
        foreach ( var request in requests )
        {
            if ( next < expected.Length && request == expected[next] )
            {
                next++;
            }
        }

        return next == expected.Length;
    }
}
