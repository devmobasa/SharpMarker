using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.OnboardingTests;

namespace SharpMarker.Interaction.Tests;

public sealed class TourPracticeTests
{
    [Fact]
    public void PracticeUsesRealInkAndUndoWithoutChangingTheSavedDocument( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        Draw( s );
        var document = s.App.PersistenceSnapshot.Document;

        s.App.ConfigureOnboarding( new( ) );
        var sample = s.Scene;
        Draw( s );

        Assert.NotEqual( document.Active.Id, sample.Id );
        Assert.False( s.App.State.Backdrop.IsLive );
        Assert.Contains( sample.Shapes, shape => shape is TextShape );
        Assert.Equal( sample.Shapes.Length + 1, s.Scene.Shapes.Length );
        Assert.Same( document, s.App.PersistenceSnapshot.Document );

        s.Key( TestKeys.CtrlZ );
        Assert.Equal( sample.Shapes, s.Scene.Shapes );

        s.Key( TestKeys.ShiftEscape );
        Assert.Same( document, s.App.State.Session.Document );
    }

    [Fact]
    public void HidingDiscardsPracticeInkAndResumingStartsWithTheSample( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        var document = s.App.PersistenceSnapshot.Document;
        s.App.ConfigureOnboarding( new( ) );
        var count = s.Scene.Shapes.Length;
        Draw( s );

        s.App.Suspend( );

        Assert.Same( document, s.App.State.Session.Document );

        s.App.BeginOnboardingShowing( );

        Assert.Equal( count, s.Scene.Shapes.Length );
        Assert.Same( document, s.App.PersistenceSnapshot.Document );
    }

    [Fact]
    public void SkippingDuringAStrokeDiscardsItsRemainingInput( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        var document = s.App.PersistenceSnapshot.Document;
        s.App.ConfigureOnboarding( new( ) );

        s
            .Press( 100, 400 )
            .Move( 200, 400 )
            .Key( TestKeys.ShiftEscape )
            .Move( 250, 450 )
            .Release( );

        Assert.Same( document, s.App.State.Session.Document );
    }

    [Fact]
    public void TheTourCardTakesClicksWhileTheBoardStillAcceptsInk( )
    {
        var s = Toured( );
        var panel = Card( s )!.Panel;
        var sample = s.Scene.Shapes;

        s
            .Press( panel.Left + 30, panel.Top + 30 )
            .Move( panel.Left + 60, panel.Top + 50 )
            .Release( );

        Assert.Equal( sample, s.Scene.Shapes );

        Draw( s );

        Assert.Equal( sample.Length + 1, s.Scene.Shapes.Length );
    }
}
