using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class ImageSceneAlignmentTests
{
    [Fact]
    public void ImportedImageAndAnnotationsStayAlignedAfterRestoringIntoALargerViewport( )
    {
        var png = ScenePngBuilder.Image( 100, 50, PngColor.Rgba, ( _, _ ) => SKColors.Red );
        var admitted = ImageImporter.Admit( png, TestContext.Current.CancellationToken );
        Assert.NotNull( admitted.Asset );
        var scenario = Scenario
            .Start( new AppConfig { Toolbar = new( ) { Enabled = false }, Overlay = new( ) { ShowStatusBar = false } }, size: new( 200, 200 ) )
            .Command( CommandNames.ImportImageScene );

        var operation = Assert.Single( scenario.Effects.OfType<OpenFileDialog>( ) ).Operation;

        scenario.Complete( operation, OperationCompletion.Of( new ImportedImage( admitted.Asset, admitted.Png!, "Aligned" ) ) );
        scenario
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.SetDrawingFill, new Rgba( 0, 0, 255 ) )
            .Press( 140, 70 )
            .Move( 170, 100 )
            .Release( );

        Assert.Single( scenario.Scene.Shapes );
        var saved = SessionCodec.Encode( scenario.Session, 1, "Alignment.assets", DateTimeOffset.UnixEpoch );
        using var restored = SessionCodec.Decode( saved ).Value!;

        var scene = restored.Session.Document.Scenes.Single( scene => scene.Id == restored.Session.Document.ActiveScene );

        byte[] Render( int size ) => DocumentRaster.Render( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( size, size ) ), size, size,
            _ => admitted.Png, id => restored.Session.Document.Assets.GetValueOrDefault( id ) );

        using var original = SKBitmap.Decode( Render( 200 ) );
        using var larger = SKBitmap.Decode( Render( 400 ) );
        Assert.Equal( SKColors.Red, original.GetPixel( 25, 75 ) );
        Assert.Equal( SKColors.Blue, original.GetPixel( 150, 80 ) );
        Assert.Equal( SKColors.Red, larger.GetPixel( 25, 75 ) );
        Assert.Equal( SKColors.Blue, larger.GetPixel( 150, 80 ) );
    }
}
