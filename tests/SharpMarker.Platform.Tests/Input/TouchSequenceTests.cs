using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

public sealed class TouchSequenceTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void UnknownReleasesAndDuplicateOverflowDownsCannotRestoreAdmission( bool duplicate )
    {
        var sequence = new TouchSequence( FingerDrawingMode.Always, new ManualTimeProvider( ) );
        const int capacity = 5;
        for ( var id = 0; id <= capacity; id++ )
        {
            sequence.TryDown( id, false, seatAvailable: true );
        }

        if ( duplicate )
        {
            Assert.False( sequence.TryDown( capacity, false, seatAvailable: true ) );
            sequence.Up( capacity );
        }
        else
        {
            sequence.Up( 99 );
        }

        for ( var id = 0; id < capacity; id++ )
        {
            sequence.Up( id );
        }

        Assert.True( sequence.Quarantined );
        Assert.False( sequence.TryDown( capacity + 1, false, seatAvailable: true ) );
        sequence.End( quarantine: false );
        Assert.True( sequence.TryDown( capacity + 2, false, seatAvailable: true ) );
    }

    [Fact]
    public void OverflowRequiresCancellationEvenAfterEveryReportedFingerLifts( )
    {
        var sequence = new TouchSequence( FingerDrawingMode.Always, new ManualTimeProvider( ) );
        const int capacity = 5;
        for ( var id = 0; id < capacity; id++ )
        {
            Assert.True( sequence.TryDown( id, false, seatAvailable: true ) );
        }

        Assert.False( sequence.TryDown( capacity, false, seatAvailable: true ) );
        Assert.True( sequence.Quarantined );
        for ( var id = 0; id < capacity; id++ )
        {
            sequence.Up( id );
        }

        Assert.False( sequence.TryDown( capacity + 1, false, seatAvailable: true ) );
        sequence.Up( capacity );
        Assert.True( sequence.Quarantined );
        sequence.Up( capacity + 1 );
        Assert.True( sequence.Quarantined );
        sequence.End( quarantine: false );
        Assert.True( sequence.TryDown( 0, false, seatAvailable: true ) );
    }

    [Fact]
    public void DuplicateDownAndUnknownUpCannotDrainAQuarantineEarly( )
    {
        var sequence = new TouchSequence( FingerDrawingMode.UnlessPenNearby, new ManualTimeProvider( ) );

        Assert.False( sequence.TryDown( 1, true, seatAvailable: true ) );
        Assert.False( sequence.TryDown( 1, false, seatAvailable: true ) );
        sequence.Up( 2 );
        Assert.True( sequence.Quarantined );
        sequence.Up( 1 );
        Assert.False( sequence.Quarantined );
        Assert.True( sequence.TryDown( 1, false, seatAvailable: true ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void QuarantiningAnEmptySequenceLeavesTheNextFingerAdmissible( bool lifted )
    {
        var sequence = new TouchSequence( FingerDrawingMode.Always, new ManualTimeProvider( ) );
        if ( lifted )
        {
            Assert.True( sequence.TryDown( 1, false, seatAvailable: true ) );
            sequence.Up( 1 );
        }

        sequence.End( quarantine: true );

        Assert.False( sequence.Quarantined );
        Assert.True( sequence.TryDown( 2, false, seatAvailable: true ) );
    }

    [Theory]
    [InlineData( 999, false )]
    [InlineData( 1000, true )]
    public void TheQuietWindowUsesElapsedTimeAtAnyClockFrequency( int milliseconds, bool admitted )
    {
        var time = new ManualTimeProvider( timestamp: 0, frequency: TimeSpan.TicksPerSecond );
        var sequence = new TouchSequence( FingerDrawingMode.UnlessPenNearby, time );
        sequence.UpdatePenProximity( 1, near: true );
        sequence.UpdatePenProximity( 1, near: false );
        time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );

        Assert.Equal( admitted, sequence.TryDown( 1, false, seatAvailable: true ) );
    }

    [Fact]
    public void TrackingAndResettingFingerSequencesDoesNotAllocatePerEvent( )
    {
        var sequence = new TouchSequence( FingerDrawingMode.Always, new ManualTimeProvider( ) );
        sequence.TryDown( 0, false, seatAvailable: true );
        sequence.Up( 0 );
        const int sequences = 1000;
        const int fingers = 7;
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var cycle = 0; cycle < sequences; cycle++ )
        {
            for ( var id = 0; id < fingers; id++ )
            {
                sequence.TryDown( id, false, seatAvailable: true );
            }

            for ( var id = 0; id < fingers; id++ )
            {
                sequence.Up( id );
            }

            sequence.End( quarantine: false );
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( 0, allocated );
        Assert.False( sequence.Quarantined );
    }

    [Theory]
    [InlineData( FingerDrawingMode.UnlessPenNearby )]
    [InlineData( FingerDrawingMode.Always )]
    public void APenContactQuarantinesEvenWhenHoverWouldBeAllowed( FingerDrawingMode mode )
    {
        var sequence = new TouchSequence( mode, new ManualTimeProvider( ) );

        Assert.False( sequence.TryDown( 1, true, seatAvailable: true ) );
        Assert.False( sequence.TryDown( 2, false, seatAvailable: true ) );
        sequence.Up( 1 );
        Assert.True( sequence.Quarantined );
        sequence.Up( 2 );
        Assert.True( sequence.TryDown( 3, false, seatAvailable: true ) );
    }
}
