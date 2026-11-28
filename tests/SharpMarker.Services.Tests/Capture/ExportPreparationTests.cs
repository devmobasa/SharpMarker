using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ExportPreparationTests
{
    private static readonly ExportPlan Native = new( 100, 50, 1, null, null );

    [Fact]
    public async Task PreparationUsesTheSuppliedRasterSizeAndFallbackLabel( )
    {
        var viewport = new Viewport( new( 100, 50 ) );
        var plan = ExportRasterResolver.Resolve( default, viewport.Size, 2, [] );
        var scene = Scene.Create( "Board", new BoardBackground( new( 255, 255, 255, 255 ) ) );

        var result = await new ExportPreparationService( ).PrepareAsync( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), viewport, plan,
            ImmutableDictionary<AssetId, AssetInfo>.Empty, _ => null, false, TestContext.Current.CancellationToken );

        var image = Assert.IsType<ReviewImage>( result.Value );
        Assert.Equal( (200, 100), (image.Width, image.Height) );
        Assert.Equal( "Canvas · Buffer resolution", image.Caption.Format( UiText.English ) );
    }

    [Fact]
    public async Task UnsafeAnnotatedOutputIsRefusedBeforeDesktopAcquisition( )
    {
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 100, 50, 0, 0, 255 ), true, null ) );
        var service = new ExportPreparationService( direct );
        var viewport = new Viewport( new( 100, 50 ) );
        var plan = ExportRasterResolver.Resolve( default, viewport.Size, 2, [] );
        var result = await service.PrepareAsync( Scene.Create( "Transparent" ), Backdrop.Live, viewport, plan, ImmutableDictionary<AssetId, AssetInfo>.Empty,
            _ => null, true, TestContext.Current.CancellationToken );

        var failure = Assert.IsType<ExportPreparationFailure>( result.Value );
        Assert.NotNull( failure.Notice.Format( UiText.English ) );
        Assert.Equal( 0, direct.Calls );
    }

    [Fact]
    public async Task DisplayOnlyFrozenPixelsCannotEnterAnnotatedExport( )
    {
        var id = new AssetId( new string( 'a', 64 ) );
        var viewport = new Viewport( new( 100, 50 ) ) { Zoom = 2, Frozen = new( id, false ) };
        var pixels = ScenePngBuilder.Image( 100, 50, PngColor.Rgb, ( _, _ ) => SkiaSharp.SKColors.Blue );
        var result = await new ExportPreparationService( ).PrepareAsync( Scene.Create( "Transparent" ), Backdrop.Live, viewport, Native,
            ImmutableDictionary<AssetId, AssetInfo>.Empty, _ => pixels, true, TestContext.Current.CancellationToken );

        var failure = Assert.IsType<ExportPreparationFailure>( result.Value );
        Assert.Contains( "cannot be exported reliably", failure.Notice.Format( UiText.English ) );
    }

    [Fact]
    public async Task AnnotatedExportAtOneHundredPercentUsesTheDesktopABlurKeepsFrozen( )
    {
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 100, 50, 0, 0, 255 ), true, null ) );
        var id = new AssetId( new string( 'a', 64 ) );
        var viewport = new Viewport( new( 100, 50 ) ) { Frozen = new( id, true ) };
        var pixels = ScenePngBuilder.Image( 100, 50, PngColor.Rgb, ( _, _ ) => SkiaSharp.SKColors.Blue );
        var result = await new ExportPreparationService( direct ).PrepareAsync( Scene.Create( "Transparent" ), Backdrop.Live, viewport, Native,
            ImmutableDictionary<AssetId, AssetInfo>.Empty, asset => asset == id ? pixels : null, true, TestContext.Current.CancellationToken );

        Assert.Equal( 0, direct.Calls );
        var prepared = Assert.IsType<ReviewImage>( result.Value );
        using var image = SkiaSharp.SKBitmap.Decode( prepared.Png.ToArray( ) );
        Assert.Equal( SkiaSharp.SKColors.Blue, image.GetPixel( 50, 25 ) );
    }

    /// <summary>
    /// An annotated export at 100% takes the live desktop from direct capture; pixels that are unverified or of another size are not used.
    /// </summary>
    [Theory]
    [InlineData( 100, true, true )]
    [InlineData( 100, false, false )]
    [InlineData( 99, true, false )]
    public async Task AnnotatedExportUsesVerifiedDirectPixelsOfThePlannedSize( int width, bool verified, bool used )
    {
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( width, 50, 0, 0, 255 ), verified, null ) );

        var result = await new ExportPreparationService( direct: direct ).PrepareAsync( Scene.Create( "Transparent" ), Backdrop.Live, new( new( 100, 50 ) ),
            Native, ImmutableDictionary<AssetId, AssetInfo>.Empty, _ => null, true, TestContext.Current.CancellationToken );

        Assert.Equal( 1, direct.Calls );
        if ( !used )
        {
            Assert.IsType<ExportPreparationFailure>( result.Value );

            return;
        }

        var prepared = Assert.IsType<ReviewImage>( result.Value );
        using var image = SkiaSharp.SKBitmap.Decode( prepared.Png.ToArray( ) );
        Assert.Equal( SkiaSharp.SKColors.Red, image.GetPixel( 50, 25 ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task MissingSceneImageRefusesExportInsteadOfWritingThePlaceholder( bool annotated )
    {
        var id = new AssetId( new string( 'a', 64 ) );
        var scene = Scene.Create( "Missing image", new ImageBackground( id ) { Frame = new( 0, 0, 400, 300 ) } );
        var metadata = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( id, new( id, "image/png", 100, 50, 100 ) );
        var result = await new ExportPreparationService( ).PrepareAsync( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( 100, 50 ) ),
            Native, metadata, _ => null, annotated, TestContext.Current.CancellationToken );

        var failure = Assert.IsType<ExportPreparationFailure>( result.Value );
        Assert.Equal( "Image missing — Retry or remove the scene", failure.Notice.Format( UiText.English ) );
        Assert.Equal( new MissingImageNotice( scene.Id, id ), failure.Notice );
        Assert.Equal( ExportRefusal.MissingImage, failure.Refusal );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task MissingImageObjectRefusesExportInsteadOfBakingInAPlaceholder( bool annotated )
    {
        var id = new AssetId( new string( 'a', 64 ) );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Image ),
            Asset = id,
            Size = new( 50, 40 )
        };

        var scene = Scene.Create( "Missing object", new BoardBackground( new( 255, 255, 255, 255 ) ) ) with { Shapes = [image] };
        var metadata = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( id, new( id, "image/png", 100, 50, 100 ) );
        var result = await new ExportPreparationService( ).PrepareAsync( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( 100, 50 ) ),
            Native, metadata, _ => null, annotated, TestContext.Current.CancellationToken );

        var failure = Assert.IsType<ExportPreparationFailure>( result.Value );
        Assert.Equal( ExportRefusal.MissingImage, failure.Refusal );
        Assert.Equal( "Image missing — Retry or remove the object", failure.Notice.Format( UiText.English ) );
    }
}
