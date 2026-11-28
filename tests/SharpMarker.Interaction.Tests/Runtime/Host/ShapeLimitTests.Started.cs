using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ShapeLimitTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PasteOrImageAdmittedBeforeThePageFillsCommitsItsWholeResult( bool imageFile )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 2 } } );
        Draw( s, 300 );
        if ( imageFile )
        {
            s.Command( CommandNames.InsertImageObject );
        }
        else
        {
            s.Command( CommandNames.PasteShapes );
        }

        var request = Assert.Single( s.Effects.OfType<OperationRequest<ShapeClipboardResult>>( ) );
        if ( imageFile )
        {
            LowerLimit( s );
        }
        else
        {
            Draw( s, 500 );
        }

        var original = s.Scene.Shapes;
        var asset = new AssetInfo( new( new string( 'b', 64 ) ), "image/png", 10, 10, 1 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = s.Session.Tools.StyleFor( Tool.Image ),
            Size = new( 10, 10 ),
            Asset = asset.Id
        };

        s.Effects.Clear( );
        s.Complete( request, new PastedShapes( s.Scene.Id, [image, image with { Id = ShapeId.New( ) }], [new( asset, new byte[] { 1 } )], "image" ) );

        Assert.Equal( original.Length + 2, s.Scene.Shapes.Length );
        Assert.All( original, shape => Assert.Contains( shape, s.Scene.Shapes ) );
        Assert.Equal( 2, s.App.State.Selection.Length );
        Assert.Equal( asset.Id, Assert.Single( s.Effects.OfType<InstallImageAsset>( ) ).Asset );
        Assert.Contains( asset.Id, s.Session.Document.Assets.Keys );
        Assert.Equal( ActivityState.Done, s.App.State.Operations.History[0].State );
        AssertNoLimitRefusal( s );
    }

    [Theory]
    [InlineData( CommandNames.EnterPenMode )]
    [InlineData( CommandNames.EnterHighlighterMode )]
    [InlineData( CommandNames.EnterLineMode )]
    [InlineData( CommandNames.EnterArrowMode )]
    [InlineData( CommandNames.EnterRectangleMode )]
    [InlineData( CommandNames.EnterEllipseMode )]
    [InlineData( CommandNames.EnterCalloutMode )]
    [InlineData( CommandNames.EnterStampMode )]
    [InlineData( CommandNames.EnterRedactionMode )]
    [InlineData( CommandNames.ToggleShapePen )]
    [InlineData( CommandNames.EnterPolygonMode )]
    [InlineData( CommandNames.EnterFreeformPolygonMode )]
    public void RefusedDrawingPressStartsNoDraft( string command )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        Draw( s, 300 );
        s.Command( command );
        var session = s.Session;
        s.Press( 500, 400 );

        Assert.Same( session, s.Session );
        Assert.Null( s.App.State.Preview );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "polygon-draft" );
        Assert.Contains( "Shape limit", s.DisplayText( ), StringComparison.Ordinal );
        s
            .Release( )
            .Key( "Enter" );

        Assert.Same( session, s.Session );
    }

    [Theory]
    [InlineData( CommandNames.EnterPenMode, false )]
    [InlineData( CommandNames.EnterPenMode, true )]
    [InlineData( CommandNames.NewScene, false )]
    [InlineData( CommandNames.NewScene, true )]
    [InlineData( CommandNames.NewBoard, false )]
    [InlineData( CommandNames.NewBoard, true )]
    [InlineData( FinishNames.Suspend, false )]
    [InlineData( FinishNames.Suspend, true )]
    [InlineData( FinishNames.Click, false )]
    [InlineData( FinishNames.Click, true )]
    public void ImplicitTextFinishKeepsAnAdmittedDraftAfterTheLimitDrops( string finish, bool note )
    {
        var s = Scenario.StartCanvas( );
        Draw( s, 300 );
        var page = s.Scene.Id;
        s
            .Command( note ? CommandNames.EnterStickyNoteMode : CommandNames.EnterTextMode )
            .Press( 500, 400 )
            .Release( )
            .Text( "Kept draft" );

        LowerLimit( s );
        if ( finish == FinishNames.Suspend )
        {
            s.App.Suspend( );
        }
        else if ( finish == FinishNames.Click )
        {
            s
                .Press( 650, 450 )
                .Release( );
        }
        else if ( finish == CommandNames.NewScene )
        {
            s.Command( finish );
        }
        else
        {
            s.App.Widgets.ActivateToolbar( finish );
        }

        var kept = s.Session.Document
            .AllScenes( )
            .Single( scene => scene.Id == page );

        Assert.Equal( 2, kept.Shapes.Length );
        Assert.Equal( "Kept draft", Assert.IsType<TextShape>( kept.Shapes[^1] ).Text );
        if ( finish == FinishNames.Click )
        {
            Assert.Null( s.App.Router.TextInput );
            Assert.Contains( "Shape limit", s.DisplayText( ), StringComparison.Ordinal );
        }
        else
        {
            AssertNoLimitRefusal( s );
        }
    }

    [Fact]
    public void FreeformPolygonStartedBeforeTheLimitDropsAcceptsMorePointsAndCommits( )
    {
        var s = Scenario.StartCanvas( );
        Draw( s, 300 );
        s
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 500, 350 )
            .Release( );

        LowerLimit( s );

        s
            .Advance( 500 )
            .Press( 600, 350 )
            .Release( )
            .Advance( 500 )
            .Press( 600, 450 )
            .Release( )
            .Key( "Enter" );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( 3, Assert.IsType<PolygonShape>( s.Scene.Shapes[^1] ).Vertices.Length );
        Assert.Equal( 2, s.UndoCount );
        AssertNoLimitRefusal( s );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void NewTextCommitsAfterAnEarlierPasteFillsThePage( bool note )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        s.Command( CommandNames.PasteShapes );
        var paste = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        s
            .Command( note ? CommandNames.EnterStickyNoteMode : CommandNames.EnterTextMode )
            .Press( 500, 400 )
            .Release( )
            .Text( "Kept draft" );

        var pasted = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 300, 200 ), 0 ),
            Style = s.Session.Tools.StyleFor( Tool.Rectangle ),
            Size = new( 40, 50 )
        };

        s.Complete( paste, new PastedShapes( s.Scene.Id, [pasted], [], "shape" ) );
        Assert.Single( s.Scene.Shapes );
        s.Key( "Enter" );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( "Kept draft", Assert.IsType<TextShape>( s.Scene.Shapes[^1] ).Text );
        Assert.Equal( 2, s.UndoCount );
        AssertNoLimitRefusal( s );
    }

    private static ActivityEntry ActivityFor( Scenario s, OperationId operation )
    {
        var history = s.App.State.Operations.History;

        return Enumerable
            .Range( 0, history.Count )
            .Select( index => history[index] )
            .Single( entry => entry.Id == operation );
    }

    private static class FinishNames
    {
        internal const string Suspend = "suspend";

        internal const string Click = "click";
    }
}
