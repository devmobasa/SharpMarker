using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TouchCancellationReasonTests
{
    [Fact]
    public void PalmAdmissionCancelsRetainedContactsWithThePalmReason( )
    {
        using var client = Touchable( );
        var events = new List<InputEvent>( );
        client.Input = events.Add;
        client.Compositor.TouchDown( 1, 100, 120 );
        client.Compositor.TouchDown( 2, 200, 120 );
        client.Compositor.TouchUp( 1 );
        client.Roundtrip( );
        var pen = client.AddTree( );
        client.Frame( pen, new( ) { Near = true, Position = (300, 200) } );
        events.Clear( );

        // The old secondary contact remains admitted when a fresh finger rechecks palm admission on the vacant seat.
        client.Compositor.TouchDown( 3, 150, 120 );
        client.Roundtrip( );

        Assert.Equal( TouchCancelReason.PalmRejected, Assert.Single( events.OfType<TouchCanceled>( ) ).Reason );
        Assert.DoesNotContain( events, input => input is TouchFrame );
    }

    [Fact]
    public void PenPreemptionReportsPenTakeover( )
    {
        using var client = Touchable( FingerDrawingMode.Always );
        var events = new List<InputEvent>( );
        client.Input = events.Add;
        client.Compositor.TouchDown( 1, 100, 120 );
        client.Roundtrip( );
        var pen = client.AddTree( );
        client.Frame( pen, new( ) { Near = true, Position = (300, 200) } );
        events.Clear( );
        client.Frame( pen, new( ) { Down = true } );

        Assert.Equal( TouchCancelReason.PenTakeover, Assert.Single( events.OfType<TouchCanceled>( ) ).Reason );
    }

    [Fact]
    public void OnlyContactOverflowReportsOverflow( )
    {
        using var client = Touchable( FingerDrawingMode.Always );
        var events = new List<InputEvent>( );
        client.Input = events.Add;
        const int overflowingContactCount = 6;
        for ( var id = 0; id < overflowingContactCount; id++ )
        {
            client.Compositor.TouchDown( id, 100, 120 );
        }

        client.Roundtrip( );

        Assert.Equal( TouchCancelReason.Overflow, Assert.Single( events.OfType<TouchCanceled>( ) ).Reason );
    }

    [Fact]
    public void AFingerLandingWhileThePenOwnsTheSeatHasThePenCause( )
    {
        var sequence = new TouchSequence( FingerDrawingMode.Always, new ManualTimeProvider( ) );

        Assert.False( sequence.TryDown( 1, penTouching: true, seatAvailable: false ) );
        Assert.Equal( TouchCancelReason.PenTakeover, sequence.QuarantineReason );
    }

    private static TabletClient Touchable( FingerDrawingMode mode = FingerDrawingMode.UnlessPenNearby )
    {
        var client = new TabletClient( fingerDrawing: mode );
        client.Compositor.SeatCapabilities( 7 );
        client.Roundtrip( );
        client.Roundtrip( );

        return client;
    }
}
