using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class CopyFlashTests
{
    [Fact]
    public void ReducedMotionKeepsTheCopyFlashOpaqueAndWakesOnlyWhenItEnds( )
    {
        var config = Scenario.StillToolbar( new AppConfig { Ui = new( ) { ReducedMotion = ReducedMotion.On } } );
        var s = Drawing( Scenario.Start( config ) );
        Copy( s );

        Assert.Equal( 1, Flash( s )!.Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( 350 ), s.App.NextDelay( ) );

        s.Advance( 175 );
        Assert.Equal( 1, Flash( s )!.Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( 175 ), s.App.NextDelay( ) );

        s.Advance( 175 );
        Assert.Null( Flash( s ) );
        Assert.DoesNotContain( "copy-flash", s.Surfaces );
        Assert.True( s.App.NextDelay( ) > TimeSpan.FromSeconds( 1 ) );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ACopyFlashThatSnapsStaysOpaqueWhenMotionReturns( bool startedStill )
    {
        var motion = startedStill ? ReducedMotion.On : ReducedMotion.Off;
        var config = Scenario.StillToolbar( new AppConfig { Ui = new( ) { ReducedMotion = motion } } );
        var s = Drawing( Scenario.Start( config ) );
        Copy( s );
        s.Advance( 100 );

        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );
        Assert.Equal( 1, Flash( s )!.Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( 250 ), s.App.NextDelay( ) );

        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.Off } } );
        s.Advance( 100 );
        Assert.Equal( 1, Flash( s )!.Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( 150 ), s.App.NextDelay( ) );

        s.Advance( 150 );
        Assert.Null( Flash( s ) );
        Assert.DoesNotContain( "copy-flash", s.Surfaces );
    }

    [Fact]
    public void ReducingMotionBeforeADelayedFlashKeepsItsAppearanceAndExpiry( )
    {
        var s = Reading( );
        s.Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ), new TextRecognized( 12, false ) );
        s.Advance( 100 );

        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );
        s.Advance( 1099 );
        Assert.Null( Flash( s ) );

        s.Advance( 1 );
        Assert.Equal( 1, Flash( s )!.Opacity );

        s.Advance( 175 );
        Assert.Equal( 1, Flash( s )!.Opacity );

        s.Advance( 175 );
        Assert.Null( Flash( s ) );
        Assert.DoesNotContain( "copy-flash", s.Surfaces );
    }
}
