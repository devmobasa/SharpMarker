using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ShapeLimitTests
{
    [Fact]
    public void RefusedDuplicateKeepsSelectionAndRepeatSoDeleteStillWorks( )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        Draw( s, 300 );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.NudgeSelectionRight );

        var original = Assert.Single( s.Scene.Shapes );
        var session = s.Session;
        s.Command( CommandNames.DuplicateSelected );

        Assert.Same( session, s.Session );
        Assert.Equal( original.Id, Assert.Single( s.App.State.Selection ) );
        Assert.Equal( original.Id, s.App.State.Primary );
        s.Command( CommandNames.RepeatLastObjectAction );
        Assert.Equal( original.Placement.Origin.X + 1, Assert.Single( s.Scene.Shapes ).Placement.Origin.X );
        s.Command( CommandNames.DeleteSelected );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RefusedPasteOrImageStartsNoRequestAndKeepsSelection( bool imageFile )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        Draw( s, 300 );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        var original = Assert.Single( s.Scene.Shapes );
        var session = s.Session;
        s.Effects.Clear( );
        s.Command( imageFile ? CommandNames.InsertImageObject : CommandNames.PasteShapes );

        Assert.Same( session, s.Session );
        Assert.Equal( original.Id, Assert.Single( s.App.State.Selection ) );
        Assert.DoesNotContain( s.Effects, effect => effect is OperationRequest );
        Assert.Equal( 1, s.App.State.Operations.History.Count );
        Assert.Null( s.App.State.Operations.History[0].Kind );
        Assert.Equal( "Settings", s.App.State.Operations.History[0].First?.Label );
        Assert.Contains( "Shape limit", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( CommandNames.DuplicateScene, false )]
    [InlineData( CommandNames.DuplicateScene, true )]
    [InlineData( CommandNames.DuplicateBoard, false )]
    [InlineData( CommandNames.CopyPageToBoard, true )]
    public void RefusedPageOrBoardCopyKeepsNavigationAndSelection( string command, bool targeted )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.ToggleWhiteboard );
        Draw( s, 300 );
        Draw( s, 500 );
        LowerLimit( s );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        var session = s.Session;
        var selection = s.App.State.Selection;
        object? target = null;
        if ( targeted )
        {
            target = command == CommandNames.CopyPageToBoard ? BoardId.Blackboard : s.Scene.Id;
        }

        s.Command( command, target );

        Assert.Same( session, s.Session );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.Contains( "Shape limit", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterStickyNoteMode )]
    public void RefusedTextOrNoteDoesNotEnterEditing( string command )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        Draw( s, 300 );
        s.Command( command );
        var session = s.Session;
        s.Effects.Clear( );
        s.Press( 500, 400 ).Release( );

        Assert.Same( session, s.Session );
        Assert.Null( s.App.Router.TextInput );
        Assert.DoesNotContain( s.Effects, effect => effect is EnableTextInput { CursorRect: not null } );
        Assert.Contains( "Shape limit", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( CommandNames.NewScene )]
    [InlineData( CommandNames.NewBoard )]
    public void RefusedNewPageOrBoardAtThePageLimitKeepsNavigationAndSelection( string command )
    {
        var s = Scenario.StartCanvas( session: SessionWithFreePages( 0 ) );
        Draw( s, 300 );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        var original = s.Session;
        var selection = s.App.State.Selection;
        s.Command( command );

        Assert.Same( original, s.Session );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.Contains( "limit", s.App.State.Notices.Text, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterStickyNoteMode )]
    public void TextStartedBeforeTheLimitIsLoweredCommitsOnEnter( string command )
    {
        var s = Scenario.StartCanvas( );
        Draw( s, 300 );
        s.Command( command ).Press( 500, 400 ).Release( ).Text( "New text" );
        LowerLimit( s );
        s.Key( "Enter" );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        var text = Assert.IsType<TextShape>( s.Scene.Shapes[^1] );
        Assert.Equal( "New text", text.Text );
        Assert.Equal( command == CommandNames.EnterStickyNoteMode, text.TextStyle.Background is not null );
        Assert.Equal( 2, s.UndoCount );
        Assert.Null( s.App.Router.TextInput );
        Assert.False( s.App.State.StickyNoteArmed );
        AssertNoLimitRefusal( s );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RefusedNewBoardOrTemplateAtTheBoardLimitKeepsNavigationAndSelection( bool template )
    {
        var s = Scenario.StartCanvas( new AppConfig { Boards = new( ) { MaxCount = 3 } } );
        Draw( s, 300 );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        var session = s.Session;
        var selection = s.App.State.Selection;
        s.Command( CommandNames.NewBoard, template ? BoardTemplates.GraphPaper : null );

        Assert.Same( session, s.Session );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.Contains( "limit", s.App.State.Notices.Text, StringComparison.Ordinal );
    }

    /// <summary>
    /// With the Laser or the Spotlight on a left press only points, but a right or middle drag mapped to a drawing tool still draws: it starts
    /// new content, so a full page refuses it as it refuses any other start.
    /// </summary>
    [Theory]
    [InlineData( CommandNames.ToggleLaserPointer, MouseButton.Right )]
    [InlineData( CommandNames.ToggleSpotlight, MouseButton.Middle )]
    public void AMappedDragWithAPresentationPointerOnStillMeetsTheShapeLimit( string pointer, MouseButton button )
    {
        var mapped = new DragButtonConfig { DragTool = DragTool.Rectangle };
        var s = Scenario.StartCanvas( new AppConfig
        {
            Session = new( ) { MaxShapesPerPage = 1 },
            Drawing = new( ) { DragTools = new( ) { Right = mapped, Middle = mapped } }
        } );

        Draw( s, 300 );
        var original = Assert.Single( s.Scene.Shapes );
        s.Command( pointer );

        // A left press only points, so there is nothing for a full page to refuse.
        s.Press( 500, 200 ).Move( 540, 250 ).Release( );
        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
        AssertNoLimitRefusal( s );

        s.Press( 500, 200, button: button ).Move( 540, 250 ).Release( button: button );

        AssertFull( s, original );
    }

    /// <summary>A freeform polygon takes its first click before the Laser can point with it, so that click starts new content too.</summary>
    [Fact]
    public void AFreeformPolygonStartedWithTheLaserOnStillMeetsTheShapeLimit( )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        Draw( s, 300 );
        var original = Assert.Single( s.Scene.Shapes );
        s.Command( CommandNames.EnterPolygonMode ).Command( CommandNames.ToggleLaserPointer );

        // A polygon of another kind leaves the click to the Laser, which only points.
        s.Press( 500, 200 ).Release( );
        AssertNoLimitRefusal( s );
        s.Command( CommandNames.EnterFreeformPolygonMode );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );

        s.Press( 500, 200 ).Release( ).Press( 600, 200 ).Release( ).Press( 600, 300 ).Release( ).Key( TestKeys.Enter );

        AssertFull( s, original );
    }

    private static Session SessionWithFreePages( int count )
    {
        var session = Scenario.StartCanvas( ).Session;
        while ( session.Document.Scenes.Length - 1 < DocumentEdits.SceneLimit - count )
        {
            session = DocumentEdits.Create( session ).Value;
        }

        return session;
    }
}
