using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber's Space+drag: a whiteboard or blackboard moves at any zoom, and each keeps where it was moved to.</summary>
public sealed class BoardMoveTests
{
    private static Scenario Drag( Scenario s, float fromX, float fromY, float toX, float toY ) =>
        s
            .Key( TestKeys.Space )
            .Press( fromX, fromY )
            .Move( (fromX + toX) / 2, (fromY + toY) / 2 )
            .Move( toX, toY )
            .Release( )
            .Key( TestKeys.Space, pressed: false );

    private static Vector2 Offset( Scenario s ) => s.App.State.Viewport.Offset;

    [Fact]
    public void SpaceDragMovesAWhiteboardAt100PercentAndDrawsNothing( )
    {
        var s = Drag( Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard ), 400, 300, 300, 250 );

        Assert.Equal( new Vector2( 100, 50 ), Offset( s ) );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( new Point2( 500, 350 ), s.App.State.Viewport.ToScene( new( 400, 300 ) ) );

        s
            .Press( 400, 300 )
            .Move( 450, 300 )
            .Release( );

        var stroke = s.Scene.Shapes.Single( );
        Assert.InRange( s.App.State.Kinds.WorldBounds( stroke, s.App.State.ShapeContext )
            .Left, 490, 505 );
    }

    [Fact]
    public void TheHandShowsWhileSpaceIsHeldAndGrabsWhileDragging( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleBlackboard )
            .Move( 400, 300 )
            .Key( TestKeys.Space );

        Assert.Equal( "grab", s
            .Effects.OfType<SetCursor>( )
            .Last( )
            .Shape );

        s
            .Press( 400, 300 )
            .Move( 380, 300 );

        Assert.Equal( "grabbing", s
            .Effects.OfType<SetCursor>( )
            .Last( )
            .Shape );

        s
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        Assert.Equal( "crosshair", s
            .Effects.OfType<SetCursor>( )
            .Last( )
            .Shape );
    }

    [Fact]
    public void TheTransparentOverlayAndImageScenesNeverMove( )
    {
        var s = Drag( Scenario.Start( ), 400, 300, 300, 250 );

        Assert.Equal( default, Offset( s ) );
        Assert.Single( s.Scene.Shapes );
        Assert.Equal( "The board is where it started", s.Command( CommandNames.ResetCanvasPosition )
            .App.State.Notices.Text );
    }

    [Fact]
    public void ReleasingSpaceEndsTheMove( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.Space )
            .Press( 400, 300 )
            .Move( 380, 300 )
            .Key( TestKeys.Space, pressed: false )
            .Move( 300, 300 )
            .Release( );

        Assert.Equal( new Vector2( 20, 0 ), Offset( s ) );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void CancelingTheSpaceHoldEndsTheMoveBeforePointerRelease( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.Space )
            .Press( 400, 300 )
            .Move( 380, 300 );

        var moved = new Vector2( 20, 0 );
        Assert.Equal( moved, Offset( s ) );

        s
            .Send( new KeyHoldCanceled( 0, KeyCode.Space ) )
            .Move( 300, 300 );

        Assert.Equal( moved, Offset( s ) );
        s.Release( );
        Assert.Equal( moved, Offset( s ) );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ASpaceShortcutKeepsItsKey( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.text" ), ["Space"] ) };
        var s = Drag( Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard ), 400, 300, 300, 250 );

        Assert.Equal( default, Offset( s ) );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );

        // Held until it repeats: Text does not repeat, but its key stays Text's and the drag still moves nothing.
        var held = Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.Space )
            .Key( TestKeys.Space, repeat: true )
            .Press( 400, 300 )
            .Move( 350, 300 )
            .Move( 300, 250 );

        Assert.Equal( default, Offset( held ) );
        Assert.Equal( Tool.Text, held.Session.Tools.CurrentTool );
    }

    [Fact]
    public void EachBoardKeepsWhereItWasMovedToWhileOtherScenesStartFromTheirStart( )
    {
        var s = Drag( Scenario
                .Start( )
                .Command( CommandNames.ToggleWhiteboard ), 400, 300, 340, 300 )
            .Command( CommandNames.NewScene );

        Assert.Equal( default, Offset( s ) );
        s.Command( CommandNames.PreviousScene );
        Assert.Equal( new Vector2( 60, 0 ), Offset( s ) );

        // Another board starts from its start; its key pressed again goes back to the board before, at the page it was on.
        s.Command( CommandNames.ToggleBlackboard );
        Assert.Equal( default, Offset( s ) );
        s.Command( CommandNames.ToggleBlackboard );
        Assert.Equal( new Vector2( 60, 0 ), Offset( s ) );

        s.Command( CommandNames.ReturnToTransparent );
        Assert.Equal( default, Offset( s ) );
        s.Command( CommandNames.ToggleWhiteboard );
        Assert.Equal( new Vector2( 60, 0 ), Offset( s ) );
    }

    [Fact]
    public void ResetCanvasPositionBringsTheBoardBack( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ResetCanvasPosition );

        Assert.Equal( "The board is where it started", s.App.State.Notices.Text );

        Drag( s, 400, 300, 300, 300 )
            .Command( CommandNames.ResetCanvasPosition );

        Assert.Equal( default, Offset( s ) );
        Assert.Equal( "Canvas position reset", s.App.State.Notices.Text );
        s
            .Command( CommandNames.NextScene )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene );

        Assert.Equal( default, Offset( s ) );
    }

    [Fact]
    public void TheZoomMagnifiesTheMovedBoardWhereItIsAndLeavingItKeepsTheBoardThere( )
    {
        var s = Drag( Scenario
                .Start( )
                .Command( CommandNames.ToggleWhiteboard ), 400, 300, 300, 250 )
            .Move( 200, 100 );

        var under = s.App.State.Viewport.ToScene( new( 200, 100 ) );

        s.Command( CommandNames.ZoomIn );
        Assert.True( s.App.State.Viewport.Zoom > 1 );
        Assert.Equal( under.X, s.App.State.Viewport.ToScene( new( 200, 100 ) )
            .X, 3 );

        Assert.Equal( under.Y, s.App.State.Viewport.ToScene( new( 200, 100 ) )
            .Y, 3 );

        Assert.DoesNotContain( s.Effects, effect => effect is CaptureBackground );

        s.Key( TestKeys.Escape );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Equal( new Vector2( 100, 50 ), Offset( s ) );
    }

    [Fact]
    public void WhileZoomedTheBoardMovesWithThePointer( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ZoomIn );

        var zoom = s.App.State.Viewport.Zoom;
        var before = s.App.State.Viewport.ToScene( new( 300, 300 ) );

        Drag( s, 300, 300, 420, 300 );

        Assert.Equal( new Vector2( -120 / zoom, 0 ), Offset( s ) );
        var after = s.App.State.Viewport.ToScreen( before );
        Assert.Equal( 420, after.X, 2 );
    }

    [Fact]
    public void ABoardMoveCanBeCanceledByLosingFocus( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.Space )
            .Press( 400, 300 )
            .Move( 380, 300 )
            .Send( new FocusChanged( 0, true, true, false ) )
            .Move( 300, 300 )
            .Release( );

        Assert.Equal( new Vector2( 20, 0 ), Offset( s ) );
        Assert.False( s.App.Router.Captured is not null );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ASpaceReleaseTheRadialMenuKeptLeavesNoClaimForALaterSpaceShortcut( bool whileOpen )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.text" ), ["Ctrl+Space"] ) };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Move( 400, 300 )
            .Key( TestKeys.Space )
            .Command( CommandNames.ToggleRadialMenu )
            .Key( TestKeys.Space, pressed: false );

        if ( !whileOpen )
        {
            s.Key( TestKeys.Escape );
        }

        // While open, the menu closes and passes the shortcut on, so the canvas never sees this Space.
        s.Key( "Ctrl+Space" );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        s
            .Press( 400, 300 )
            .Move( 350, 300 )
            .Move( 300, 250 );

        Assert.Equal( default, Offset( s ) );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
    }

    /// <summary>
    /// Where a page was moved to is the session's once the move ends, not at every step of it, so a session opened again shows its board
    /// there.
    /// </summary>
    [Fact]
    public void AMovedPageKeepsItsPlaceInTheSessionAndOpensThereAgain( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard );

        var page = s.Scene.Id;
        s
            .Key( TestKeys.Space )
            .Press( 400, 300 )
            .Move( 370, 300 )
            .Move( 340, 300 );

        Assert.Empty( s.Session.PageOffsets );

        s
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        Assert.Equal( new Vector2( 60, 0 ), s.Session.PageOffsets[page] );

        var reopened = Scenario.Start( session: s.Session );
        Assert.Equal( new Vector2( 60, 0 ), Offset( reopened ) );
        reopened.Command( CommandNames.ResetCanvasPosition );
        Assert.Empty( reopened.Session.PageOffsets );
    }

    /// <summary>A page moved onto the live desktop, where it cannot move, keeps where it was moved to for when it is a board's again.</summary>
    [Fact]
    public void APageOnTheLiveDesktopKeepsWhereItWasMovedTo( )
    {
        var s = Drag( Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard ), 400, 300, 340, 300 );

        var page = s.Scene.Id;

        s.Effects.AddRange( s.App.Execute( CommandNames.MovePageToBoard, BoardId.Overlay )
            .Effects );

        Assert.Equal( (page, BoardId.Overlay), (s.Scene.Id, s.Scene.Board) );
        s.App.SettleView( );
        Assert.Equal( new Vector2( 60, 0 ), s.Session.PageOffsets[page] );

        s.Effects.AddRange( s.App.Execute( CommandNames.MovePageToBoard, BoardId.Whiteboard )
            .Effects );

        Assert.Equal( new Vector2( 60, 0 ), Offset( s ) );
    }

    [Fact]
    public void ASavedCopyStartsWhereTheBoardsWereAndThenKeepsItsOwn( )
    {
        var s = Drag( Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard ), 400, 300, 340, 300 );

        s.App.ConfigureSessions( new( "A", FileOperationsAvailable: true ) );
        var a = s.Session;

        // Save As goes on with the same pages as a session of its own, where they were moved to included, read back as a new document.
        var b = ReadBack( a with { Info = a.Info with { Id = Guid.CreateVersion7( ), Name = "B" } } );
        Adopt( s, b, "Save As…" );
        Assert.Equal( new Vector2( 60, 0 ), Offset( s ) );
        s.Command( CommandNames.ResetCanvasPosition );
        Assert.Equal( default, Offset( s ) );
        Assert.Empty( s.Session.PageOffsets );
        var reset = s.Session;

        // Opening A again shows its board where it was in A, and opening B again where B left it.
        Adopt( s, ReadBack( a ), "Open…" );
        Assert.Equal( new Vector2( 60, 0 ), Offset( s ) );
        Adopt( s, ReadBack( reset ), "Open…" );
        Assert.Equal( default, Offset( s ) );
    }

    private static Session ReadBack( Session session ) => session with { Document = session.Document with { Scenes = session.Document.Scenes } };

    private static void Adopt( Scenario s, Session session, string action )
    {
        s.Command( CommandNames.OpenSessionPanel );
        var row = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual visual && visual.Label == action );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        if ( action == "Save As…" )
        {
            s
                .Text( session.Info.Name )
                .Key( TestKeys.Enter );
        }

        s.Complete( s
            .Effects.OfType<SessionFileRequest>( )
            .Last( ), new SessionFileResolved( session, true, true, "Done" ) );

        Assert.Same( session, s.Session );
    }

    [Fact]
    public void AnImageSceneImportedFromAMovedBoardFitsTheOutput( )
    {
        var s = Drag( Scenario
                .Start( )
                .Command( CommandNames.ToggleWhiteboard ), 400, 300, 300, 300 )
            .Command( CommandNames.ImportImageScene );

        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 40, 20, 3 );
        s.Complete( s
            .Effects.OfType<OpenFileDialog>( )
            .Last( )
            .Operation, OperationCompletion.Of( new ImportedImage( asset, new byte[] { 1 }, "Imported" ) ) );

        Assert.Equal( new ImageBackground( asset.Id ) { Frame = new( 0, 100, 800, 500 ) }, s.Scene.Background );
        Assert.Equal( default, Offset( s ) );
    }

    [Fact]
    public void TheBoardReachesNoFurtherThanAMillionPixels( )
    {
        var viewport = new Viewport( new( 800, 600 ) ).MoveBoard( new( -3_000_000, 5_000_000 ) );

        Assert.Equal( new Vector2( Viewport.MaxOffset, -Viewport.MaxOffset ), viewport.Offset );
        Assert.Equal( viewport.Offset, viewport.Reset( )
            .Offset );
    }
}
