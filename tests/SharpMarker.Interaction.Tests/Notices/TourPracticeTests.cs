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
    public void DrawingSettingsChangedDuringPracticeReachTheSetAsideDrawing( )
    {
        var s = Scenario
            .Start( size: new( 1000, 700 ) )
            .Command( CommandNames.SetColorBlue );

        var document = s.App.PersistenceSnapshot.Document;
        var pen = s.Session.Tools.StyleFor( Tool.Pen );
        var config = s.App.State.Config;
        s.App.ConfigureOnboarding( new( ) );

        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { FontSize = 30, SmoothingPasses = 5 } } );

        var saved = s.App.PersistenceSnapshot;
        Assert.NotNull( s.App.DrawingBeforeTour );
        Assert.Equal( 30, saved.Tools.Text.Size );
        Assert.Equal( 5, saved.Tools.SmoothingPasses );
        Assert.Same( document, saved.Document );

        s.Key( TestKeys.ShiftEscape );

        Assert.Null( s.App.DrawingBeforeTour );
        Assert.Same( document, s.Session.Document );
        Assert.Equal( 30, s.Session.Tools.Text.Size );
        Assert.Equal( 5, s.Session.Tools.SmoothingPasses );
        Assert.Equal( pen, s.Session.Tools.StyleFor( Tool.Pen ) );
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

    /// <summary>How the capture ends that a blur or pixelate redaction over the live desktop waits for.</summary>
    public enum CaptureEnding
    {
        Arrives, Unverified, Fails, Refused, Never
    }

    public static readonly MatrixTheoryData<RedactionMode, CaptureEnding> WaitingRedactions =
        new( [RedactionMode.Blur, RedactionMode.Pixelate], Enum.GetValues<CaptureEnding>( ) );

    /// <summary>
    /// What a redaction hides stays hidden when the tour starts while the redaction waits for its pixels: the page has it once the tour ends,
    /// with the pixels it waited for or else as Secure.
    /// </summary>
    [Theory]
    [MemberData( nameof( WaitingRedactions ) )]
    public void ARedactionThatWaitsAsTheTourStartsIsOnThePageAfterTheTour( RedactionMode mode, CaptureEnding ending )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        var page = s.Scene.Id;
        var capture = DrawWaitingRedaction( s, mode );
        s.App.ConfigureOnboarding( new( ) );

        EndCapture( s, capture, ending );
        s.Key( TestKeys.ShiftEscape );

        Assert.Equal( page, s.Scene.Id );
        AssertHidden( s, s.Session, ending == CaptureEnding.Arrives ? mode : RedactionMode.Secure );
    }

    /// <summary>
    /// The page stays until the capture has ended, however it ends. The practice board then opens without another input, and the drawing it
    /// sets aside, which is what a save writes, already has the redaction.
    /// </summary>
    [Theory]
    [MemberData( nameof( WaitingRedactions ) )]
    public void PracticeOpensByItselfOnceAWaitingRedactionIsOnThePage( RedactionMode mode, CaptureEnding ending )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        var page = s.Scene.Id;
        var capture = DrawWaitingRedaction( s, mode );

        s.App.ConfigureOnboarding( new( ) );

        Assert.NotNull( Card( s ) );
        Assert.Null( s.App.DrawingBeforeTour );
        Assert.Equal( page, s.Scene.Id );

        EndCapture( s, capture, ending );

        Assert.NotNull( s.App.DrawingBeforeTour );
        Assert.Same( s.App.DrawingBeforeTour, s.App.PersistenceSnapshot );
        AssertHidden( s, s.App.PersistenceSnapshot, ending == CaptureEnding.Arrives ? mode : RedactionMode.Secure );
        Assert.NotEqual( page, s.Scene.Id );
        Assert.Empty( s.Scene.Shapes.OfType<RedactionShape>( ) );
        Assert.Null( s.App.State.Viewport.Frozen );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void LeavingWhilePracticeWaitsForARedactionSavesItAsSecure( bool shutdown )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        DrawWaitingRedaction( s, RedactionMode.Blur );
        s.App.ConfigureOnboarding( new( ) );

        if ( shutdown )
        {
            s.App.PrepareShutdown( );
        }
        else
        {
            s.App.Suspend( );
        }

        AssertHidden( s, s.App.PersistenceSnapshot, RedactionMode.Secure );
    }

    /// <summary>Draws a redaction over the live desktop, which is not on the page until the capture it asked for ends.</summary>
    private static CaptureBackground DrawWaitingRedaction( Scenario s, RedactionMode mode )
    {
        s
            .Command( CommandNames.EnterRedactionMode )
            .Command( mode == RedactionMode.Blur ? CommandNames.RedactionBlur : CommandNames.RedactionPixelate )
            .Press( 300, 400 )
            .Move( 420, 480 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );

        return Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
    }

    private static void EndCapture( Scenario s, CaptureBackground capture, CaptureEnding ending )
    {
        switch ( ending )
        {
            case CaptureEnding.Arrives or CaptureEnding.Unverified:
                var verified = ending == CaptureEnding.Arrives;
                s.Complete( capture, new FrozenCaptured( capture.Scene, new( new( new string( 'c', 64 ) ), verified ), new byte[] { 1 } ) );

                break;
            case CaptureEnding.Fails:
                s.Complete( capture, OperationCompletion<FrozenCaptured>.Failed( "Capture permission denied" ) );

                break;
            case CaptureEnding.Refused:
                s.Complete( capture.Operation, OperationCompletion.Of( new OperationMessage( "Frozen" ) ) );

                break;
            case CaptureEnding.Never:
                s.Advance( 4_001 );

                break;
            default:
                throw new ArgumentOutOfRangeException( nameof( ending ) );
        }
    }

    /// <summary>The shown page of the session covers the place that <see cref="DrawWaitingRedaction"/> drew over.</summary>
    private static void AssertHidden( Scenario s, Session session, RedactionMode mode )
    {
        var redaction = Assert.IsType<RedactionShape>( Assert.Single( session.Document.Active.Shapes ) );
        var covered = s.App.State.Kinds.WorldBounds( redaction, s.App.State.ShapeContext );

        Assert.Equal( mode, redaction.Mode );
        Assert.True( covered.Encloses( Rect2.FromPoints( new( 302, 402 ), new( 418, 478 ) ) ) );
    }
}
