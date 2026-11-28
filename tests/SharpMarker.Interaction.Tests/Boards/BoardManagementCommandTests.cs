using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Boards managed from keys, the palette's commands and the canvas menu: added, named, pinned, deleted, restored and stepped through.</summary>
public sealed class BoardManagementCommandTests
{
    /// <summary>Ctrl+Shift+N adds a board after the shown one and opens it at its first page; the status line names it.</summary>
    [Fact]
    public void CtrlShiftNAddsABoardAndOpensIt( )
    {
        var s = Scenario.Start( );

        s.Key( "Ctrl+Shift+N" );

        Assert.Equal( (new BoardId( "board-1" ), "Page 1"), (s.Scene.Board, s.Scene.Name) );
        Assert.Equal( "Board 1", s.Session.Document.ActiveBoard.Name );
        Assert.StartsWith( "Board 1 · ", Status( s ) );
    }

    /// <summary>New board in the menu starts a board as Whiteboard, Blackboard, Graph paper or Blueprint, named after it and numbered after.</summary>
    [Fact]
    public void NewBoardInTheMenuStartsABoardAsOneOfTheDefinitions( )
    {
        var s = Menu( );
        Click( s, "Board" );
        Click( s, "New board" );
        var offered = Rows( s )
            .Where( row => row.Look != SharpMarker.Interaction.Widgets.WidgetLook.Back )
            .Select( row => row.Label );

        Assert.Equal( ["Whiteboard", "Blackboard", "Graph paper", "Blueprint"], offered );

        Click( s, "Graph paper" );
        Open( s );
        Click( s, "Board" );
        Click( s, "New board" );
        Click( s, "Blueprint" );

        var blueprint = s.Session.Document.ActiveBoard;
        Assert.Equal( ("Blueprint", BoardColors.Blueprint, PaperKind.Grid), (blueprint.Name, blueprint.Look.Color, blueprint.Look.Paper.Kind) );
        Assert.Equal( blueprint.Id, s.Scene.Board );
        var graph = s.Session.Document.Boards.Single( board => board.Name == "Graph paper" );
        Assert.Equal( new Paper( PaperKind.Grid, 24 ), graph.Look.Paper );
        Assert.Equal( DrawingColors.Named( "white" ), s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );

        s.Command( CommandNames.NewBoard, BoardTemplates.GraphPaper );
        Assert.Equal( "Graph paper 2", s.Session.Document.ActiveBoard.Name );
    }

    [Fact]
    public void ABoardIsRenamedThroughItsPromptAndPinnedToTheTop( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlB )
            .Command( CommandNames.RenameBoard )
            .Text( "Chalk" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Chalk", s.Session.Document.ActiveBoard.Name );

        s.Command( CommandNames.PinBoard );

        Assert.True( s.Session.Document.ActiveBoard.Pinned );
        Assert.Equal( BoardId.Blackboard, s
            .Session.Document.ListedBoards( )
            .First( )
            .Id );

        Assert.Equal( "Pinned Chalk", s.App.State.Notices.Text );
    }

    /// <summary>A deleted board takes its pages to the bin and the live desktop shows; restoring brings it back as it was.</summary>
    [Fact]
    public void ADeletedBoardIsRestoredWithItsPages( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlW )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        var page = s.Scene;

        s.Command( CommandNames.DeleteBoard );
        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        Assert.Contains( s.App.Build( ), node => node is { Key.Owner: "board-deleted:label", Payload: WidgetVisual { Label: "Board deleted: Whiteboard" } } );
        Assert.False( s.App.Availability( CommandNames.DeleteBoard )
            .Available );

