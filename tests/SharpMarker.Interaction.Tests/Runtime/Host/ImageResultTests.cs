using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ImageResultTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void GroupedImageRetryLoadsExactlyTheImageAndAnOldPressAfterUngroupingDoesNothing( bool changeGroup )
    {
        var s = ResultButtonTests.Draw( Scenario.StartCanvas( session: Session.Create( start: BoardId.Whiteboard ) ) );
        var asset = new AssetId( new string( 'a', 64 ) );
        var group = GroupId.New( );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = s.Session.Tools.StyleFor( Tool.Image ),
            Asset = asset,
            Size = new( 10, 10 ),
            Group = group
        };
        var scene = s.Scene with { Shapes = [s.Scene.Shapes[0] with { Group = group }, image] };
        var document = s.Session.Document with
        {
            Scenes = s.Session.Document.Scenes.SetItem( s.Session.Document.Scenes.IndexOf( s.Scene ), scene ),
            Assets = s.Session.Document.Assets.Add( asset, new( asset, "image/png", 1, 1, 200 ) )
        };
        s = Scenario.StartCanvas( session: s.Session with { Document = document } );
        Assert.True( s.App.State.Admits( s.Session ) );
        var admitted = s.App.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
        var request = new ExportCanvas( admitted.Id, s.Session, s.Scene.Id, false, false );
        s.Complete( request, request.Fail( new MissingImageNotice( scene.Id, asset, image.Id ) ) );
        var retry = ResultButtonTests.Action( s, "Retry" );
        if ( changeGroup )
        {
            s
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects )
                .Command( CommandNames.UngroupSelection );
            Assert.All( s.Scene.Shapes, shape => Assert.Null( shape.Group ) );
            Assert.Empty( retry.Run( ).Effects );

            return;
        }

        var selection = s.App.State.Selection;
        var primary = s.App.State.Primary;
        ResultButtonTests.Click( s, "Retry" );
        var load = Assert.Single( s.Effects.OfType<LoadImage>( ) );
        Assert.Equal( (scene.Id, asset), (load.Scene, load.Asset) );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.Equal( primary, s.App.State.Primary );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MissingImageRetryUsesItsImageAndALatePressAfterAnotherPageDoesNothing( bool objectImage )
    {
        var asset = new AssetId( new string( 'a', 64 ) );
        var session = Session.Create( start: BoardId.Whiteboard );
        var overlay = session.Document.Scenes.Single( page => page.Board == BoardId.Overlay );
        var scene = session.Document.Active;
        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Image ),
            Asset = asset,
            Size = new( 10, 10 )
        };
        if ( objectImage )
        {
            scene = scene with { Shapes = [shape] };
        }
        else
        {
            scene = scene with { Background = new ImageBackground( asset ) { Frame = new( 0, 0, 10, 10 ) } };
        }

        var other = Scene.Create( "Other", new ImageBackground( asset ) { Frame = new( 0, 0, 10, 10 ) }, scene.Board );
        var document = session.Document with
        {
            Scenes = [overlay, scene, other],
            Assets = session.Document.Assets.Add( asset, new( asset, "image/png", 1, 1, 200 ) )
        };
        var s = Scenario.StartCanvas( session: session with { Document = document } );
        Assert.True( s.App.State.Admits( s.Session ) );
        var admission = s.App.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
        var failure = new MissingImageNotice( scene.Id, asset, objectImage ? shape.Id : null );
        var request = new ExportCanvas( admission.Id, s.Session, s.Scene.Id, false, false );
        s.Complete( request, request.Fail( failure ) );
        Assert.Contains( "Image missing", ResultButtonTests.Message( s ), StringComparison.Ordinal );
        var retry = ResultButtonTests.Action( s, "Retry" );
        ResultButtonTests.Click( s, "Retry" );
        var load = Assert.Single( s.Effects.OfType<LoadImage>( ) );
        Assert.Equal( scene.Id, load.Scene );
        Assert.Equal( objectImage ? asset : ( AssetId? ) null, load.Asset );
        s.Complete( load, load.Fail( WorkerNoticeId.OriginalImageMissing ) );
        s.App.ShowPage( other.Id );
        Assert.NotEqual( scene.Id, s.Scene.Id );
        Assert.Empty( retry.Run( ).Effects );
    }
}
