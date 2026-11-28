using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Presentation time runs with the clock, and a pause keeps the moment it began: pausing again keeps the first moment, and resuming says
/// how long the pause lasted, once.
/// </summary>
public sealed class PresentationClockTests
{
    [Fact]
    public void APauseKeepsItsFirstMomentAndItsEndSaysHowLongItLasted( )
    {
        var time = new PresentationClock( new InteractionClock( new ManualTimeProvider( ) ) );

        Assert.Null( time.Change( false, 100 ) );
        Assert.Equal( 150, time.At( 150 ) );

        Assert.Null( time.Change( true, 200 ) );
        Assert.Null( time.Change( true, 300 ) );
        Assert.True( time.Paused );
        Assert.Equal( 200, time.At( 400 ) );

        Assert.Equal( 250, time.Change( false, 450 ) );
        Assert.False( time.Paused );
        Assert.Equal( 500, time.At( 500 ) );
        Assert.Null( time.Change( false, 600 ) );
    }

    /// <summary>A pause that ends before its start, as a timestamp from before it can be, lasted nothing.</summary>
    [Fact]
    public void APauseNeverLastsLessThanNothing( )
    {
        var time = new PresentationClock( new InteractionClock( new ManualTimeProvider( ) ) );
        time.Change( true, 200 );

        Assert.Equal( 0, time.Change( false, 150 ) );
    }
}
