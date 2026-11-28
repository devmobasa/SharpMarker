using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.BoardsPanelTests;

namespace SharpMarker.Interaction.Tests;

public sealed partial class BoardsPanelDragTests
{
    /// <summary>A board put in another place keeps the focus, even when the wheel took it elsewhere: Delete after asks about that board.</summary>
    [Fact]
    public void ABoardReorderedKeepsTheFocusThroughTheWheel( )
    {
        var s = Scenario.Start( );
        for ( var board = 0; board < 12; board++ )
        {
            s.Command( CommandNames.NewBoard );
        }

        s
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.End );

        Hold( s, Node( s, TestNodeNames.BoardsBoard, "Blackboard" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) )
            .Scroll( 6 );

        var lit = s
            .App.Build( )
            .SingleOrDefault( node => node.Key.Owner == TestNodeNames.BoardsBoard && node.Payload is WidgetVisual { Pressed: true } );

        s
            .Release( )
            .Key( TestKeys.Delete );

        Assert.NotEqual( "Whiteboard", (( WidgetVisual? ) lit?.Payload)?.Label );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "Delete Blackboard" } );
    }

    /// <summary>A release over the page put in place of the one pressed, gone under the press, opens nothing.</summary>
    [Fact]
    public void AReleaseOverThePageInPlaceOfTheOnePressedOpensNothing( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList );

        var card = Node( s, TestNodeNames.BoardsCard, "2. Page 2" ).Bounds.Center;

        s
            .Press( card.X, card.Y )
            .Key( TestKeys.Delete )
            .Move( card.X + 7, card.Y )
            .Release( );

        Assert.Equal( "Page 1", s.Scene.Name );
    }

    /// <summary>With both Alt keys held, letting go of one still copies; letting go of both moves.</summary>
    [Fact]
    public void LettingGoOfOneOfTwoAltKeysStillCopies( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        Hold( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) );

        s
            .Send( new KeyEvent( 0, ( KeyCode ) 0xffe9, "", true, false, Modifiers.None ) )
            .Send( new KeyEvent( 0, ( KeyCode ) 0xffea, "", true, false, Modifiers.Alt ) )
            .Send( new KeyEvent( 0, ( KeyCode ) 0xffe9, "", false, false, Modifiers.Alt ) );

        Assert.Equal( "Copy Page 2 to Whiteboard", Footer( s ) );
        s.Send( new KeyEvent( 0, ( KeyCode ) 0xffea, "", false, false, Modifiers.Alt ) );
        Assert.Equal( "Move Page 2 to Whiteboard · Alt copies", Footer( s ) );
    }

    [Fact]
    public void CancelingTheLastAltHoldEndsCopyModeWithoutDroppingThePage( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        var before = s.Session.Document;
        Hold( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) )
            .Send( new KeyEvent( 0, AltKeys.Left, "", true, false, Modifiers.Alt ) )
            .Send( new KeyEvent( 0, AltKeys.Right, "", true, false, Modifiers.Alt ) );

        Assert.Equal( "Copy Page 2 to Whiteboard", Footer( s ) );
        s.Send( new KeyHoldCanceled( 0, AltKeys.Left ) );
        Assert.Equal( "Copy Page 2 to Whiteboard", Footer( s ) );

        s.Send( new KeyHoldCanceled( 0, AltKeys.Right ) );
        Assert.Equal( "Move Page 2 to Whiteboard · Alt copies", Footer( s ) );
        Assert.Same( before, s.Session.Document );

        s.Release( Modifiers.Alt );

        Assert.Single( s.Session.Document.PagesOf( BoardId.Overlay ) );
        Assert.Single( s.Session.Document.PagesOf( BoardId.Whiteboard ) );
    }

    /// <summary>An Alt key let go while a menu over the panel took the key is let go for a drag after too: letting go of the other moves.</summary>
    [Fact]
    public void AnAltLetGoInAMenuIsLetGoForADragAfter( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        var card = Node( s, TestNodeNames.BoardsCard, "2. Page 2" ).Bounds.Center;

        s.Send( new KeyEvent( 0, ( KeyCode ) 0xffe9, "", true, false, Modifiers.None ) );
        s
            .Press( card.X, card.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        s
            .Send( new KeyEvent( 0, ( KeyCode ) 0xffe9, "", false, false, Modifiers.Alt ) )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );

        Hold( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) )
            .Send( new KeyEvent( 0, ( KeyCode ) 0xffea, "", true, false, Modifiers.None ) );

        Assert.Equal( "Copy Page 2 to Whiteboard", Footer( s ) );
        s.Send( new KeyEvent( 0, ( KeyCode ) 0xffea, "", false, false, Modifiers.Alt ) );

        Assert.Equal( "Move Page 2 to Whiteboard · Alt copies", Footer( s ) );
    }

    /// <summary>
    /// Letting go does what the footer said, even when an Alt key held across a change of keyboard focus leaves the button's modifiers saying
    /// otherwise: here Move, so the page moves.
    /// </summary>
    [Fact]
    public void LettingGoDoesWhatTheFooterSaid( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        s
            .Send( new KeyEvent( 0, ( KeyCode ) 0xffe9, "", true, false, Modifiers.None ) )
            .Send( new FocusChanged( 0, true, false, false ) )
            .Send( new FocusChanged( 0, true, false, true ) );

        Hold( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ), Modifiers.Alt )
            .Send( new KeyEvent( 0, ( KeyCode ) 0xffea, "", true, false, Modifiers.Alt ) )
            .Send( new KeyEvent( 0, ( KeyCode ) 0xffea, "", false, false, Modifiers.Alt ) );

        Assert.Equal( "Move Page 2 to Whiteboard · Alt copies", Footer( s ) );
        s.Release( Modifiers.Alt );

        Assert.Single( s.Session.Document.PagesOf( BoardId.Overlay ) );
        Assert.Single( s.Session.Document.PagesOf( BoardId.Whiteboard ) );
    }

    /// <summary>A shift past the end of the boards beside it, or of its board's pages, is refused as the step past the end is.</summary>
    [Fact]
    public void AShiftPastTheEndIsRefused( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene );

        var first = s
            .Session.Document.PagesOf( BoardId.Overlay )
            .First( ).Id;

        Assert.True( s.App.Availability( CommandNames.MoveBoardLater, new BoardShift( BoardId.Overlay, 2 ) )
            .Available );

        Assert.Equal( "Already the last board", s.App.Availability( CommandNames.MoveBoardLater, new BoardShift( BoardId.Overlay, 3 ) )
            .Text );

        Assert.True( s.App.Availability( CommandNames.MoveSceneLater, new PageShift( first, 1 ) )
            .Available );

        Assert.Equal( "Already at the last page", s.App.Availability( CommandNames.MoveSceneLater, new PageShift( first, 2 ) )
            .Text );

        Assert.Equal( "Already the first board", s.App.Availability( CommandNames.MoveBoardEarlier, new BoardShift( BoardId.Blackboard, 3 ) )
            .Text );
    }

    /// <summary>Presses <paramref name="from"/> and moves onto <paramref name="to"/> in steps, so the press becomes a drag on the way.</summary>
    private static Scenario Hold( Scenario s, DisplayNode from, DisplayNode to, Modifiers mods = Modifiers.None )
    {
        var start = from.Bounds.Center;
        var end = to.Bounds.Center;
        s.Press( start.X, start.Y );
        for ( var step = 1; step <= 4; step++ )
        {
            s.Move( start.X + (end.X - start.X) * step / 4, start.Y + (end.Y - start.Y) * step / 4, mods );
        }

        return s;
    }

    private static void Drag( Scenario s, DisplayNode from, DisplayNode to ) => Hold( s, from, to )
        .Release( );

    private static string Footer( Scenario s ) => (( WidgetVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == "boards:footer" )
        .Payload).Label;
}
