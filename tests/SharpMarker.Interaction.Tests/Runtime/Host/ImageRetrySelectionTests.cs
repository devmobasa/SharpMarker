using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ImageRetrySelectionTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RetryPreservesTheSelectionAndPrimaryThroughCompletionAndTheNextHandleDragResizesTheWholeGroup( bool decision )
    {
        var s = SelectedGroup( );
        var rectangle = Assert.IsType<RectangleShape>( s.Scene.Shapes[0] );
        var image = Assert.IsType<ImageShape>( s.Scene.Shapes[1] );
        var selection = s.App.State.Selection;
        var primary = s.App.State.Primary;
        Assert.Equal( [rectangle.Id, image.Id], selection );
        Assert.Equal( rectangle.Id, primary );

        OfferRetry( s, image, decision );
        DocumentDecisionTests.Click( s, "Retry" );
        var request = Assert.Single( s.Effects.OfType<LoadImage>( ) );
        Assert.Equal( (s.Scene.Id, image.Asset), (request.Scene, request.Asset) );
        var requestedSelection = s.App.State.Selection;
        var requestedPrimary = s.App.State.Primary;

        var imported = new ImportedImage( s.Session.Document.Assets[image.Asset], new byte[] { 1 }, "Reloaded", request.Scene, ObjectAsset: true );

        s.Complete( request, imported );
        Assert.Equal( image.Asset, Assert.Single( s.Effects.OfType<InstallImageAsset>( ) ).Asset );
        s.App.ImageRestored( image.Asset );
        var completedSelection = s.App.State.Selection;
        var completedPrimary = s.App.State.Primary;

        var corner = s.App
            .Build( )
            .Single( node => node.Key.Owner == "selection:se" ).Bounds.Center;
        s
            .Press( corner.X, corner.Y )
            .Move( corner.X + 60, corner.Y + 40 )
            .Release( );

        var resizedRectangle = Assert.IsType<RectangleShape>( s.Scene.Shapes[0] );
        var resizedImage = Assert.IsType<ImageShape>( s.Scene.Shapes[1] );
        Assert.True( resizedImage.Size.Width > image.Size.Width );
        Assert.True( resizedRectangle.Size.Width > rectangle.Size.Width );
        Assert.Equal( selection, requestedSelection );
        Assert.Equal( primary, requestedPrimary );
        Assert.Equal( selection, completedSelection );
        Assert.Equal( primary, completedPrimary );
    }

    private static void OfferRetry( Scenario s, ImageShape image, bool decision )
    {
        if ( decision )
        {
            s.App.MissingImagesFound( [image.Asset] );

            return;
        }

        s.Command( CommandNames.SaveCanvasPng );
        var export = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        s.Complete( export, export.Fail( new MissingImageNotice( s.Scene.Id, image.Asset, image.Id ) ) );
    }

    private static Scenario SelectedGroup( )
    {
        var session = Session.Create( start: BoardId.Whiteboard );
        var group = GroupId.New( );
        var asset = new AssetId( new string( 'a', 64 ) );

        // rectangle
        var rectangle = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 200 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ),
            Size = new( 80, 60 ),
            Group = group
        };

        // image
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 350, 200 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Image ),
            Asset = asset,
            Size = new( 80, 60 ),
            Group = group
        };

        var page = session.Document.Active with { Shapes = [rectangle, image] };
        var document = session.Document with
        {
            Scenes = session.Document.Scenes.SetItem( session.Document.Scenes.IndexOf( session.Document.Active ), page ),
            Assets = session.Document.Assets.Add( asset, new( asset, "image/png", 80, 60, 200 ) )
        };

        return Scenario
            .StartCanvas( session: session with { Document = document } )
            .Command( CommandNames.EnterSelectMode )
            .Press( 200, 230 )
            .Release( );
    }
}
