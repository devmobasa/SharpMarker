using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class BoardsPanelTests
{
    [Fact]
    public void ItOpensOnThePageShownWithItsBoardBrowsed( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        Assert.Equal( ["1. Page 1", "2. Page 2", "+ New page"], Cards( s ) );
        Assert.Equal( "2. Page 2", Focused( s, TestNodeNames.BoardsCard ) );
        Assert.Equal( ["Transparent", "Whiteboard", "Blackboard", "New board"], Boards( s ) );
    }

    [Fact]
    public void BrowsingABoardShowsItsPagesAndLeavesThePageShown( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.RenameScene, "Sketch" )
            .Command( CommandNames.ReturnToTransparent );

        var shown = s.Scene.Id;
        s
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Down );

        Assert.Equal( "Whiteboard", Focused( s, TestNodeNames.BoardsBoard ) );
        Assert.Equal( ["1. Sketch", "+ New page"], Cards( s ) );
        Assert.Equal( shown, s.Scene.Id );
    }

    [Fact]
    public void EnterOnABoardGoesOnToItsPagesAndEnterOnAPageOpensItAndCloses( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ReturnToTransparent )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Down )
            .Key( TestKeys.Enter );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.Equal( "2. Page 2", Focused( s, TestNodeNames.BoardsCard ) );

        s
            .Key( TestKeys.Left )
            .Key( TestKeys.Enter );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.Equal( "Page 1", s.Scene.Name );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void EnterOnABoardWithoutPagesOpensItAndCloses( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Down )
            .Key( TestKeys.Down )
            .Key( TestKeys.Enter );

        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void ShiftEnterOnABoardOpensItAndThePanelStaysOpen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Down )
            .Key( TestKeys.Down )
            .Key( TestKeys.ShiftEnter );

        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.Equal( "Blackboard", Focused( s, TestNodeNames.BoardsBoard ) );
        Assert.True( Card( s, "1. Page 1" )
            .Checked );
    }

    [Fact]
    public void ShiftEnterOnAPageShowsItAndThePanelStaysOpen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Left )
            .Key( TestKeys.ShiftEnter );

        Assert.Equal( "Page 1", s.Scene.Name );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.True( Card( s, "1. Page 1" )
            .Checked );
    }

    [Fact]
    public void AClickOnABoardBrowsesItAndADoubleClickOpensIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList );

        var whiteboard = Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ).Bounds.Center;

        s
            .Press( whiteboard.X, whiteboard.Y )
            .Release( );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        Assert.Equal( ["+ New page"], Cards( s ) );

        s
            .Advance( 100 )
            .Press( whiteboard.X, whiteboard.Y )
            .Release( );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void AClickOnAPageShowsItAndClosesThePanelAndAShiftClickKeepsItOpen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        var first = Node( s, TestNodeNames.BoardsCard, "1. Page 1" ).Bounds.Center;

        s
            .Press( first.X, first.Y, Modifiers.Shift )
            .Release( Modifiers.Shift );

        Assert.Equal( "Page 1", s.Scene.Name );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.True( Card( s, "1. Page 1" )
            .Checked );

        var second = Node( s, TestNodeNames.BoardsCard, "2. Page 2" ).Bounds.Center;

        s
            .Press( second.X, second.Y )
            .Release( );

        Assert.Equal( "Page 2", s.Scene.Name );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    /// <summary>+ Page on a board without pages gives it exactly one, shown, as on any other board.</summary>
    [Fact]
    public void NewPageAddsOnePageToTheBoardBrowsedAndShowsIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Down )
            .Key( TestKeys.Down );

        Assert.Equal( ["+ New page"], Cards( s ) );

        s
            .Key( TestKeys.Tab )
            .Key( TestKeys.Enter );

        Assert.Single( s.Session.Document.PagesOf( BoardId.Blackboard ) );
        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
        Assert.Equal( ["1. Page 1", "+ New page"], Cards( s ) );
    }

    [Fact]
    public void NewPageAtThePageLimitChangesNothingAndSaysWhy( )
    {
        var s = Scenario.Start( );
        while ( !DocumentEdits.Full( s.Session.Document ) )
        {
            s.Command( CommandNames.NewScene );
        }

        var before = s.Session;
        s
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.End )
            .Key( TestKeys.Up )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Enter );

        Assert.Same( before, s.Session );
        Assert.False( Card( s, "Page limit of 100 reached" )
            .Enabled );
    }

    [Fact]
    public void NewBoardOffersTheBoardsToStartAndOpensTheOneChosenOverThePanel( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.End )
            .Key( TestKeys.Enter );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        var graph = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "Graph paper" } ).Bounds.Center;

        s
            .Press( graph.X, graph.Y )
            .Release( );

        Assert.Equal( "Graph paper", s.Session.Document.ActiveBoard.Name );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        Assert.Equal( "Graph paper", Browsed( s ) );
        Assert.Equal( "Graph paper", Focused( s, TestNodeNames.BoardsBoard ) );
    }

    /// <summary>Every word must be in a page's board name and its own, so "white budget" finds Budget on Whiteboard and nothing else.</summary>
    [Fact]
    public void TypingFiltersByBoardAndPageNameAndEscapeClearsItThenCloses( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.RenameScene, "Budget" )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.RenameScene, "Budget" )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.RenameScene, "Notes" )
            .Command( CommandNames.ToggleSceneList );

        s.Text( "white budget" );

        Assert.Equal( ["Whiteboard"], Boards( s ) );
        Assert.Equal( ["1. Budget"], Cards( s ) );
        s.Key( TestKeys.Escape );
        Assert.Equal( ["1. Budget", "2. Notes", "+ New page"], Cards( s ) );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    /// <summary>The panel takes the keys while open, so a tool's letter filters instead of changing the tool; its own keys close it.</summary>
    [Theory]
    [InlineData( TestKeys.F3 )]
    [InlineData( "Ctrl+Shift+B" )]
    public void LettersFilterInsteadOfReachingToolsAndItsKeysCloseIt( string chord )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList );

        var tool = s.Session.Tools.CurrentTool;

        s.Key( TestKeys.R, text: "r" );

        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.Equal( "Filter: r", Header( s )
            .Detail );

        s.Key( chord );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void AdoptingAnotherSessionClosesIt( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true ) );
        s.Command( CommandNames.OpenSessionPanel );
        var open = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Open…" } ).Bounds.Center;

        s
            .Press( open.X, open.Y )
            .Release( )
            .Command( CommandNames.ToggleSceneList );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        var other = Session.Create( );

        s.Complete( s
            .Effects.OfType<SessionFileRequest>( )
            .Last( ), new SessionFileResolved( other, true, true, "Opened" ) );

        Assert.Same( other, s.Session );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void TheWheelScrollsThePagesApartFromTheBoards( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        for ( var page = 1; page < 30; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        s
            .Command( CommandNames.ToggleSceneList )
            .Advance( 150 )
            .Key( TestKeys.Home );

        var first = Cards( s )[0];
        var boards = Boards( s );
        var center = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.BoardsCard ).Bounds.Center;

        s.Send( new Scrolled( 1, center, ScrollAxis.Vertical, -1, ScrollSource.Wheel, Modifiers.None ) );

        Assert.NotEqual( first, Cards( s )[0] );
        Assert.Equal( boards, Boards( s ) );
    }

    /// <summary>On an output narrower than 720 the boards sit above the pages; on a wider one, beside them.</summary>
    [Theory]
    [InlineData( 640, 480, true )]
    [InlineData( 1280, 800, false )]
    public void TheBoardsSitAboveThePagesOnANarrowOutputAndBesideThemOtherwise( float width, float height, bool stacked )
    {
        var s = Scenario
            .Start( size: new( width, height ) )
            .Command( CommandNames.ToggleSceneList );

        var board = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.BoardsBoard ).Bounds;

        var card = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.BoardsCard ).Bounds;

        var panel = s
            .App.Build( )
            .Single( node => node.Key.Owner == "boards:panel" ).Bounds;

        Assert.Equal( stacked, card.Top >= board.Bottom );
        Assert.Equal( !stacked, card.Left >= board.Right );
        Assert.True( panel.Contains( card.Center ) && card.Bottom <= panel.Bottom );
    }

    /// <summary>On an output too short for pictures the cards keep their names and nothing fails to draw.</summary>
    [Fact]
    public void AShortNarrowOutputStillShowsThePanel( )
    {
        var s = Scenario
            .Start( size: new( 640, 300 ) )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        Assert.Equal( "2. Page 2", Focused( s, TestNodeNames.BoardsCard ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "boards:picture" && node.Bounds.Width <= 0 );
    }

    /// <summary>On an output too short for pictures the panel keeps a row of page names that can still be clicked.</summary>
    [Fact]
    public void AShortOutputStillHasPagesToClick( )
    {
        var s = Scenario
            .Start( size: new( 640, 300 ) )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList )
            .Advance( 150 );

        var panel = s
            .App.Build( )
            .Single( node => node.Key.Owner == "boards:panel" ).Bounds;

        var cards = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.BoardsCard )
            .ToArray( );

        Assert.NotEmpty( cards );
        Assert.All( cards, card => Assert.True( card.Bounds is { Width: > 40, Height: >= 22 } && panel.Contains( card.Bounds.Center ) ) );
        var second = Node( s, TestNodeNames.BoardsCard, "2. Page 2" ).Bounds.Center;

        s
            .Press( second.X, second.Y )
            .Release( );

        Assert.Equal( "Page 2", s.Scene.Name );
    }

    /// <summary>A smaller output, with fewer cards in a row, still shows the focused one.</summary>
    [Fact]
    public void TheFocusedCardStaysInViewWhenTheOutputShrinks( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        for ( var page = 1; page < 30; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        s
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Home )
            .Key( TestKeys.Down )
            .Key( TestKeys.Down )
            .Key( TestKeys.Down );

        var focused = Focused( s, TestNodeNames.BoardsCard );

        s.App.ResizeViewport( new( 800, 600 ) );

        Assert.Equal( focused, Focused( s, TestNodeNames.BoardsCard ) );
    }

    /// <summary>A change within a page, such as its name, leaves the boards where the wheel scrolled them.</summary>
    [Fact]
    public void AChangeWithinAPageLeavesTheScrolledBoardsAlone( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        for ( var board = 0; board < 18; board++ )
        {
            s.Command( CommandNames.NewBoard );
        }

        // On the live desktop's board, the first listed, scrolled out of sight below the others.
        s
            .Command( CommandNames.ReturnToTransparent )
            .Command( CommandNames.ToggleSceneList )
            .Advance( 150 );

        var boards = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.BoardsBoard );

        s.Send( new Scrolled( 1, boards.Bounds.Center, ScrollAxis.Vertical, -10, ScrollSource.Wheel, Modifiers.None ) );
        var first = Boards( s )[0];
        Assert.DoesNotContain( "Transparent", Boards( s ) );

        s.Command( CommandNames.RenameScene, "Renamed" );

        Assert.Equal( first, Boards( s )[0] );
        Assert.Contains( "1. Renamed", Cards( s ) );
    }
}
