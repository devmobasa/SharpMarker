using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// An export can hand its PNG on with the pixels it encoded, so that a preview is drawn from them instead of from a decode. They must be the
/// very pixels the PNG decodes to, also where they are partly transparent; they are immutable, so drawing them needs no copy; the PNG is
/// the one the renderer encodes on its own; and an export cancelled once its PNG is encoded hands nothing on.
/// </summary>
public sealed class DocumentRasterPixelsTests
{
    /// <summary>Every straight value against every alpha.</summary>
    private const int Levels = 256;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheLentPixelsAreThePixelsThePngDecodesTo( bool transparent )
    {
        var png = ScenePngBuilder.Image( Levels, Levels, PngColor.Rgba, Pixel );
        var asset = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
        var info = new AssetInfo( asset, "image/png", Levels, Levels, png.Length );
        var scene = Scene.Create( "Levels" ) with { Shapes = [Image( asset ), Highlight( )] };
        var backdrop = transparent ? Backdrop.Live : Backdrop.Of( BoardLook.Solid( new( 250, 248, 240 ) ), scene.Background );
        var viewport = new Viewport( new( Levels, Levels ) );

        var lent = DocumentRaster.Render( scene, backdrop, viewport, Levels, Levels, _ => png, _ => info,
            ( encoded, pixels ) => (Png: encoded, Pixels: pixels.Bytes, pixels.IsImmutable), stop: TestContext.Current.CancellationToken );

        var alone = DocumentRaster.Render( scene, backdrop, viewport, Levels, Levels, _ => png, _ => info, stop: TestContext.Current.CancellationToken );
        using var decoded = Decode( lent.Png );

        Assert.True( lent.IsImmutable );
        Assert.Equal( alone, lent.Png );
        Assert.Equal( decoded.Bytes, lent.Pixels );
    }

    /// <summary>
    /// The encode checks for a cancel before it copies the PNG out; one that arrives during the copy must still stop the export before the
    /// pixels are lent, as the check after the copy stopped it before the preview.
    /// </summary>
    [Fact]
    public void AnExportCancelledWhileItsPngIsCopiedLendsNoPixels( )
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        using var pixels = new SKBitmap( 3, 2, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var encoded = pixels.Encode( SKEncodedImageFormat.Png, 100 );
        var png = encoded.ToArray( );
        var lent = false;

        stop.Cancel( );

        Assert.Throws<OperationCanceledException>( ( ) => DocumentRaster.Lend( png, pixels, ( _, _ ) => lent = true, stop.Token ) );
        Assert.False( lent );
    }

    private static SKColor Pixel( int x, int y ) => new( ( byte ) x, ( byte ) (x ^ y), ( byte ) (Levels - 1 - x), ( byte ) y );

    private static ImageShape Image( AssetId asset ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = ToolSettings
            .Create( )
            .StyleFor( Tool.Image ),
        Asset = asset,
        Size = new( Levels, Levels )
    };

    /// <summary>See-through ink with soft edges across the image.</summary>
    private static StrokeShape Highlight( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = ToolSettings
            .Create( )
            .StyleFor( Tool.Highlighter ),
        Points = [new( 10, 30 ), new( 120, 200 ), new( 245, 60 )],
        Kind = StrokeKind.Highlighter
    };

    /// <summary>The PNG as the review's decode reads it: premultiplied BGRA in sRGB.</summary>
    private static SKBitmap Decode( byte[] png )
    {
        using var data = SKData.CreateCopy( png );
        using var codec = SKCodec.Create( data );
        Assert.NotNull( codec );

        using var space = SKColorSpace.CreateSrgb( );
        var bitmap = new SKBitmap( new SKImageInfo( codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul, space ) );

        Assert.Equal( SKCodecResult.Success, codec.GetPixels( bitmap.Info, bitmap.GetPixels( ) ) );

        return bitmap;
    }
}
