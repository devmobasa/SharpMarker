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
    public void FocusEndsPracticeBeforeTheCanvasAcceptsMoreInk( )
    {
        var s = Toured( );
        var drawing = s.App.PersistenceSnapshot.Document;
        Draw( s );

        s.Command( CommandNames.ToggleFocusMode );

        Assert.Null( Card( s ) );
        Assert.Same( drawing, s.Session.Document );

        Draw( s );
        Click( s, "chrome-mode:toggle_focus_mode" );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner.StartsWith( "toolbar", StringComparison.Ordinal ) );

        s.App.Suspend( );

        Assert.Single( s.App.PersistenceSnapshot.Document.Active.Shapes );
    }

    [Fact]
    public void LockedPresenterRestoresTheOriginalToolWhenItEndsPractice( )
    {
        var config = new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } };
        var s = Scenario.Start( config, size: new( 1000, 700 ) );
        s.Command( CommandNames.EnterRectangleMode );
        s.Command( CommandNames.ReplayTour );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Null( s.App.DrawingBeforeTour );
        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HeldDesktopDrawingChecksTheBoardBehindPractice( bool boardCoversDesktop )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.PassthroughSupported = true;
        if ( boardCoversDesktop )
        {
            s.Command( CommandNames.ToggleBlackboard );
        }

        s.Command( CommandNames.EnterRectangleMode );
        var drawing = s.Session.Document;
        s.App.ConfigureOnboarding( new( ) );
        var practice = s.Session.Document;

        var (_, generation) = s.App.HoldDrawing( );

        if ( boardCoversDesktop )
        {
            Assert.Null( generation );
            Assert.Same( practice, s.Session.Document );
            Assert.NotNull( Card( s ) );

            return;
        }

        Assert.NotNull( generation );
        Assert.True( s.App.AcquiringInput );
        Assert.Same( drawing, s.Session.Document );
        Assert.Null( Card( s ) );

        s.App.Suspend( );

        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        s.App.BeginOnboardingShowing( );
        Assert.NotNull( Card( s ) );
    }

    [Fact]
    public void OpeningHelpCanReachReadyWithoutClosingHelp( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        var drawing = s.Session.Document;
        s.App.ConfigureOnboarding( new( ) { Goals = ["Menu", "Palette", "Hide"] } );
        Click( s, TourCardLayout.NextBox( Card( s )!.Panel ) );
        Click( s, TourCardLayout.NextBox( Card( s )!.Panel ) );

        s.Command( CommandNames.ToggleHelp );

        Assert.Contains( "help", s.Surfaces );
        Assert.Same( drawing, s.Session.Document );

        s.Command( CommandNames.ToggleHelp );

        Assert.Equal( "Wayscriber is ready", Card( s )!.Title );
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
