using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Clicks in a row: a press follows the last click within the window and the radius, both inclusive, and with an action count only as the
/// very next action; a drag past the radius or forgetting starts the row again, and the count starts again after its cycle.
/// </summary>
public sealed class ClickSequenceTests
{
    public static TheoryData<string, int, int, bool> Presses => new( )
    {
        { "no click before", 0, 0, false },
        { "same place, at once", 0, 0, true },
        { "at the radius", 6, 0, true },
        { "past the radius", 7, 0, false },
        { "at the window", 0, 400, true },
        { "past the window", 0, 401, false }
    };

    [Theory]
    [MemberData( nameof( Presses ) )]
    public void APressFollowsTheLastClickWithinTheWindowAndTheRadius( string row, int pixels, int milliseconds, bool follows )
    {
        var (clicks, clock, time) = Clicks( );
        if ( row != "no click before" )
        {
            clicks.Record( Origin, time.GetTimestamp( ) );
        }

        time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );

        Assert.Equal( follows, clicks.Follows( Right( pixels ), time.GetTimestamp( ), clock ) );
    }

    [Theory]
    [InlineData( 4, true )]
    [InlineData( 5, false )]
    [InlineData( 3, false )]
    public void AnActionCountPairsOnlyTheVeryNextAction( long actions, bool follows )
    {
        var (clicks, clock, time) = Clicks( );
        clicks.Record( Origin, time.GetTimestamp( ), actions: 3 );

        Assert.Equal( follows, clicks.Follows( Origin, time.GetTimestamp( ), clock, actions ) );
    }

    [Fact]
    public void PressesCountUpAndStartAgainAfterTheirCycle( )
    {
        var (clicks, clock, time) = Clicks( );

        var counts = Enumerable
            .Range( 0, 5 )
            .Select( _ => clicks.Press( Origin, time.GetTimestamp( ), clock, cycle: 3 ) )
            .ToArray( );

        Assert.Equal( [1, 2, 3, 1, 2], counts );
    }

    [Fact]
    public void ADragPastTheRadiusOrForgettingStartsTheRowAgain( )
    {
        var (clicks, clock, time) = Clicks( );
        clicks.Record( Origin, time.GetTimestamp( ) );
        clicks.Moved( Right( 5 ) );

        Assert.True( clicks.Started );

        clicks.Moved( Right( 6 ) );

        Assert.False( clicks.Follows( Origin, time.GetTimestamp( ), clock ) );

        clicks.Record( Origin, time.GetTimestamp( ) );
        clicks.Forget( );

        Assert.Equal( 1, clicks.Press( Origin, time.GetTimestamp( ), clock, cycle: 3 ) );
    }

    private static readonly Point2 Origin = new( 100, 100 );

    private static Point2 Right( float pixels ) => new( Origin.X + pixels, Origin.Y );

    private static (ClickSequence Clicks, InteractionClock Clock, ManualTimeProvider Time) Clicks( )
    {
        var time = new ManualTimeProvider( );

        return (new( TimeSpan.FromMilliseconds( 400 ), 6 ), new( time ), time);
    }
}
