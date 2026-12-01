using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// The eyedropper's direct read hides the pointer first: a compositor that draws a software cursor, as Hyprland does on NVIDIA, puts it
/// in its captures, and every pick read the crosshair's centre. The read waits for the compositor to draw a frame without the pointer.
/// </summary>
[Collection( "Native environment" )]
public sealed class PointerFreeReadTests
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds( 2 );

    [Fact]
    public void TheReadStartsOnceAFrameWithoutThePointerIsDrawnAndGivesTheShapeBack( )
    {
        using var fixture = Crosshair( );
        var results = new List<DesktopCaptureResult>( );

        Assert.True( fixture.Runtime.CaptureDesktopWithoutPointer( Budget, results.Add ) );
        Assert.False( fixture.Runtime.CaptureDesktopWithoutPointer( Budget, results.Add ) );
        fixture.Pump( );

        using var frame = Assert.IsType<DesktopFrame>( Assert.Single( results )
            .Frame );

        var requests = fixture.Server.Requests.ToList( );
        var hidden = requests.IndexOf( "wl_pointer.set_cursor null" );
        var committed = requests.FindIndex( Math.Max( 0, hidden ), request => request == "wl_surface.commit" );
        var capture = requests.IndexOf( "ext.capture" );
        var shape = requests.FindLastIndex( request => request.Contains( "set_shape", StringComparison.Ordinal ) );
        Assert.InRange( hidden, 0, committed - 1 );
        Assert.InRange( capture, committed + 1, shape - 1 );
        Assert.EndsWith( " shape=8", requests[shape], StringComparison.Ordinal ); // the crosshair again
        Assert.Single( requests, "wl_pointer.set_cursor null" );
    }

    /// <summary>A compositor that does not draw, and so never answers the frame, holds the read up only until a short deadline.</summary>
    [Fact]
    public void AFrameThatNeverComesHoldsTheReadOnlyUntilItsDeadline( )
    {
        using var fixture = Crosshair( );
        fixture.Server.SendFrameCallbacks = false;
        var results = new List<DesktopCaptureResult>( );

        Assert.True( fixture.Runtime.CaptureDesktopWithoutPointer( Budget, results.Add ) );
        fixture.Pump( );
        Assert.Empty( results );
        Assert.DoesNotContain( "ext.capture", fixture.Server.Requests );

        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 200 ) );
        fixture.Pump( );

        using var frame = Assert.IsType<DesktopFrame>( Assert.Single( results )
            .Frame );
    }

    /// <summary>Escape while the read waits for its frame ends it as a cancelled capture ends, and the pointer comes back.</summary>
    [Fact]
    public void CancellingAWaitingReadEndsItAndGivesThePointerBack( )
    {
        using var fixture = Crosshair( );
        fixture.Server.SendFrameCallbacks = false;
        var results = new List<DesktopCaptureResult>( );
        Assert.True( fixture.Runtime.CaptureDesktopWithoutPointer( Budget, results.Add ) );
        fixture.Pump( );

        fixture.Runtime.CancelDesktopCapture( );
        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 200 ) );
        fixture.Pump( );

        var result = Assert.Single( results );
        Assert.Equal( (null, true), (result.Frame, result.Ended) );
        var requests = fixture.Server.Requests.ToList( );
        Assert.DoesNotContain( "ext.capture", requests );
        var shape = requests.FindLastIndex( request => request.Contains( "set_shape", StringComparison.Ordinal ) );
        Assert.True( shape > requests.IndexOf( "wl_pointer.set_cursor null" ) );
    }

    /// <summary>
    /// With frame callbacks off, the callback of an earlier read's frame that comes after the next read's commit does not start that read:
    /// the compositor may not have drawn its frame without the pointer yet. The read once started on any callback after its commit.
    /// </summary>
    [Fact]
    public void AnOlderFramesCallbackDoesNotStartTheRead( )
    {
        using var fixture = Crosshair( callbacks: false );
        fixture.Server.SendFrameCallbacks = false;
        var results = new List<DesktopCaptureResult>( );
        Assert.True( fixture.Runtime.CaptureDesktopWithoutPointer( Budget, results.Add ) );
        fixture.Pump( );
        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 200 ) );
        fixture.Pump( );
        Assert.True( fixture.Runtime.CaptureDesktopWithoutPointer( Budget, results.Add ) );
        fixture.Pump( );

        fixture.Server.AnswerOldestFrameCallback( );
        fixture.Flush( );
        fixture.Flush( );
        var startedAfterOlder = Captures( fixture );
        fixture.Server.AnswerOldestFrameCallback( );
        fixture.Flush( );
        fixture.Flush( );

        Assert.Equal( 1, startedAfterOlder );
        Assert.Equal( 2, Captures( fixture ) );
        Assert.Equal( 2, results.Count );
        using var first = Assert.IsType<DesktopFrame>( results[0].Frame );
        using var second = Assert.IsType<DesktopFrame>( results[1].Frame );
    }

    /// <summary>
    /// How many direct reads have started: each opens a capture session at once, before the compositor's answer lets it capture. The second
    /// roundtrip of each step makes sure a session asked for while the first was pumped has reached the compositor.
    /// </summary>
    private static int Captures( RuntimeFixture fixture ) => fixture.Server.Requests.Count( request => request == "ext.create_session" );

    /// <summary>An overlay with the crosshair over it and ext capture, as while the eyedropper picks.</summary>
    private static RuntimeFixture Crosshair( bool callbacks = true )
    {
        var fixture = new RuntimeFixture( cursorShapes: true, capture: ["ext"], callbacks: callbacks );
        fixture.Server.EnterPointer( 40, 40 );
        fixture.Pump( );
        fixture.Runtime.SetCursor( "crosshair" );
        fixture.Pump( );

        return fixture;
    }
}
