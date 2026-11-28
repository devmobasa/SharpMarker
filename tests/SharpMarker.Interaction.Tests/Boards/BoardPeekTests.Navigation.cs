using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class BoardPeekTests
{
    /// <summary>A whiteboard with two pages, then back on the live desktop: cards Transparent 1, Whiteboard 1 and 2, and an empty Blackboard.</summary>
    private static Scenario TwoWhiteboardPages( Size2? size = null )
    {
        return Scenario
            .Start( Scenario.StillToolbar( ), size: size )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ReturnToTransparent );
    }

    private static Scenario Held( Scenario s ) => s
        .Key( TestKeys.F3 )
        .Advance( 260 );

    [Fact]
    public void ATapOpensTheBoardsAndPagesPanelAndNoStrip( )
    {
        var s = TwoWhiteboardPages( );

        s.Key( TestKeys.F3 );
        Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
        Assert.Empty( Nodes( s, "peek:strip" ) );
        s
            .Advance( 100 )
            .Key( TestKeys.F3, pressed: false );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    [Fact]
    public void HeldTheStripShowsEveryBoardsPagesAfterAMomentAndRepeatsAreTaken( )
    {
        var s = TwoWhiteboardPages( );

        s
            .Key( TestKeys.F3 )
            .Advance( 200 );

        Assert.Empty( Nodes( s, "peek:strip" ) );
        s
            .Key( TestKeys.F3, repeat: true )
            .Advance( 60 )
            .Key( TestKeys.F3, repeat: true );

        Assert.Single( Nodes( s, "peek:strip" ) );
        Assert.Equal( ["1. Page 1", "1. Page 1", "2. Page 2", "No pages yet"], Cards( s ) );
        Assert.Equal( ["TRANSPARENT", "WHITEBOARD", "BLACKBOARD"], Labels( s, "peek:board" ) );
        Assert.True( Card( s, 0 )
            .Checked );

        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void LettingGoWithNothingChosenChangesNothing( )
    {
        var s = Held( TwoWhiteboardPages( ) );
        var shown = s.Scene.Id;
        var session = s.Session;

        s.Key( TestKeys.F3, pressed: false );

        Assert.Equal( shown, s.Scene.Id );
        Assert.Same( session, s.Session );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void ArrowsChooseFromThePageShownAndLettingGoShowsTheOneChosen( )
    {
        var s = Held( TwoWhiteboardPages( ) );

        s
            .Key( TestKeys.Right )
            .Key( TestKeys.Right );

        Assert.True( Card( s, 2 )
            .Focused );

        Assert.Contains( "Let go of F3 to show Whiteboard · Page 2", Footer( s ), StringComparison.Ordinal );
        s
            .Key( TestKeys.Left )
            .Key( TestKeys.F3, pressed: false );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.Equal( "Page 1", s.Scene.Name );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    [Fact]
    public void TabChoosesTheNextBoardsFirstCardAndAnEmptyBoardOpensWhenShown( )
    {
        var s = Held( TwoWhiteboardPages( ) );

        s.Key( TestKeys.Tab );
        Assert.True( Card( s, 1 )
            .Focused );

        s.Key( TestKeys.Tab );
        Assert.True( Card( s, 3 )
            .Focused );

        s.Key( TestKeys.ShiftTab );
        Assert.True( Card( s, 1 )
            .Focused );

        s
            .Key( TestKeys.End )
            .Key( TestKeys.F3, pressed: false );

        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
    }

    [Fact]
    public void AnArrowBeforeTheStripShowsShowsItAtOnce( )
    {
        var s = TwoWhiteboardPages( );

        s
            .Key( TestKeys.F3 )
            .Key( TestKeys.Right );

        Assert.Single( Nodes( s, "peek:strip" ) );
        Assert.True( Card( s, 1 )
            .Focused );
    }

    [Fact]
    public void ThePointerChoosesACardAndLeavingTheStripChoosesNoneAgain( )
    {
        var s = Held( TwoWhiteboardPages( ) )
            .Advance( 200 );

        var second = Card( s, "2. Page 2" ).Bounds.Center;

        s.Move( second.X, second.Y );
        Assert.True( Card( s, 2 )
            .Focused );

        s.Move( 400, 500 );
        Assert.False( Card( s, 2 )
            .Focused );

        s.Key( TestKeys.F3, pressed: false );
        Assert.Equal( BoardId.Overlay, s.Scene.Board );

        s = Held( TwoWhiteboardPages( ) )
            .Advance( 200 );

        s
            .Move( second.X, second.Y )
            .Key( TestKeys.F3, pressed: false );

        Assert.Equal( "Page 2", s.Scene.Name );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
    }

    [Fact]
    public void AClickOnACardShowsItsPage( )
    {
        var s = Held( TwoWhiteboardPages( ) )
            .Advance( 200 );

        var second = Card( s, "2. Page 2" ).Bounds.Center;

        s
            .Press( second.X, second.Y )
            .Release( );

        Assert.Equal( "Page 2", s.Scene.Name );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    [Theory]
    [InlineData( TestKeys.Down )]
    [InlineData( "Ctrl+Shift+B" )]
    public void ContinuingOpensThePanelOnTheCardChosen( string chord )
    {
        var s = Held( TwoWhiteboardPages( ) );

        s
            .Key( TestKeys.Right )
            .Key( TestKeys.Right )
            .Key( chord );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.Equal( "2. Page 2", BoardsPanelTests.Focused( s, TestNodeNames.BoardsCard ) );
        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        s.Key( TestKeys.F3, pressed: false );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void EnterWithNothingChosenAndTheLinkContinueIntoThePanel( )
    {
        var s = Held( TwoWhiteboardPages( ) )
            .Key( TestKeys.Enter );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.Equal( "1. Page 1", BoardsPanelTests.Focused( s, TestNodeNames.BoardsCard ) );

        s = Held( TwoWhiteboardPages( ) )
            .Advance( 200 );

        var link = Nodes( s, "peek:link" )
            .Single( ).Bounds.Center;

        s
            .Press( link.X, link.Y )
            .Release( );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void EscapeClosesItChangingNothing( )
    {
        var s = Held( TwoWhiteboardPages( ) );
        var shown = s.Scene.Id;

        s
            .Key( TestKeys.Right )
            .Key( TestKeys.Escape )
            .Key( TestKeys.F3, pressed: false );

        Assert.Equal( shown, s.Scene.Id );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void FromThePaletteTheStripShowsAtOnceAndStaysUntilAChoice( )
    {
        var s = TwoWhiteboardPages( )
            .Command( CommandNames.PeekBoards );

        Assert.Single( Nodes( s, "peek:strip" ) );
        s.Advance( 2000 );
        Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
        Assert.Contains( "Click a page", Footer( s ), StringComparison.Ordinal );
        s
            .Key( TestKeys.Right )
            .Key( TestKeys.Enter );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );

        s
            .Command( CommandNames.PeekBoards )
            .Key( TestKeys.F3 );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    [Fact]
    public void ItSlidesInFromTheTopWithoutMovingTheCanvas( )
    {
        var s = TwoWhiteboardPages( );
        var viewport = s.App.State.Viewport;

        s
            .Key( TestKeys.F3 )
            .Advance( 260 );

        var sliding = Nodes( s, "peek:strip" )
            .Single( ).Bounds;

        Assert.True( sliding.Top < 8 );
        Assert.True( s.App.NextDelay( ) <= TimeSpan.FromMilliseconds( 16 ) );

        s.Advance( 200 );
        Assert.Equal( 8, Nodes( s, "peek:strip" )
            .Single( )
            .Bounds.Top );

        Assert.Equal( viewport, s.App.State.Viewport );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void LosingTheKeyboardEndsItChangingNothing( )
    {
        var s = Held( TwoWhiteboardPages( ) );
        var shown = s.Scene.Id;

        s
            .Key( TestKeys.Right )
            .Send( new FocusChanged( 0, true, false, false ) );

        Assert.Equal( shown, s.Scene.Id );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    /// <summary>Held keys forgotten, as when the pointer leaves the overlay, end a peek whose release cannot come, changing nothing.</summary>
    [Fact]
    public void AKeyNoLongerHeldEndsItChangingNothing( )
    {
        var s = Held( TwoWhiteboardPages( ) );
        var shown = s.Scene.Id;

        s
            .Key( TestKeys.Right )
            .Send( new FocusChanged( 0, false, true, false ) )
            .Advance( 16 );

        Assert.Equal( shown, s.Scene.Id );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void ANarrowOutputShowsWholeCardsAndScrollsToTheOneChosen( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: new( 480, 600 ) )
            .Command( CommandNames.ToggleWhiteboard );

        for ( var page = 0; page < 5; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        Held( s.Command( CommandNames.ReturnToTransparent ) )
            .Advance( 200 );

        var strip = Nodes( s, "peek:strip" )
            .Single( ).Bounds;

        Assert.All( Nodes( s, "peek:card" ), card => Assert.True( card.Bounds.Left >= strip.Left && card.Bounds.Right <= strip.Right ) );
        Assert.Equal( ["›"], Labels( s, "peek:more" ) );

        s.Key( TestKeys.End );

        Assert.True( Card( s, 7 )
            .Focused );

        Assert.Equal( "‹", Labels( s, "peek:more" )[0] );
        Assert.All( Nodes( s, "peek:card" ), card => Assert.True( card.Bounds.Left >= strip.Left && card.Bounds.Right <= strip.Right ) );
    }

    /// <summary>
    /// Held keys forgotten once the strip has slid in and nothing else is due, as when the pointer leaves the overlay, end the peek at once,
    /// and a release that comes later changes nothing.
    /// </summary>
    [Fact]
    public void AKeyForgottenWhileIdleEndsItAtOnce( )
    {
        var s = Held( TwoWhiteboardPages( ) )
            .Advance( 400 )
            .Key( TestKeys.Right );

        Assert.Null( s.App.NextDelay( ) );
        var shown = s.Scene.Id;

        s.Send( new FocusChanged( 0, false, true, false ) );

        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        s.Key( TestKeys.F3, pressed: false );
        Assert.Equal( shown, s.Scene.Id );
    }

    /// <summary>The owner loop may hand over a release before the tick that shows the strip: held past the hold time, it is no tap.</summary>
    [Fact]
    public void AReleaseAfterTheHoldTimeIsNoTapEvenBeforeATick( )
    {
        var s = TwoWhiteboardPages( );
        var shown = s.Scene.Id;

        s
            .Key( TestKeys.F3 )
            .Wait( 300 )
            .Key( TestKeys.F3, pressed: false );

        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.Equal( shown, s.Scene.Id );
    }
}
