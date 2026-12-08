using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class OnboardingTests
{
    [Fact]
    public void ANewProfilesTourGoesOnByDoingEachStepHoweverItIsDone( )
    {
        var s = Toured( );
        Assert.Equal( ("Tour · 1 of 5", "Draw, then undo"), (Card( s )!.Eyebrow, Card( s )!.Title) );
        Assert.Equal( "Ctrl+Z", Card( s )!.Tasks[1].Key );

        Draw( s );
        Assert.Equal( [true, false], Card( s )!.Tasks.Select( task => task.Done ) );
        s.Key( TestKeys.CtrlZ );
        Assert.Equal( "Colour and size", Card( s )!.Title );

        s
            .Command( CommandNames.SetColorBlue )
            .Command( CommandNames.IncreaseThickness );

        Assert.Equal( "Menus where you point", Card( s )!.Title );

        ContextSurfaceTests.RightClick( s, new( 300, 500 ) );
        Assert.Null( Card( s ) );
        s.Key( TestKeys.Escape );
        Assert.Equal( "Find anything", Card( s )!.Title );

        s
            .Key( TestKeys.CtrlK )
            .Key( TestKeys.Escape )
            .Key( TestKeys.F1 )
            .Key( TestKeys.F1 );

        Assert.Equal( ("Hide and come back", "Finish · Space"), (Card( s )!.Title, Card( s )!.NextLabel) );

        s.Command( CommandNames.Exit );

        Assert.Null( Card( s ) );
        Assert.StartsWith( "Tour complete", s.App.State.Notices.Text );
        Assert.Equal( TourProgress.Completed, Saved( s )
            .Tour );
    }

    /// <summary>Goals met before their step count: opening the palette and help early passes over Find anything.</summary>
    [Fact]
    public void AStepWhoseGoalsWereMetEarlierIsPassedOver( )
    {
        var s = Toured( );
        s
            .Key( TestKeys.CtrlK )
            .Key( TestKeys.Escape )
            .Key( TestKeys.F1 )
            .Key( TestKeys.F1 );

        Draw( s );
        s
            .Key( TestKeys.CtrlZ )
            .Command( CommandNames.SetColorBlue )
            .Command( CommandNames.IncreaseThickness );

        ContextSurfaceTests.RightClick( s, new( 300, 500 ) );
        s.Key( TestKeys.Escape );

        Assert.Equal( "Hide and come back", Card( s )!.Title );
        Assert.Equal( 4, Saved( s )
            .Step );
    }

    [Fact]
    public void NextPassesAStepUnfinishedAndFinishOnTheLastEndsTheTour( )
    {
        var s = Toured( );

        for ( var step = 2; step <= 5; step++ )
        {
            Click( s, TourCardLayout.NextBox( Card( s )!.Panel ) );
            Assert.Equal( $"Tour · {step} of 5", Card( s )!.Eyebrow );
        }

        Click( s, TourCardLayout.NextBox( Card( s )!.Panel ) );

        Assert.Null( Card( s ) );
        Assert.Equal( TourProgress.Completed, Saved( s )
            .Tour );
    }

    [Fact]
    public void SkipTourAndShiftEscapeEndTheTourAndReplayingStartsItOver( )
    {
        var s = Toured( );
        Click( s, TourCardLayout.NextBox( Card( s )!.Panel ) );

        Click( s, TourCardLayout.SkipBox( Card( s )!.Panel ) );
        Assert.Null( Card( s ) );
        Assert.Equal( TourProgress.Skipped, Saved( s )
            .Tour );

        Assert.StartsWith( "Tour skipped", s.App.State.Notices.Text );

        s.Command( CommandNames.ReplayTour );
        Assert.Equal( "Tour · 1 of 5", Card( s )!.Eyebrow );
        Assert.Equal( (TourProgress.Pending, 0), (Saved( s )
            .Tour, Saved( s )
            .Step) );

        s.Key( TestKeys.ShiftEscape );

        Assert.Null( Card( s ) );
        Assert.Equal( TourProgress.Skipped, Saved( s )
            .Tour );

        Assert.Contains( "canvas", s.Surfaces );
    }

    /// <summary>A press on the card draws nothing; a press anywhere else draws as ever.</summary>
    [Fact]
    public void TheCardTakesClicksOnItselfOnlySoDrawingGoesOnElsewhere( )
    {
        var s = Toured( );
        var panel = Card( s )!.Panel;

        s
            .Press( panel.Left + 30, panel.Top + 30 )
            .Move( panel.Left + 60, panel.Top + 50 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );

        Draw( s );

        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void TheCardHidesWhileAModalPanelOrAChromeModeCoversTheChrome( )
    {
        var s = Toured( );

        s.Key( TestKeys.CtrlK );
        Assert.Null( Card( s ) );
        s.Key( TestKeys.Escape );
        Assert.NotNull( Card( s ) );

        s.Command( CommandNames.TogglePresenterMode );
        Assert.Null( Card( s ) );
        s.Command( CommandNames.TogglePresenterMode );

        Assert.NotNull( Card( s ) );
    }

    /// <summary>A tour left by hiding the overlay goes on at the step it was on, with the goals it had met.</summary>
    [Fact]
    public void ATourLeftByHidingGoesOnWhereItWas( )
    {
        var s = Scenario.Start( size: Screen );
        Assert.Null( Card( s ) );

        s.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo", "Color"] } );

        Assert.Equal( ("Colour and size", true), (Card( s )!.Title, Card( s )!.Tasks[0].Done) );
    }

    [Fact]
    public void WithHintsOffNoTourStartsButReplayTheTourRunsIt( )
    {
        var s = Scenario.Start( new AppConfig { Overlay = new( ) { OnboardingHints = false } }, size: Screen );
        s.App.ConfigureOnboarding( new( ) );
        Assert.Null( Card( s ) );

        s.Command( CommandNames.ReplayTour );

        Assert.Equal( "Draw, then undo", Card( s )!.Title );
    }

    [Fact]
    public void ReplayTheTourIsRefusedWhileAChromeModeHidesTheCard( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( OnboardingDocument.Seen );
        s.Command( CommandNames.TogglePresenterMode );

        s.Command( CommandNames.ReplayTour );

        Assert.Equal( "Leave Presenter, Focus or passthrough mode to see the tour", s.App.State.Notices.Text );
        Assert.False( s.App.Availability( CommandNames.ReplayTour )
            .Available );
    }

    /// <summary>Hiding the overlay meets the last step's goal, and the saved state goes out with the hide.</summary>
    [Fact]
    public void HidingOnTheLastStepFinishesTheTour( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) { Step = 4 } );

        var hidden = s.App.Suspend( );

        Assert.Equal( TourProgress.Completed, Assert.Single( hidden.Effects.OfType<SaveOnboarding>( ) )
            .Document.Tour );
    }

    [Fact]
    public void ThreeRunsTheLongWayInARowSuggestTheKeyAndGotItEndsTips( )
    {
        var s = Coached( );
        Draw( s );
        Draw( s );
        Draw( s );

        Click( s, "toolbar:edit.undo" );
        Click( s, "toolbar:edit.undo" );
        Assert.Null( Tip( s ) );
        Click( s, "toolbar:edit.undo" );

        Assert.Equal( "Tip: Ctrl+Z runs Undo", Tip( s ) );
        Assert.Equal( 1, Saved( s )
            .TipsShown );

        Click( s, "shortcut-tip:got-it" );

        Assert.Null( Tip( s ) );
        Assert.True( Saved( s )
            .TipsAcknowledged );
    }

    /// <summary>
    /// A command run while no tip may show, here Undo by its key during a replayed tour, breaks a run of the long way: one more run after
    /// the tour does not suggest the key just used.
    /// </summary>
    [Fact]
    public void ARunWhileTipsCannotShowBreaksTheStreak( )
    {
        var s = Coached( );
        for ( var stroke = 0; stroke < 4; stroke++ )
        {
            Draw( s );
        }

        Click( s, "toolbar:edit.undo" );
        Click( s, "toolbar:edit.undo" );
        s
            .Command( CommandNames.ReplayTour )
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.ShiftEscape );

        Click( s, "toolbar:edit.undo" );

        Assert.Null( Tip( s ) );
    }

    /// <summary>
    /// A card button pressed, then released while the card is hidden, here by Presenter mode from outside, is not drawn pressed when the
    /// card shows again.
    /// </summary>
    [Fact]
    public void AButtonReleasedWhileTheCardIsHiddenIsNotDrawnPressedAfter( )
    {
        var s = Toured( );
        var next = TourCardLayout
            .NextBox( Card( s )!.Panel )
            .Center;

        s.Press( next.X, next.Y );
        s.App.Execute( CommandNames.TogglePresenterMode );
        s.Release( );
        s.App.Execute( CommandNames.TogglePresenterMode );

        Assert.Null( Card( s )!.Pressed );
    }

    /// <summary>A tip hides with the chrome in Presenter mode and shows again as it ends.</summary>
    [Fact]
    public void ATipHidesWithTheChrome( )
    {
        var s = Coached( );
        Streak( s );
        Assert.NotNull( Tip( s ) );

        s.Command( CommandNames.TogglePresenterMode );
        Assert.Null( Tip( s ) );
        s.Command( CommandNames.TogglePresenterMode );

        Assert.NotNull( Tip( s ) );
    }

    /// <summary>The key itself ends the count: two clicks, the key, then two more clicks suggest nothing.</summary>
    [Fact]
    public void UsingTheKeyEndsTheCount( )
    {
        var s = Coached( );
        for ( var shape = 0; shape < 5; shape++ )
        {
            Draw( s );
        }

        Click( s, "toolbar:edit.undo" );
        Click( s, "toolbar:edit.undo" );
        s.Key( TestKeys.CtrlZ );
        Click( s, "toolbar:edit.undo" );
        Click( s, "toolbar:edit.undo" );

        Assert.Null( Tip( s ) );
    }

    /// <summary>Tips stay ninety seconds apart, two a run at most, and three ever.</summary>
    [Fact]
    public void TipsKeepTheirDistanceAndTheirLimits( )
    {
        var s = Coached( );
        Streak( s );
        Assert.NotNull( Tip( s ) );
        s.Advance( 9_000 );
        Assert.Null( Tip( s ) );

        Streak( s );
        Assert.Null( Tip( s ) );
        s.Advance( 90_000 );
        Streak( s );
        Assert.NotNull( Tip( s ) );
        s.Advance( 100_000 );

        Streak( s );
        Assert.Null( Tip( s ) );

        var next = Scenario.Start( size: Screen );
        next.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed, TipsShown = 3 } );
        Streak( next );
        Assert.Null( Tip( next ) );
    }

    /// <summary>No tip while the tour runs, and none while a modal panel is open: it waits for the panel to close.</summary>
    [Fact]
    public void ATipWaitsForTheTourAndForOpenPanels( )
    {
        var toured = Toured( );
        Streak( toured );
        Assert.Null( Tip( toured ) );

        var s = Coached( );
        for ( var shape = 0; shape < 3; shape++ )
        {
            Draw( s );
            s
                .Key( TestKeys.CtrlK )
                .Text( "Undo" )
                .Key( TestKeys.Enter );
        }

        Assert.Equal( "Tip: Ctrl+Z runs Undo", Tip( s ) );
    }

    /// <summary>
    /// A tour replayed and skipped before the saved state arrives stays skipped: the state's tour does not come back, its tips' counts are
    /// kept, and the result goes out to be saved as the state arrives.
    /// </summary>
    [Fact]
    public void ATourEndedBeforeTheStateArrivedStaysEnded( )
    {
        var s = Scenario.Start( size: Screen );
        s
            .Command( CommandNames.ReplayTour )
            .Key( TestKeys.ShiftEscape );

        var arrived = s.App.ConfigureOnboarding( new( ) { TipsShown = 2 } );

        Assert.Null( Card( s ) );
        var saved = Assert.Single( arrived.Effects.OfType<SaveOnboarding>( ) ).Document;

        Assert.Equal( (TourProgress.Skipped, 2), (saved.Tour, saved.TipsShown) );
    }

    /// <summary>A colour or size set on the selection, and the text tool's size, meet their goals as a tool's colour and width do.</summary>
    [Fact]
    public void ColourAndSizeSetOnTheSelectionOrTheTextToolMeetTheirGoals( )
    {
        var s = Toured( );
        Draw( s );
        s.Key( TestKeys.CtrlZ );
        Draw( s );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.SetSelectionStrokeColor, new Rgba( 20, 140, 60 ) );

        Assert.True( Card( s )!.Tasks[0].Done );

        s.Command( CommandNames.SetDrawingFontSize, 40f );

        Assert.Equal( "Menus where you point", Card( s )!.Title );
    }

    /// <summary>A blur drawn on the desktop is added once its freeze arrives, and that is drawing.</summary>
    [Fact]
    public void ABlurAddedOnceItsFreezeArrivesMeetsDraw( )
    {
        var s = Toured( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 500 )
            .Move( 300, 560 )
            .Release( );

        Assert.False( Card( s )!.Tasks[0].Done );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );

        Assert.True( Card( s )!.Tasks[0].Done );
    }

    /// <summary>A tip already showing hides while a modal panel is open and shows again as it closes.</summary>
    [Fact]
    public void ATipHidesUnderAModalPanel( )
    {
        var s = Coached( );
        Streak( s );

        s.Key( TestKeys.CtrlK );
        Assert.Null( Tip( s ) );
        s.Key( TestKeys.Escape );

        Assert.NotNull( Tip( s ) );
    }
}
