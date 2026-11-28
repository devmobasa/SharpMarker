using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DuplicateBoardTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DuplicationCommitsExistingTextBeforeCopyingOrLeavingItsBoard( bool otherBoard )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "boards.duplicate-board" ), ["Ctrl+Alt+J"] ) };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "Original" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.EditSelectionText )
            .Key( TestKeys.End )
            .Text( " edited" );

        var original = s.Scene.Id;
        Assert.NotNull( s.App.Router.TextInput );
        if ( otherBoard )
        {
            s.Command( CommandNames.DuplicateBoard, BoardId.Blackboard );
        }
        else
        {
            s.Key( TestKeys.CtrlAltJ );
        }

        var source = s.Session.Document.Scenes.Single( page => page.Id == original );
        Assert.Equal( "Original edited", Assert.IsType<TextShape>( Assert.Single( source.Shapes ) )
            .Text );

        Assert.Null( s.App.Router.TextInput );
        Assert.Equal( 2, s.Session.Histories[original].Undo.Length );
        if ( !otherBoard )
        {
            Assert.Equal( "Original edited", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
                .Text );

            Assert.Equal( 0, s.UndoCount );
        }
    }

    [Fact]
    public void DuplicatingKeepsTypedTextAndShowsAnIndependentCopyWithoutAddingPageUndo( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "Keep this draft" );

        var original = s.Scene.Id;
        s.Command( CommandNames.DuplicateBoard );
        var copy = s.Session.Document.ActiveBoard;
        Assert.Equal( "Whiteboard (copy)", copy.Name );
        Assert.Equal( 2, s.Session.Document.Boards.IndexOf( copy ) );
        Assert.Equal( 2, s
            .Session.Document.PagesOf( copy.Id )
            .Count( ) );

        Assert.Equal( "Keep this draft", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        Assert.Equal( "Keep this draft", Assert.IsType<TextShape>( Assert.Single( s.Session.Document.Scenes.Single( page => page.Id == original )
                .Shapes ) )
            .Text );

        Assert.Null( s.App.Router.TextInput );
        Assert.Equal( 0, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( copy.Id, s.Session.Document.ActiveBoard.Id );
        Assert.Equal( "Nothing to undo", s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( "palette" )]
    [InlineData( "board-menu" )]
    [InlineData( "panel-menu" )]
    public void EveryEntryPointRunsTheSameBoardCommand( string path )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleWhiteboard );

        if ( path == "palette" )
        {
            s
                .Command( CommandNames.OpenCommandPalette )
                .Text( "Duplicate board" )
                .Key( TestKeys.Enter );
        }
        else if ( path == "board-menu" )
        {
            s
                .Press( 1100, 500, button: MouseButton.Right )
                .Release( button: MouseButton.Right );

            Click( s, "Board" );
            Click( s, "Duplicate board" );
        }
        else
        {
            s
                .Command( CommandNames.ToggleSceneList )
                .Key( TestKeys.Tab )
                .Key( TestKeys.Menu );

            Click( s, "Duplicate board" );
            Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        }

        Assert.Equal( 4, s.Session.Document.Boards.Length );
        Assert.Equal( "Whiteboard (copy)", s.Session.Document.ActiveBoard.Name );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void APanelMenuCanDuplicateABrowsedBoardThatIsNotShown( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ReturnToTransparent )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Down )
            .Key( TestKeys.Menu );

        Click( s, "Duplicate board" );
        Assert.Equal( "Whiteboard (copy)", s.Session.Document.ActiveBoard.Name );
        Assert.Equal( 2, s.Session.Document.Boards.IndexOf( s.Session.Document.ActiveBoard ) );
    }

    [Theory]
    [InlineData( false, "The live desktop's board cannot be duplicated" )]
    [InlineData( true, "Board limit of 3 reached" )]
    public void RefusalsExplainTheReasonAndLeaveTheSessionAlone( bool board, string reason )
    {
        var s = Scenario.Start( new AppConfig { Boards = new( ) { MaxCount = 3 } } );
        if ( board )
        {
            s.Command( CommandNames.ToggleWhiteboard );
        }

        var session = s.Session;
        Assert.False( s.App.Availability( CommandNames.DuplicateBoard )
            .Available );

        s.Command( CommandNames.DuplicateBoard );
        Assert.Equal( reason, s.App.State.Notices.Text );
        Assert.Same( session, s.Session );
    }

    [Fact]
    public void AForegroundOperationRefusesDuplicationBeforeAnythingChanges( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.SaveCanvasPng );

        var session = s.Session;
        s.Command( CommandNames.DuplicateBoard );
        Assert.Same( session, s.Session );
        Assert.Equal( "Finish the current operation first", s.App.State.Notices.Text );
    }

    [Fact]
    public void DisabledSessionSavingStillAllowsDuplicationAndDoesNotRequestAWritingEffect( )
    {
        var s = Scenario
            .Start( new AppConfig { Session = new( ) { Save = false } } )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.DuplicateBoard );

        Assert.Equal( "Whiteboard (copy)", s.Session.Document.ActiveBoard.Name );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveSession );
        Assert.Equal( ["Ctrl+Shift+D"], s.App.Commands.Get( CommandNames.DuplicateBoard )
            .Specification.DefaultBindings );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void ABoardLimitRefusalKeepsTheTextDraftEditable( bool keyboard, bool existing )
    {
        var config = new AppConfig { Boards = new( ) { MaxCount = 3 } };
        config = config with { Keybindings = config.Keybindings.SetItem( new( "boards.duplicate-board" ), ["Ctrl+Alt+J"] ) };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "Still typing" );

        if ( existing )
        {
            s
                .Key( TestKeys.Enter )
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects )
                .Command( CommandNames.EditSelectionText )
                .Key( TestKeys.End );
        }

        var session = s.Session;
        if ( keyboard )
        {
            s.Key( TestKeys.CtrlAltJ );
        }
        else
        {
            s.Command( CommandNames.DuplicateBoard );
        }

        Assert.Same( session, s.Session );
        Assert.NotNull( s.App.Router.TextInput );
        Assert.Equal( "Board limit of 3 reached", s.App.State.Notices.Text );
        s
            .Text( " safely" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Still typing safely", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void AnUnfinishedPolygonIsRefusedAndCanStillBeCompleted( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 300 )
            .Release( )
            .Advance( 500 )
            .Press( 450, 300 )
            .Release( )
            .Advance( 500 )
            .Press( 450, 450 )
            .Release( );

        var session = s.Session;
        s.Command( CommandNames.DuplicateBoard );
        Assert.Same( session, s.Session );
        Assert.Equal( "Finish the polygon first", s.App.State.Notices.Text );
        s.Key( TestKeys.Enter );
        Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 1, s.UndoCount );
    }

    private static void Click( Scenario s, string label )
    {
        var row = s
            .App.Build( )
            .First( node => node.Payload is WidgetVisual widget && widget.Label.StartsWith( label, StringComparison.Ordinal ) );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );
    }
}
