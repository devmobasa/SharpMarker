namespace SharpMarker.Rendering.Tests;

public sealed class FrameBudgetTests
{
    [Fact]
    public void AMissThenAFitPassesAfterTwoCompleteRounds( )
    {
        var calls = 0;
        var output = new List<string>( );

        FrameBudget.AssertFits( ( ) =>
        {
            calls++;

            return new( calls == 2, $"p95={20 / calls} ms, max={30 / calls} ms; scripted frame" );
        }, output.Add );

        Assert.Equal( 2, calls );
        Assert.Equal( ["Round 1: p95=20 ms, max=30 ms; scripted frame", "Round 2: p95=10 ms, max=15 ms; scripted frame"], output );
    }

    [Fact]
    public void ThreeMissesFailWithEveryRoundInTheMessageAndOutput( )
    {
        var calls = 0;
        var output = new List<string>( );

        var failure = Assert.Throws<Xunit.Sdk.FailException>( ( ) => FrameBudget.AssertFits( ( ) =>
        {
            calls++;

            return new( false, $"p95={20 + calls} ms, max={30 + calls} ms; scripted frame" );
        }, output.Add ) );

        Assert.Equal( 3, calls );
        Assert.Equal( 3, output.Count );
        for ( var round = 1; round <= 3; round++ )
        {
            var expected = $"Round {round}: p95={20 + round} ms, max={30 + round} ms; scripted frame";
            Assert.Equal( expected, output[round - 1] );
            Assert.Contains( expected, failure.Message );
        }
    }

    [Fact]
    public void AFirstRoundFitMeasuresOnlyOnce( )
    {
        var calls = 0;
        var output = new List<string>( );

        FrameBudget.AssertFits( ( ) =>
        {
            calls++;

            return new( true, "p95=10 ms, max=15 ms; scripted frame" );
        }, output.Add );

        Assert.Equal( 1, calls );
        Assert.Equal( ["Round 1: p95=10 ms, max=15 ms; scripted frame"], output );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void ACorrectnessFailureStopsImmediatelyEvenAfterATimingMiss( int failingRound )
    {
        var calls = 0;
        var output = new List<string>( );
        var correctnessFailure = Xunit.Sdk.TrueException.ForNonTrueValue( "Ink must remain visible", false );

        var failure = Assert.Throws<Xunit.Sdk.TrueException>( ( ) => FrameBudget.AssertFits( ( ) =>
        {
            calls++;
            if ( calls == failingRound )
            {
                throw correctnessFailure;
            }

            return new( false, "p95=20 ms, max=30 ms; scripted frame" );
        }, output.Add ) );

        Assert.Same( correctnessFailure, failure );
        Assert.Equal( failingRound, calls );
        Assert.Equal( failingRound - 1, output.Count );
    }
}
