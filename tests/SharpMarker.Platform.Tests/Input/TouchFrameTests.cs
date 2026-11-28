using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TouchFrameTests
{
    [Fact]
    public void TwoDownsInOneProtocolFrameKeepTheirOrderAndBothSurfaces( )
    {
        using var client = new TouchFrameClient( );
        client.Server.TouchDown( 1, 100, 120, "A", frame: false );
        client.Server.TouchDown( 2, 50, 60, "B", frame: false );
        client.Server.TouchFrame( );
        client.Roundtrip( );
        var frames = client.Events.OfType<TouchFrame>( ).ToArray( );
        var changes = frames.SelectMany( frame => frame.Changes ).ToArray( );

        Assert.Equal( [1, 2], changes.Select( sample => sample.ContactId ) );
        Assert.All( changes, sample => Assert.Equal( TouchPhase.Down, sample.Phase ) );
        Assert.NotEqual( changes[0].OriginSurface, changes[1].OriginSurface );
        Assert.Equal( new Point2( 450, 60 ), changes[1].Position );
        Assert.Single( frames, frame => frame.IsBoundary );
        Assert.All( frames, frame => Assert.Equal( frames[0].Sequence, frame.Sequence ) );
        Assert.Equal( 0, client.PlacementRequests );
        Assert.Null( client.Seat.TakePressedElsewhere( ) );
        Assert.DoesNotContain( client.Events, input => input is PointerMoved or PointerButton );
    }

    [Fact]
    public void UpThenReusedIdAndDownUpWithinOneFrameAreAllDeliveredImmediately( )
    {
        using var client = new TouchFrameClient( );
        client.Server.TouchDown( 7, 100, 120, "A", frame: false );
        client.Server.TouchUp( 7, frame: false );
        client.Server.TouchDown( 7, 200, 180, "A", frame: false );
        client.Roundtrip( );
        var frames = client.Events.OfType<TouchFrame>( ).ToArray( );

        Assert.Equal( [TouchPhase.Down, TouchPhase.Up, TouchPhase.Down], frames.SelectMany( frame => frame.Changes ).Select( sample => sample.Phase ) );
        Assert.Equal( frames[0].Sequence, frames[1].Sequence );
        Assert.True( frames[2].Sequence > frames[1].Sequence );
        Assert.DoesNotContain( frames, frame => frame.IsBoundary );
        client.Server.TouchUp( 7, frame: false );
        client.Server.TouchFrame( );
        client.Roundtrip( );
        Assert.Single( client.Events.OfType<TouchFrame>( ), frame => frame.IsBoundary );
    }

    [Fact]
    public void CancelNeedsNoFrameAndDropsPendingMotionAndOldLifts( )
    {
        using var client = new TouchFrameClient( );
        client.Server.TouchDown( 1, 100, 120, "A" );
        client.Roundtrip( );
        client.Events.Clear( );
        client.Server.TouchMotion( 1, 150, 160, frame: false );
        client.Server.TouchCancel( );
        client.Roundtrip( );

        var canceled = Assert.IsType<TouchCanceled>( Assert.Single( client.Events ) );
        Assert.Equal( TouchCancelReason.Compositor, canceled.Reason );
        Assert.False( canceled.PointerRemains );
        client.Events.Clear( );
        client.Server.TouchUp( 1 );
        client.Roundtrip( );
        Assert.Empty( client.Events );
    }

    [Fact]
    public void MotionCoalescesEveryFingerAndRetainsItsGreatestExcursionAndOwnedBuffer( )
    {
        using var client = new TouchFrameClient( );
        client.Server.TouchDown( 1, 100, 120, "A" );
        client.Server.TouchDown( 2, 200, 120, "A" );
        client.Roundtrip( );
        client.Events.Clear( );
        client.Server.TouchMotion( 2, 220, 120, frame: false );
        client.Server.TouchMotion( 1, 150, 120, frame: false );
        client.Server.TouchMotion( 1, 101, 120, frame: false );
        client.Server.TouchFrame( );
        client.Roundtrip( );
        var frame = Assert.IsType<TouchFrame>( Assert.Single( client.Events ) );

        Assert.Equal( [2, 1], frame.Changes.Select( sample => sample.ContactId ) );
        Assert.Equal( [20f, 50f], frame.Changes.Select( sample => sample.GreatestExcursion ) );
        Assert.Equal( new Point2( 101, 120 ), frame.Changes[1].Position );
        client.Server.TouchMotion( 1, 102, 120 );
        client.Roundtrip( );
        Assert.Equal( new Point2( 101, 120 ), frame.Changes[1].Position );
    }

    [Fact]
    public void MotionBeforeSecondaryTransitionsKeepsItsOrderWithoutInventingABoundary( )
    {
        using var client = new TouchFrameClient( );
        client.Server.TouchDown( 1, 100, 120, "A" );
        client.Roundtrip( );
        client.Events.Clear( );
        client.Server.TouchMotion( 1, 130, 120, frame: false );
        client.Server.TouchDown( 2, 200, 120, "A", frame: false );
        client.Roundtrip( );
        var beforeDown = client.Events.OfType<TouchFrame>( ).ToArray( );
        Assert.Equal( [TouchPhase.Motion, TouchPhase.Down], beforeDown.SelectMany( frame => frame.Changes ).Select( sample => sample.Phase ) );
        Assert.DoesNotContain( beforeDown, frame => frame.IsBoundary );
        client.Events.Clear( );
        client.Server.TouchMotion( 1, 140, 120, frame: false );
        client.Server.TouchMotion( 2, 210, 120, frame: false );
        client.Server.TouchUp( 2, frame: false );
        client.Roundtrip( );
        var beforeUp = client.Events.OfType<TouchFrame>( ).ToArray( );
        var samples = beforeUp.SelectMany( frame => frame.Changes ).ToArray( );

        Assert.Equal( [1, 2, 2], samples.Select( sample => sample.ContactId ) );
        Assert.Equal( [TouchPhase.Motion, TouchPhase.Motion, TouchPhase.Up], samples.Select( sample => sample.Phase ) );
        Assert.DoesNotContain( beforeUp, frame => frame.IsBoundary );
    }

    [Fact]
    public void AConfiguredResizeChangesTheCoordinateEpochOnSubsequentFrames( )
    {
        using var client = new TouchFrameClient( );
        client.Server.TouchDown( 1, 100, 120, "A" );
        client.Roundtrip( );
        var before = client.Events.OfType<TouchFrame>( ).Last( ).CoordinateEpoch;
        client.Server.ConfigureLayer( 600, 300, "A" );
        client.Roundtrip( );
        client.Server.TouchMotion( 1, 110, 120 );
        client.Roundtrip( );
        var after = client.Events.OfType<TouchFrame>( ).Last( ).CoordinateEpoch;

        Assert.True( after > before );
        client.Server.TouchMotion( 1, 120, 120 );
        client.Roundtrip( );
        Assert.Equal( after, client.Events.OfType<TouchFrame>( ).Last( ).CoordinateEpoch );
    }
}
