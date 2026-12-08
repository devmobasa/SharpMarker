using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.OnboardingTests;

namespace SharpMarker.Interaction.Tests;

public sealed class TourNavigationTests
{
    [Fact]
    public void SpaceContinuesAndBackRevisitsACompletedStep( )
    {
        var s = Toured( );
        Draw( s );
        s.Key( TestKeys.CtrlZ );

        Click( s, TourCardLayout.BackBox( Card( s )!.Panel ) );

        Assert.Equal( "Draw, then undo", Card( s )!.Title );
        Assert.All( Card( s )!.Tasks, task => Assert.True( task.Done ) );

        s.Key( TestKeys.Space );

        Assert.Equal( "Colour and size", Card( s )!.Title );
        Assert.Contains( "Space", Card( s )!.NextLabel );
    }

    [Fact]
    public void SpaceInThePaletteKeepsTheTourOnItsStep( )
    {
        var s = Toured( );
        s.Key( TestKeys.CtrlK );

        s.Key( TestKeys.Space );
        s.Key( TestKeys.Escape );

        Assert.Equal( "Draw, then undo", Card( s )!.Title );
    }

    [Fact]
    public void SkipEndsTheTourEvenOnTheBackgroundStep( )
    {
        var s = BackgroundCard( );

        Click( s, TourCardLayout.SkipBox( Card( s )!.Panel ) );

        Assert.Equal( TourProgress.Skipped, Saved( s ).Tour );
        Assert.False( Saved( s ).BackgroundAnswered );
    }
}