        s.Command( CommandNames.RestoreDeletedBoard );
        Assert.Same( page, s.Scene );
        Assert.False( s.App.Availability( CommandNames.RestoreDeletedBoard )
            .Available );
    }

    /// <summary>The previous and next board go round the listed boards, passing by one that would not open.</summary>
    [Fact]
    public void ThePreviousAndNextBoardGoRoundTheListedBoards( )
    {
        var s = Scenario.Start( );

        s.Key( "Ctrl+Shift+Right" );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        s
            .Key( "Ctrl+Shift+Right" )
            .Key( "Ctrl+Shift+Right" );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        s.Key( TestKeys.CtrlShiftLeft );
        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
        s.Command( CommandNames.SwitchBoard2 );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.False( s.App.Availability( CommandNames.SwitchBoard4 )
            .Available );
    }

    /// <summary>At the page limit an empty board does not open, so stepping through the boards passes it by.</summary>
    [Fact]
    public void SteppingThroughTheBoardsPassesByOneThatWouldNotOpen( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlB )
            .Key( TestKeys.CtrlShiftT );

        while ( !DocumentEdits.Full( s.Session.Document ) )
        {
            s.Command( CommandNames.NewScene );
        }

        s.Key( "Ctrl+Shift+Right" );

        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
    }

    /// <summary>The canvas menu's Board lists the boards, the shown one chosen, and opens the one picked.</summary>
    [Fact]
    public void TheMenusBoardListsTheBoardsAndOpensThePickedOne( )
    {
        var s = Menu( );
        Click( s, "Board" );
        var rows = Rows( s );
        Assert.Contains( rows, row => row is { Label: "Transparent", Checked: true } );
        Assert.Contains( rows, row => row is { Label: "Blackboard", Checked: false } );
        Assert.DoesNotContain( rows, row => row.Label ==
                                            s.App.Commands.Get( CommandNames.UseBoardLook )
                                                .Label );

        Click( s, "Blackboard" );

        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
    }

    /// <summary>Pages, Move to board lists the other boards and moves the shown page to the one picked, where it stays shown.</summary>
    [Fact]
    public void TheMenuMovesThePageToAnotherBoard( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        var page = s.Scene.Id;
        Open( s );

        Click( s, "Pages" );
        Click( s, "Move to board" );
        Assert.DoesNotContain( Rows( s ), row => row.Label == "Transparent" );
        Click( s, "Whiteboard" );

        Assert.Equal( (page, BoardId.Whiteboard), (s.Scene.Id, s.Scene.Board) );
        Assert.Single( s.Session.Document.PagesOf( BoardId.Overlay ) );
        Assert.Equal( "Moved Page 1 to Whiteboard", s.App.State.Notices.Text );
    }

    /// <summary>A page that keeps a colour from before boards offers its board's appearance back, in the menu too.</summary>
    [Fact]
    public void APageThatKeepsAColourOffersItsBoardsAppearanceBack( )
    {
        var start = Scenario.Start( );
        var kinds = SharpMarker.Domain.Kinds.KindCatalog.Create( );
        var coloured = DocumentEdits.SetBackground( start.Session, start.Scene.Id, new BoardBackground( new( 9, 9, 9 ) ), kinds ).Value;

        var s = Scenario.Start( session: coloured, size: new( 1280, 800 ) );
        Open( s );
        Click( s, "Board" );

        Click( s, s.App.Commands.Get( CommandNames.UseBoardLook )
            .Label );

        Assert.IsType<InheritBackground>( s.Scene.Background );
        Assert.True( s.App.State.Backdrop.IsLive );
        Assert.False( s.App.Availability( CommandNames.UseBoardLook )
            .Available );
    }

    /// <summary>From Move to board, Left goes back to Pages on the row that opened it, and Right opens it again.</summary>
    [Fact]
    public void LeftAndRightStepBetweenPagesAndMoveToBoard( )
    {
        var s = Menu( );
        Click( s, "Pages" );
        Click( s, "Move to board" );
        Assert.Contains( Rows( s ), row => row.Label == "Whiteboard" );

        s.Key( TestKeys.Left );
        Assert.Contains( Rows( s ), row => row is { Label: "Move to board", Focused: true } );
        s.Key( TestKeys.Right );
        Assert.Contains( Rows( s ), row => row.Label == "Whiteboard" );
        s.Key( TestKeys.Escape );
        Assert.Contains( Rows( s ), row => row.Label ==
                                           s.App.Commands.Get( CommandNames.NewScene )
                                               .Label );
    }

    /// <summary>A picture page cannot go over the live desktop: that row is off, and its reason is the footer's.</summary>
    [Fact]
    public void APictureCannotBeMovedOntoTheLiveDesktop( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        s.PressDefaultKey( CommandNames.PasteImageScene, "Ctrl+Shift+V" );
        var asset = new AssetInfo( new( new string( 'f', 64 ) ), "image/png", 400, 200, 10 );
        s.Complete( s
            .Effects.OfType<ClipboardRead>( )
            .Last( ), new ImportedImage( asset, new byte[] { 1, 2, 3 }, "Pasted image" ) );

        Open( s );
        Click( s, "Pages" );
        Click( s, "Move to board" );

        Assert.Contains( Rows( s ), row => row is { Label: "Transparent", Enabled: false } );
        Assert.Equal( "A picture stays off the live desktop", s.App.Availability( CommandNames.MovePageToBoard, BoardId.Overlay )
            .Text );
    }

    /// <summary>With no other board, Pages offers no moving or copying.</summary>
    [Fact]
    public void WithNoOtherBoardThePageCannotBeMoved( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Key( TestKeys.CtrlW )
            .Command( CommandNames.DeleteBoard )
            .Key( TestKeys.CtrlB )
            .Command( CommandNames.DeleteBoard );

        Open( s );
        Click( s, "Pages" );

        Assert.DoesNotContain( Rows( s ), row => row.Label is "Move to board" or "Copy to board" );
    }

    private static Scenario Menu( ) => Open( Scenario.Start( size: new( 1280, 800 ) ) );

    private static Scenario Open( Scenario s ) => s
        .Press( 300, 200, button: MouseButton.Right )
        .Release( button: MouseButton.Right );

    private static void Click( Scenario s, string label )
    {
        var row = s
            .App.Build( )
            .Last( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual visual && visual.Label == label );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );
    }

    private static List<WidgetVisual> Rows( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key is { Owner: TestNodeNames.MenuRow, Local: >= 1000 } )
            .Select( node => ( WidgetVisual ) node.Payload )
    ];

    private static string Status( Scenario s ) => Assert.Single( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<StatusVisual>( ) ).Text;
}
