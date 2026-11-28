using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Images;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class ImageAdmissionTests
{
    [Fact]
    public void AnUnreadableSelectedFileUsesTheSameFriendlyImageRefusal( )
    {
        var path = Path.Combine( Path.GetTempPath( ), Guid
            .NewGuid( )
            .ToString( ), "missing.png" );

        var admitted = ImageFileImportService.Read( path, TestContext.Current.CancellationToken );
        Assert.Null( admitted.Asset );
        Assert.Equal( "Image not added: the selected image could not be read within the per-image limit", admitted.Failure?.Format( UiText.English ) );
    }

    [Fact]
    public void CompleteTransparentPngIsAcceptedWithoutLosingAlpha( )
    {
        var png = ScenePngBuilder.Image( 40, 20, PngColor.Rgba, ( _, _ ) => new( 40, 80, 120, 128 ) );
        var admitted = ImageImporter.Admit( png, TestContext.Current.CancellationToken );
        Assert.Null( admitted.Failure?.Format( UiText.English ) );
        Assert.NotNull( admitted.Asset );
        Assert.Equal( 40, admitted.Asset.Width );
        Assert.Equal( 20, admitted.Asset.Height );
        Assert.Equal( "image/png", admitted.Asset.MediaType );
        using var pixels = SKBitmap.Decode( admitted.Png );
        Assert.Equal( 128, pixels.GetPixel( 10, 10 )
            .Alpha );
    }

    [Fact]
    public void ReimportingAnExistingImageAtTheLiveBudgetLimitStillReusesItsAsset( )
    {
        var stop = TestContext.Current.CancellationToken;
        var png = ScenePngBuilder.Image( 40, 20, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
        var image = ImageImporter.Admit( png, stop );
        Assert.NotNull( image.Asset );
        var kinds = KindCatalog.Create( );
        var session = Session.Create( );
        for ( var index = 0; index < 4; index++ )
        {
            var bytes = 32 * 1024 * 1024 - (index == 3 ? image.Asset.Bytes : 0);
            var asset = new AssetInfo( new( index.ToString( "x64" ) ), "image/png", 1, 1, bytes );
            var imported = ImageSceneEdits.Import( session, asset, "Existing", kinds );
            Assert.True( imported.Success );
            session = imported.Value;
        }

        session = ImageSceneEdits.Import( session, image.Asset, "Original", kinds ).Value;

        Assert.Equal( 0, ImageSceneEdits.AvailableBytes( session, kinds ) );

        var directory = Path.Combine( Path.GetTempPath( ), "wayscriber-image-budget-" + Guid.NewGuid( ) );
        Directory.CreateDirectory( directory );
        try
        {
            var path = Path.Combine( directory, "image.png" );
            File.WriteAllBytes( path, png );
            var reread = ImageFileImportService.Read( path, stop );
            Assert.NotNull( reread.Asset );
            var repeated = ImageSceneEdits.Import( session, reread.Asset, "Reused", kinds );
            Assert.True( repeated.Success );
            Assert.Equal( session.Document.Assets.Count, repeated.Value.Document.Assets.Count );
            Assert.Equal( session.Document.Scenes.Length + 1, repeated.Value.Document.Scenes.Length );
        }
        finally
        {
            Directory.Delete( directory, recursive: true );
        }
    }

    [Fact]
    public void MissingEndChunkIsRefusedEvenWhenTheCodecHasAllPixelData( )
    {
        var png = ScenePngBuilder.Image( 40, 20, PngColor.Rgba, ( _, _ ) => SKColors.Red );
        var admitted = ImageImporter.Admit( png[..^12], TestContext.Current.CancellationToken );
        Assert.NotNull( admitted.Failure?.Format( UiText.English ) );
        Assert.Null( admitted.Png );
    }

    [Fact]
    public void TruncatedAndAnimatedImagesAreRefusedBeforePublication( )
    {
        var png = ScenePngBuilder.Image( 40, 20, PngColor.Rgba, ( _, _ ) => SKColors.Red );
        var truncated = ImageImporter.Admit( png[..^15], TestContext.Current.CancellationToken );
        Assert.Equal( "Image not added: the PNG file is incomplete", truncated.Failure?.Format( UiText.English ) );
        Assert.Null( truncated.Asset );
        var animated = ImageImporter.Admit( ScenePngBuilder.Fixture( "animated.png" ), TestContext.Current.CancellationToken );
        Assert.Equal( "Image not added: animated PNGs are not supported", animated.Failure?.Format( UiText.English ) );
        Assert.Null( animated.Png );
    }
}
