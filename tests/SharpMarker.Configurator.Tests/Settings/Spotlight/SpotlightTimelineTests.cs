namespace SharpMarker.Configurator.Tests;

/// <summary>The spotlight's timing with no UI: a short arrival, a hold of about 1.2 s, a fade of about 400 ms, and stillness for reduced motion.</summary>
public sealed class SpotlightTimelineTests
{
    private static TimeSpan Ms( int milliseconds ) => TimeSpan.FromMilliseconds( milliseconds );

    [Theory]
    [InlineData( 0, "Shown" )]
    [InlineData( 119, "Shown" )]
    [InlineData( 120, "Holding" )]
    [InlineData( 1319, "Holding" )]
    [InlineData( 1320, "Fading" )]
    [InlineData( 1719, "Fading" )]
    [InlineData( 1720, "Ended" )]
    [InlineData( 60_000, "Ended" )]
    public void ThePhaseFollowsTheTimeSinceTheReveal( int milliseconds, string phase )
    {
        Assert.Equal( Enum.Parse<SpotlightPhase>( phase ), SpotlightTimeline.Phase( Ms( milliseconds ), reducedMotion: false ) );
    }

    [Fact]
    public void TheSpotlightHoldsAboutOnePointTwoSecondsAndFadesOverAboutFourHundredMilliseconds( )
    {
        Assert.Equal( Ms( 1200 ), SpotlightTimeline.Hold );
        Assert.Equal( Ms( 400 ), SpotlightTimeline.Fade );
        Assert.Equal( Ms( 1720 ), SpotlightTimeline.Length );
    }

    [Fact]
    public void TheStrengthRisesHoldsAndFallsWithoutJumps( )
    {
        var samples = Enumerable
            .Range( 0, 1800 / 10 )
            .Select( step => SpotlightTimeline.Strength( Ms( step * 10 ), reducedMotion: false ) )
            .ToArray( );

        Assert.Equal( 0, samples[0] );
        Assert.Equal( 1, SpotlightTimeline.Strength( Ms( 120 ), reducedMotion: false ) );
        Assert.Equal( 1, SpotlightTimeline.Strength( Ms( 1319 ), reducedMotion: false ) );
        Assert.InRange( SpotlightTimeline.Strength( Ms( 1520 ), reducedMotion: false ), 0.4, 0.6 );
        Assert.Equal( 0, SpotlightTimeline.Strength( Ms( 1720 ), reducedMotion: false ) );
        Assert.All( samples, strength => Assert.InRange( strength, 0, 1 ) );
        Assert.All( samples.Zip( samples.Skip( 1 ) ), pair => Assert.InRange( Math.Abs( pair.Second - pair.First ), 0, 0.25 ) );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 1320 )]
    [InlineData( 60_000 )]
    public void ReducedMotionHoldsAStillOutlineAtFullStrength( int milliseconds )
    {
        Assert.Equal( SpotlightPhase.Still, SpotlightTimeline.Phase( Ms( milliseconds ), reducedMotion: true ) );
        Assert.Equal( 1, SpotlightTimeline.Strength( Ms( milliseconds ), reducedMotion: true ) );
    }
}
